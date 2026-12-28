using System.Data;
using CoWorking.Web.Data;
using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Services;

public class BillingService(AppDbContext db, IConfiguration config)
{
    /// <summary>
    /// Lập hóa đơn kỳ cho từng cặp (khách hàng, tòa nhà): tiền thuê hợp đồng (tính theo ngày) + đặt chỗ lẻ + dịch vụ chưa tính.
    /// Chạy lại cùng kỳ không tính trùng. <paramref name="buildingIds"/> null = mọi tòa nhà.
    /// </summary>
    public async Task<int> GenerateAsync(int year, int month, int[]? buildingIds = null, DateTime? issueDate = null)
    {
        var first = new DateTime(year, month, 1);
        var next = first.AddMonths(1);
        var period = first.ToString("yyyy-MM");
        var issued = (issueDate ?? DateTime.Today).Date;
        var vatRate = config.GetValue("Billing:VatRate", 0.10m);
        var dueDays = config.GetValue("Billing:DueDays", 7);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var billed = await db.InvoiceLines
            .Where(l => l.ContractId != null && db.Invoices.Any(i => i.Id == l.InvoiceId && i.Period == period && i.Status != InvoiceStatus.Void))
            .Select(l => l.ContractId!.Value).ToListAsync();
        // Hợp đồng đã thanh lý vẫn phải thu phần ngày đã dùng (EndDate đã được cắt).
        var contractQ = db.Contracts.Include(c => c.Lines).ThenInclude(l => l.Space)
            .Where(c => (c.Status == ContractStatus.Active || c.Status == ContractStatus.Terminated)
                        && c.StartDate < next && c.EndDate >= first && !billed.Contains(c.Id));
        var bookingQ = db.Bookings.Include(b => b.Space)
            .Where(b => b.InvoiceId == null && b.Status != BookingStatus.Cancelled && b.Start < next);
        var usageQ = db.ServiceUsages.Include(u => u.ServiceItem)
            .Where(u => u.InvoiceId == null && u.Date < next);
        if (buildingIds is not null)
        {
            contractQ = contractQ.Where(c => c.BuildingId != null && buildingIds.Contains(c.BuildingId.Value));
            bookingQ = bookingQ.Where(b => buildingIds.Contains(b.Space!.BuildingId));
            usageQ = usageQ.Where(u => u.BuildingId != null && buildingIds.Contains(u.BuildingId.Value));
        }
        var contracts = await contractQ.ToListAsync();
        var bookings = await bookingQ.ToListAsync();
        var usages = await usageQ.ToListAsync();

        var keys = contracts.Select(c => (c.CustomerId, c.BuildingId))
            .Union(bookings.Select(b => (b.CustomerId, (int?)b.Space!.BuildingId)))
            .Union(usages.Select(u => (u.CustomerId, u.BuildingId))).ToList();
        var count = 0;
        foreach (var (customerId, buildingId) in keys)
        {
            var inv = new Invoice
            {
                CustomerId = customerId, BuildingId = buildingId, Period = period, IssueDate = issued,
                DueDate = issued.AddDays(dueDays),
                Number = $"HD{first:yyyyMM}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}"
            };
            foreach (var c in contracts.Where(c => c.CustomerId == customerId && c.BuildingId == buildingId))
                foreach (var l in c.Lines)
                {
                    var p = Rules.Prorate(l.Quantity * l.MonthlyPrice, c.StartDate, c.EndDate, year, month);
                    if (p.Days == 0) continue;
                    inv.Lines.Add(new InvoiceLine
                    {
                        ContractId = c.Id, Quantity = l.Quantity, UnitPrice = l.MonthlyPrice, Amount = p.Amount,
                        Description = $"Thuê {l.Space!.Name} - HĐ {c.Number} ({p.Days}/{p.DaysInMonth} ngày)"
                    });
                }
            var myBookings = bookings.Where(b => b.CustomerId == customerId && b.Space!.BuildingId == buildingId).ToList();
            foreach (var b in myBookings)
                inv.Lines.Add(new InvoiceLine
                {
                    Quantity = 1, UnitPrice = b.Amount, Amount = b.Amount,
                    Description = $"Đặt chỗ {b.Space!.Name} {b.Start:dd/MM/yyyy HH:mm}"
                });
            var myUsages = usages.Where(u => u.CustomerId == customerId && u.BuildingId == buildingId).ToList();
            foreach (var u in myUsages)
                inv.Lines.Add(new InvoiceLine
                {
                    Quantity = u.Quantity, UnitPrice = u.Price,
                    Amount = Math.Round(u.Quantity * u.Price, 0, MidpointRounding.AwayFromZero),
                    Description = $"{u.ServiceItem!.Name} ngày {u.Date:dd/MM/yyyy}"
                });
            if (inv.Lines.Count == 0) continue;

            inv.SubTotal = inv.Lines.Sum(l => l.Amount);
            inv.Vat = Math.Round(inv.SubTotal * vatRate, 0, MidpointRounding.AwayFromZero);
            inv.Total = inv.SubTotal + inv.Vat;
            if (inv.Total == 0) inv.Status = InvoiceStatus.Paid;
            db.Invoices.Add(inv);
            await db.SaveChangesAsync();
            myBookings.ForEach(b => b.InvoiceId = inv.Id);
            myUsages.ForEach(u => u.InvoiceId = inv.Id);
            await db.SaveChangesAsync();
            count++;
        }
        await tx.CommitAsync();
        return count;
    }

    public async Task<string?> PayAsync(int invoiceId, decimal amount, PaymentMethod method, string? note, string? by, DateTime? paidAt = null)
    {
        if (note is { Length: > 200 }) return "Ghi chú tối đa 200 ký tự.";
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var inv = await db.Invoices.FindAsync(invoiceId);
        if (inv is null || inv.Status == InvoiceStatus.Void) return "Hóa đơn không hợp lệ.";
        if (amount <= 0 || amount > inv.Outstanding) return "Số tiền phải lớn hơn 0 và không vượt quá số còn nợ.";
        db.Payments.Add(new Payment { InvoiceId = inv.Id, Amount = amount, Method = method, Note = note, PaidAt = paidAt ?? DateTime.Now, CreatedBy = by });
        inv.PaidAmount += amount;
        inv.Status = inv.PaidAmount >= inv.Total ? InvoiceStatus.Paid : InvoiceStatus.Partial;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }

    public async Task<string?> VoidAsync(int invoiceId)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var inv = await db.Invoices.FindAsync(invoiceId);
        if (inv is null || inv.Status == InvoiceStatus.Void) return "Hóa đơn không hợp lệ.";
        if (inv.PaidAmount > 0) return "Hóa đơn đã thu tiền, không thể hủy.";
        inv.Status = InvoiceStatus.Void;
        foreach (var b in await db.Bookings.Where(b => b.InvoiceId == invoiceId).ToListAsync()) b.InvoiceId = null;
        foreach (var u in await db.ServiceUsages.Where(u => u.InvoiceId == invoiceId).ToListAsync()) u.InvoiceId = null;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }
}
