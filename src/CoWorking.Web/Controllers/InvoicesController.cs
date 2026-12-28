using System.Globalization;
using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

[Perm(P.InvoicesView)]
public class InvoicesController(AppDbContext db, BillingService billing, AuditService audit) : AppController
{
    public async Task<IActionResult> Index(string? period, InvoiceStatus? status, int? buildingId, string? q, bool overdue = false)
    {
        ViewBag.Buildings = await Buildings();
        var today = DateTime.Today;
        return View(await PageAsync(db.Invoices.AsNoTracking().InScope(Me).Include(x => x.Customer).Include(x => x.Building)
            .Where(x => period == null || x.Period == period)
            .Where(x => status == null || x.Status == status)
            .Where(x => buildingId == null || x.BuildingId == buildingId)
            .Where(x => !overdue || (x.Total > x.PaidAmount && x.Status != InvoiceStatus.Void && x.DueDate < today))
            .Where(x => q == null || x.Number.Contains(q) || x.Customer!.Name.Contains(q))
            .OrderByDescending(x => x.Period).ThenByDescending(x => x.Id)));
    }

    public async Task<IActionResult> Details(int id)
    {
        var inv = await db.Invoices.AsNoTracking().InScope(Me).Include(x => x.Customer).Include(x => x.Building).Include(x => x.Lines).Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id);
        return inv is null ? NotFound() : View(inv);
    }

    /// <summary>Nhật ký thu tiền.</summary>
    public async Task<IActionResult> Payments(DateTime? from, DateTime? to, PaymentMethod? method, int? buildingId)
    {
        var start = (from ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date;
        var end = (to ?? DateTime.Today).Date;
        ViewBag.From = start;
        ViewBag.To = end;
        ViewBag.Buildings = await Buildings();
        var invoices = db.Invoices.AsNoTracking().InScope(Me).Where(i => buildingId == null || i.BuildingId == buildingId);
        var next = end.AddDays(1);
        var ids = invoices.Select(i => i.Id);
        var payments = db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= start && p.PaidAt < next && (method == null || p.Method == method) && ids.Contains(p.InvoiceId));
        ViewBag.Sum = await payments.SumAsync(p => (decimal?)p.Amount) ?? 0;
        var q = from p in payments
                join i in db.Invoices on p.InvoiceId equals i.Id
                orderby p.PaidAt descending
                select new PaymentRow(p.Id, p.PaidAt, i.Id, i.Number, i.Customer!.Name, i.Building!.Code, p.Method, p.Amount, p.Note, p.CreatedBy);
        return View(await PageAsync(q));
    }

    [HttpPost, Perm(P.InvoicesGenerate)]
    public async Task<IActionResult> Generate(string month, int? buildingId)
    {
        if (!DateTime.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            || d.Year is < 2000 or > 2100)
            return Done("Chọn kỳ hợp lệ.", "");
        if (buildingId is int b && !Me.CanAccessBuilding(b)) return Forbidden();
        int[]? scope = buildingId is int one ? [one] : Me.AllBuildings ? null : Me.BuildingIds;
        var count = await billing.GenerateAsync(d.Year, d.Month, scope);
        await audit.LogAsync("Generate", "Invoice", null, $"Lập {count} hóa đơn kỳ {d:yyyy-MM}");
        TempData["Ok"] = Lang.T("Đã lập {0} hóa đơn cho kỳ {1}.", count, d.ToString("MM/yyyy"));
        return RedirectToAction(nameof(Index), new { period = d.ToString("yyyy-MM") });
    }

    [HttpPost, Perm(P.InvoicesPay)]
    public async Task<IActionResult> Pay(int id, decimal amount, PaymentMethod method, string? note)
    {
        if (!await db.Invoices.InScope(Me).AnyAsync(x => x.Id == id)) return NotFound();
        return Done(await billing.PayAsync(id, amount, method, note?.Trim(), Me.UserName), "Đã ghi nhận thanh toán.", nameof(Details), new { id });
    }

    [HttpPost, Perm(P.InvoicesVoid)]
    public async Task<IActionResult> Void(int id)
    {
        if (!await db.Invoices.InScope(Me).AnyAsync(x => x.Id == id)) return NotFound();
        return Done(await billing.VoidAsync(id), "Đã hủy hóa đơn.", nameof(Details), new { id });
    }

    private async Task<SelectList> Buildings() =>
        new(await db.Buildings.AsNoTracking().InScope(Me).OrderBy(x => x.Code).ToListAsync(), "Id", "Name");
}

public record PaymentRow(int Id, DateTime PaidAt, int InvoiceId, string Number, string Customer, string? Building, PaymentMethod Method, decimal Amount, string? Note, string? CreatedBy);
