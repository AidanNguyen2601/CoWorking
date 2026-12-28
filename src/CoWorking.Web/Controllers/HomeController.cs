using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public record LayoutItem(int Id, int Width);

public class HomeController(AppDbContext db, WidgetService widgets) : AppController
{
    private static readonly int[] Widths = [3, 4, 6, 8, 12];

    public async Task<IActionResult> Index(bool edit = false)
    {
        var (layout, isOwn) = await widgets.LayoutAsync();
        var views = new List<WidgetView>();
        foreach (var w in layout.Where(widgets.CanSee)) views.Add(await widgets.RenderAsync(w));
        ViewBag.Edit = edit;
        ViewBag.IsOwn = isOwn;
        ViewBag.Sources = WidgetService.Sources.Where(s => s.Permission is null || Me.Has(s.Permission)).ToList();
        ViewBag.Datasets = Me.HasAny(P.ReportsDynamic, P.ReportsDesign)
            ? await db.Datasets.AsNoTracking().OrderBy(d => d.Name).Select(d => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(d.Name, d.Id.ToString())).ToListAsync()
            : [];
        return View(views);
    }

    [HttpPost]
    public async Task<IActionResult> AddWidget(string kind, string? source, int? datasetId, ChartType chart, string? title, int width,
        string? labelColumn, string? valueColumns)
    {
        var uid = Me.Id!.Value;
        await CopyDefaultsAsync(uid);
        var w = new DashboardWidget
        {
            UserId = uid, Width = Widths.Contains(width) ? width : 6, Chart = chart, Title = Trim(title, 150),
            LabelColumn = Trim(labelColumn, 100), ValueColumns = Trim(valueColumns, 300),
            Order = (await db.Widgets.Where(x => x.UserId == uid).MaxAsync(x => (int?)x.Order) ?? 0) + 1
        };
        if (kind == "dataset")
        {
            if (!Me.HasAny(P.ReportsDynamic, P.ReportsDesign) || datasetId is null || !await db.Datasets.AnyAsync(d => d.Id == datasetId))
                return Done("Chọn dataset hợp lệ.", "", route: new { edit = true });
            w.Kind = WidgetKind.Dataset;
            w.DatasetId = datasetId;
        }
        else
        {
            var src = WidgetService.Sources.FirstOrDefault(s => s.Key == source);
            if (src is null || (src.Permission is not null && !Me.Has(src.Permission))) return Done("Chọn nguồn dữ liệu hợp lệ.", "", route: new { edit = true });
            w.Kind = src.Kind;
            w.Source = src.Key;
            if (src.Kind == WidgetKind.Chart && chart == ChartType.None) w.Chart = ChartType.Bar;
            if (src.Kind != WidgetKind.Chart) w.Chart = ChartType.None;
        }
        db.Widgets.Add(w);
        await db.SaveChangesAsync();
        return Done(null, "Đã thêm widget.", route: new { edit = true });
    }

    [HttpPost]
    public async Task<IActionResult> RemoveWidget(int id)
    {
        var uid = Me.Id!.Value;
        var map = await CopyDefaultsAsync(uid);
        var w = await OwnWidget(map(id), uid);
        if (w is not null) { db.Widgets.Remove(w); await db.SaveChangesAsync(); }
        return Done(null, "Đã xóa widget.", route: new { edit = true });
    }

    /// <summary>
    /// Bảo đảm người dùng có bố cục riêng. Nếu vừa sao chép từ mặc định, trả về hàm đổi id widget mặc định
    /// (đang hiển thị trên trang) sang id widget riêng tương ứng.
    /// </summary>
    private async Task<Func<int, int>> CopyDefaultsAsync(int uid)
    {
        if (await db.Widgets.AnyAsync(w => w.UserId == uid)) return id => id;
        var defaults = await db.Widgets.Where(w => w.UserId == null).OrderBy(w => w.Order).Select(w => w.Id).ToListAsync();
        await widgets.EnsureOwnAsync(uid);
        var own = await db.Widgets.Where(w => w.UserId == uid).OrderBy(w => w.Order).Select(w => w.Id).ToListAsync();
        return id => defaults.IndexOf(id) is var k && k >= 0 && k < own.Count ? own[k] : -1;
    }

    /// <summary>Lưu thứ tự + độ rộng sau khi kéo thả (gọi bằng fetch, JSON).</summary>
    [HttpPost]
    public async Task<IActionResult> SaveLayout([FromBody] List<LayoutItem> items)
    {
        var uid = Me.Id!.Value;
        var map = await CopyDefaultsAsync(uid);
        var own = await db.Widgets.Where(w => w.UserId == uid).ToListAsync();
        for (var i = 0; i < items.Count; i++)
        {
            if (own.FirstOrDefault(w => w.Id == map(items[i].Id)) is { } w)
            {
                w.Order = i;
                if (Widths.Contains(items[i].Width)) w.Width = items[i].Width;
            }
        }
        await db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    [HttpPost]
    public async Task<IActionResult> ResetLayout()
    {
        var uid = Me.Id!.Value;
        db.Widgets.RemoveRange(db.Widgets.Where(w => w.UserId == uid));
        await db.SaveChangesAsync();
        return Done(null, "Đã khôi phục bố cục mặc định.");
    }

    /// <summary>Đặt bố cục hiện tại của mình làm mặc định cho mọi người chưa tùy chỉnh.</summary>
    [HttpPost, Perm(P.DashboardDefault)]
    public async Task<IActionResult> SaveAsDefault()
    {
        var uid = Me.Id!.Value;
        var own = await db.Widgets.AsNoTracking().Where(w => w.UserId == uid).OrderBy(w => w.Order).ToListAsync();
        if (own.Count == 0) return Done("Bạn chưa tùy chỉnh bố cục.", "", route: new { edit = true });
        db.Widgets.RemoveRange(db.Widgets.Where(w => w.UserId == null));
        db.Widgets.AddRange(own.Select(w => new DashboardWidget
        {
            UserId = null, Order = w.Order, Width = w.Width, Kind = w.Kind, Source = w.Source, DatasetId = w.DatasetId,
            Chart = w.Chart, Title = w.Title, LabelColumn = w.LabelColumn, ValueColumns = w.ValueColumns
        }));
        await db.SaveChangesAsync();
        return Done(null, "Đã lưu làm bố cục mặc định của hệ thống.");
    }

    private Task<DashboardWidget?> OwnWidget(int id, int uid) => db.Widgets.FirstOrDefaultAsync(w => w.Id == id && w.UserId == uid);
    private static string? Trim(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim() is var t && t.Length > max ? t[..max] : s.Trim();

    [AllowAnonymous]
    public IActionResult Error() => View();

    [AllowAnonymous, Route("/Home/Status/{code:int}")]
    public IActionResult Status(int code)
    {
        ViewBag.Code = code;
        return View();
    }
}
