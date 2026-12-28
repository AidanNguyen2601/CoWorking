using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class InvoicesController(AppDbContext db, BillingService billing) : AppController
{
    private const string Writers = "Admin,Accountant";

    public async Task<IActionResult> Index(string? period, InvoiceStatus? status) =>
        View(await db.Invoices.Include(x => x.Customer)
            .Where(x => (period == null || x.Period == period) && (status == null || x.Status == status))
            .OrderByDescending(x => x.Id).ToListAsync());

    public async Task<IActionResult> Details(int id)
    {
        var inv = await db.Invoices.Include(x => x.Customer).Include(x => x.Lines).Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id);
        return inv is null ? NotFound() : View(inv);
    }

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> Generate(string month)
    {
        if (!DateTime.TryParse(month + "-01", out var d)) return Done("Chọn kỳ hợp lệ.", "");
        var count = await billing.GenerateAsync(d.Year, d.Month);
        return Done(null, $"Đã lập {count} hóa đơn cho kỳ {d:MM/yyyy}.");
    }

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> Pay(int id, decimal amount, PaymentMethod method, string? note) =>
        Done(await billing.PayAsync(id, amount, method, note), "Đã ghi nhận thanh toán.", nameof(Details), new { id });

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> Void(int id) =>
        Done(await billing.VoidAsync(id), "Đã hủy hóa đơn.", nameof(Details), new { id });
}
