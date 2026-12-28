using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

/// <summary>Dataset T-SQL — nguồn của báo cáo động và widget. Chỉ người có quyền thiết kế.</summary>
[Perm(P.ReportsDesign)]
public class DatasetsController(AppDbContext db, DatasetRunner runner, AuditService audit) : AppController
{
    public async Task<IActionResult> Index(string? q)
    {
        ViewBag.Usage = await db.DynamicReports.AsNoTracking().GroupBy(r => r.DatasetId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        return View(await PageAsync(db.Datasets.AsNoTracking().Where(x => q == null || x.Name.Contains(q)).OrderBy(x => x.Name)));
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var ds = id is null
            ? new ReportDataset { Sql = "SELECT TOP (100) c.Name AS [Khách hàng], c.Phone AS [Điện thoại]\nFROM Customers c\nORDER BY c.Name" }
            : await db.Datasets.FindAsync(id);
        return ds is null ? NotFound() : View(ds);
    }

    [HttpPost, ActionName("Edit")]
    public async Task<IActionResult> Save(int? id, string name, string? description, string sql, string? parameters, bool preview = false)
    {
        var ds = id is null ? new ReportDataset() : await db.Datasets.FindAsync(id);
        if (ds is null) return NotFound();
        ApplyRowVersion(ds);
        ds.Name = (name ?? "").Trim();
        ds.Description = description?.Trim();
        ds.Sql = sql ?? "";
        ds.Parameters = parameters?.Trim();
        if (ds.Name.Length is 0 or > 150) ModelState.AddModelError(nameof(ds.Name), Lang.T("Nhập tên dataset (tối đa 150 ký tự)."));
        if (DatasetRunner.Validate(ds.Sql) is { } err) ModelState.AddModelError(nameof(ds.Sql), Lang.T(err));
        if (ModelState.IsValid)
        {
            var test = await runner.RunAsync(ds, Request.Form.Keys.Where(k => k.StartsWith("p_")).ToDictionary(k => k[2..], k => (string?)Request.Form[k]), 100);
            if (test.Error is not null) ModelState.AddModelError(nameof(ds.Sql), test.Error);
            else if (preview) ViewBag.Preview = test;
            else
            {
                ds.UpdatedAt = DateTime.Now;
                ds.UpdatedBy = Me.UserName;
                if (id is null) db.Datasets.Add(ds);
                await db.SaveChangesAsync();
                return Done(null, "Đã lưu dataset.", nameof(Run), new { id = ds.Id });
            }
        }
        return View(ds);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var ds = await db.Datasets.FindAsync(id);
        if (ds is null) return NotFound();
        if (await db.DynamicReports.AnyAsync(r => r.DatasetId == id) || await db.Widgets.AnyAsync(w => w.DatasetId == id))
            return Done("Dataset đang được báo cáo động hoặc widget sử dụng.", "");
        db.Datasets.Remove(ds);
        await db.SaveChangesAsync();
        return Done(null, "Đã xóa.");
    }

    [Perm(P.ReportsDesign, P.ReportsDynamic)]
    public async Task<IActionResult> Run(int id)
    {
        var ds = await db.Datasets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (ds is null) return NotFound();
        var values = Request.Query.Keys.Where(k => k.StartsWith("p_")).ToDictionary(k => k[2..], k => (string?)Request.Query[k]);
        var result = await runner.RunAsync(ds, values);
        ViewBag.Dataset = ds;
        ViewBag.Values = values;
        ViewBag.Page = result.Rows.ToPaged(PageNo, PageSize);
        await audit.LogAsync("Run", "ReportDataset", id.ToString(), $"Chạy dataset: {ds.Name}");
        return View(result);
    }

    public async Task<IActionResult> Export(int id)
    {
        var ds = await db.Datasets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (ds is null) return NotFound();
        var result = await runner.RunAsync(ds, Request.Query.Keys.Where(k => k.StartsWith("p_")).ToDictionary(k => k[2..], k => (string?)Request.Query[k]), 50000);
        if (result.Error is not null) return Done(result.Error, "", nameof(Run), new { id });
        await audit.LogAsync("Export", "ReportDataset", id.ToString(), $"Xuất CSV dataset: {ds.Name} ({result.Rows.Count} dòng)");
        return ReportsController.Csv(result, "dataset-" + id);
    }
}
