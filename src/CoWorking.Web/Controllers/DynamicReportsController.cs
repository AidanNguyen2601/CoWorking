using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

/// <summary>Báo cáo động: dataset T-SQL + cách trình bày (cột, biểu đồ) + nhóm được xem.</summary>
[Perm(P.ReportsDynamic, P.ReportsDesign)]
public class DynamicReportsController(AppDbContext db, DatasetRunner runner, AuditService audit) : AppController
{
    public async Task<IActionResult> Index(string? q)
    {
        var all = await db.DynamicReports.AsNoTracking().Include(r => r.Dataset)
            .Where(r => q == null || r.Name.Contains(q) || (r.Category != null && r.Category.Contains(q)))
            .OrderBy(r => r.Category).ThenBy(r => r.Name).ToListAsync();
        return View(all.Where(CanView).ToList());
    }

    /// <summary>Người thiết kế thấy tất cả; người xem chỉ thấy báo cáo đang dùng và nhóm của mình được phép.</summary>
    private bool CanView(DynamicReport r)
    {
        if (Me.Has(P.ReportsDesign)) return true;
        if (!r.IsActive) return false;
        if (string.IsNullOrWhiteSpace(r.GroupIds)) return true;
        var allowed = r.GroupIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var v) ? v : -1);
        return allowed.Intersect(Me.Context?.GroupIds ?? []).Any();
    }

    public async Task<IActionResult> Show(int id)
    {
        var r = await db.DynamicReports.AsNoTracking().Include(x => x.Dataset).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null || !CanView(r)) return NotFound();
        var values = Request.Query.Keys.Where(k => k.StartsWith("p_")).ToDictionary(k => k[2..], k => (string?)Request.Query[k]);
        var result = await runner.RunAsync(r.Dataset!, values);
        if (r.Chart != ChartType.None && r.LabelColumn is { Length: > 0 })
            result.Chart = new ChartSpec(r.Chart, r.LabelColumn, (r.ValueColumns ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        result.Title = r.Name;
        ViewBag.Report = r;
        ViewBag.Values = values;
        ViewBag.Page = result.Rows.ToPaged(PageNo, PageSize);
        await audit.LogAsync("Run", "DynamicReport", id.ToString(), $"Xem báo cáo động: {r.Name}");
        return View("Run", result);
    }

    public async Task<IActionResult> Export(int id)
    {
        var r = await db.DynamicReports.AsNoTracking().Include(x => x.Dataset).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null || !CanView(r)) return NotFound();
        var result = await runner.RunAsync(r.Dataset!, Request.Query.Keys.Where(k => k.StartsWith("p_")).ToDictionary(k => k[2..], k => (string?)Request.Query[k]), 50000);
        if (result.Error is not null) return Done(result.Error, "", nameof(Show), new { id });
        await audit.LogAsync("Export", "DynamicReport", id.ToString(), $"Xuất CSV: {r.Name} ({result.Rows.Count} dòng)");
        return ReportsController.Csv(result, "bao-cao-" + id);
    }

    [Perm(P.ReportsDesign)]
    public async Task<IActionResult> Edit(int? id, int? datasetId)
    {
        var r = id is null ? new DynamicReport { DatasetId = datasetId ?? 0 } : await db.DynamicReports.FindAsync(id);
        if (r is null) return NotFound();
        await LoadLookups(r);
        return View(r);
    }

    [HttpPost, ActionName("Edit"), Perm(P.ReportsDesign)]
    public async Task<IActionResult> Save(int? id, int[]? groups)
    {
        var r = id is null ? new DynamicReport() : await db.DynamicReports.FindAsync(id);
        if (r is null) return NotFound();
        ApplyRowVersion(r);
        if (await TryUpdateModelAsync(r, "", x => x.Name, x => x.Category, x => x.Description, x => x.DatasetId, x => x.Chart, x => x.LabelColumn, x => x.ValueColumns, x => x.IsActive))
        {
            r.GroupIds = groups is { Length: > 0 } ? string.Join(',', groups) : null;
            if (!await db.Datasets.AnyAsync(d => d.Id == r.DatasetId)) ModelState.AddModelError(nameof(r.DatasetId), Lang.T("Chọn dataset."));
            else if (r.Chart != ChartType.None && (string.IsNullOrWhiteSpace(r.LabelColumn) || string.IsNullOrWhiteSpace(r.ValueColumns)))
                ModelState.AddModelError(nameof(r.LabelColumn), Lang.T("Biểu đồ cần cột nhãn và ít nhất một cột giá trị."));
            else
            {
                if (id is null) db.DynamicReports.Add(r);
                await db.SaveChangesAsync();
                return Done(null, "Đã lưu báo cáo.", nameof(Show), new { id = r.Id });
            }
        }
        await LoadLookups(r);
        return View(r);
    }

    [HttpPost, Perm(P.ReportsDesign)]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await db.DynamicReports.FindAsync(id);
        if (r is null) return NotFound();
        db.DynamicReports.Remove(r);
        await db.SaveChangesAsync();
        return Done(null, "Đã xóa.");
    }

    private async Task LoadLookups(DynamicReport r)
    {
        ViewBag.Datasets = new SelectList(await db.Datasets.AsNoTracking().OrderBy(d => d.Name).ToListAsync(), "Id", "Name", r.DatasetId);
        ViewBag.Groups = await db.Groups.AsNoTracking().OrderBy(g => g.Name).ToListAsync();
        ViewBag.Selected = (r.GroupIds ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    }
}
