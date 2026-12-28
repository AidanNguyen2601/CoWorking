using System.Globalization;
using System.Text;
using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

[Authorize(Roles = "Admin,Accountant")]
public class ReportsController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index(int? year)
    {
        ViewBag.Year = year ?? DateTime.Today.Year;
        return View(await Revenue((int)ViewBag.Year));
    }

    public async Task<IActionResult> Export(int year)
    {
        var sb = new StringBuilder("Kỳ,Phải thu,Đã thu\n");
        foreach (var r in await Revenue(year))
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{r.Period},{r.Billed:0},{r.Collected:0}"));
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv", $"doanh-thu-{year}.csv");
    }

    /// <summary>Phải thu theo kỳ cước (gồm VAT); đã thu theo ngày nhận tiền.</summary>
    private async Task<List<RevenueRow>> Revenue(int year)
    {
        year = Math.Clamp(year, 2000, 2100);
        var prefix = $"{year}-";
        var invoices = await db.Invoices.Where(i => i.Status != InvoiceStatus.Void && i.Period.StartsWith(prefix))
            .Select(i => new { i.Period, i.Total }).ToListAsync();
        var from = new DateTime(year, 1, 1);
        var to = from.AddYears(1);
        var payments = await db.Payments.Where(p => p.PaidAt >= from && p.PaidAt < to)
            .Select(p => new { p.PaidAt, p.Amount }).ToListAsync();
        return Enumerable.Range(1, 12).Select(m => new RevenueRow($"{year}-{m:00}",
            invoices.Where(i => i.Period == $"{year}-{m:00}").Sum(i => i.Total),
            payments.Where(p => p.PaidAt.Month == m).Sum(p => p.Amount))).ToList();
    }
}
