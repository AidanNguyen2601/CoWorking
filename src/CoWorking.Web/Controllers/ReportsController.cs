using System.Text;
using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

/// <summary>Danh sách báo cáo chuẩn của hệ thống.</summary>
[Perm(P.ReportsStandard)]
public class ReportsController(AppDbContext db, StandardReports reports, AuditService audit) : AppController
{
    public IActionResult Index() => View(StandardReports.Catalog);

    public async Task<IActionResult> Run(string id, ReportFilter f)
    {
        var info = StandardReports.Catalog.FirstOrDefault(r => r.Key == id);
        if (info is null) return NotFound();
        ViewBag.Info = info;
        ViewBag.Filter = f;
        ViewBag.Buildings = new SelectList(await db.Buildings.AsNoTracking().InScope(Me).OrderBy(x => x.Code).ToListAsync(), "Id", "Name", f.BuildingId);
        var result = await reports.RunAsync(id, f);
        ViewBag.Page = result.Rows.ToPaged(PageNo, PageSize);
        return View(result);
    }

    public async Task<IActionResult> Export(string id, ReportFilter f)
    {
        if (StandardReports.Catalog.All(r => r.Key != id)) return NotFound();
        var result = await reports.RunAsync(id, f);
        await audit.LogAsync("Export", "Report", id, $"Xuất CSV: {result.Title} ({result.Rows.Count} dòng)");
        return Csv(result, id);
    }

    internal static FileContentResult Csv(TableResult result, string name)
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(result.ToCsv())).ToArray();
        return new FileContentResult(bytes, "text/csv") { FileDownloadName = $"{name}-{DateTime.Now:yyyyMMdd-HHmm}.csv" };
    }
}
