using System.Data;
using CoWorking.Web.Data;
using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Services;

public class BillingService(AppDbContext db, IConfiguration config)
{
    /// <summary>
    /// Lập hóa đơn kỳ: tiền thuê hợp đồng (tính theo ngày) + đặt chỗ lẻ + dịch vụ chưa tính.
    /// Chạy lại cùng kỳ không tính trùng.
    /// </summary>
    public async Task<int> GenerateAsync(int year, int month)
    {
        var first = new DateTime(year, month, 1);
        var next = first.AddMonths(1);
        var period = first.ToString("yyyy-MM");
        var vatRate = config.GetValue("Billing:VatRate", 0.10m);
        var dueDays = config.GetValue("Billing:DueDays", 7);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var billed = await db.InvoiceLines
            .Where(l => l.ContractId != null && db.Invoices.Any(i => i.Id == l.InvoiceId && i.Period == period && i.Status != InvoiceStatus.Void))
            .Select(l => l.ContractId!.Value).ToListAsync();
        // Hợp đồng đã thanh lý vẫn phải thu phần ngày đã dùng (EndDate đã được cắt).
        var contracts = await db.Contracts.Include(c => c.Lines).ThenInclude(l => l.Space)
            .Where(c => (c.Status == ContractStatus.Active || c.Status == ContractStatus.Terminated)
                        && c.StartDate < next && c.EndDate >= first && !billed.Contains(c.Id))
            .ToListAsync();
        var bookings = await db.Bookings.Include(b => b.Space)
            .Where(b => b.InvoiceId == null && b.Status != BookingStatus.Cancelled && b.Start < next).ToListAsync();
        var usages = await db.ServiceUsages.Include(u => u.ServiceItem)
            .Where(u => u.InvoiceId == null && u.Date < next).ToListAsync();

        var customerIds = contracts.Select(c => c.CustomerId)
            .Union(bookings.Select(b => b.CustomerId)).Union(usages.Select(u => u.CustomerId)).ToList();
        var count = 0;
        foreach (var customerId in customerIds)
        {
            var inv = new Invoice
            {
                CustomerId = customerId, Period = period, IssueDate = DateTime.Today,
                DueDate = DateTime.Today.AddDays(dueDays),
                Number = $"HD{first:yyyyMM}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}"
            };
            foreach (var c in contracts.Where(c => c.CustomerId == customerId))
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
            var myBookings = bookings.Where(b => b.CustomerId == customerId).ToList();
            foreach (var b in myBookings)
                inv.Lines.Add(new InvoiceLine
                {
                    Quantity = 1, UnitPrice = b.Amount, Amount = b.Amount,
                    Description = $"Đặt chỗ {b.Space!.Name} {b.Start:dd/MM/yyyy HH:mm}"
                });
            var myUsages = usages.Where(u => u.CustomerId == customerId).ToList();
            foreach (var u in myUsages)
                inv.Lines.Add(new InvoiceLine
                {
                    Quantity = u.Quantity, UnitPrice = u.Price, Amount = Math.Round(u.Quantity * u.Price, 0),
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

    public async Task<string?> PayAsync(int invoiceId, decimal amount, PaymentMethod method, string? note)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var inv = await db.Invoices.FindAsync(invoiceId);
        if (inv is null || inv.Status == InvoiceStatus.Void) return "Hóa đơn không hợp lệ.";
        if (amount <= 0 || amount > inv.Outstanding) return "Số tiền phải lớn hơn 0 và không vượt quá số còn nợ.";
        db.Payments.Add(new Payment { InvoiceId = inv.Id, Amount = amount, Method = method, Note = note, PaidAt = DateTime.Now });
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
