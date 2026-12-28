using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;
using static CoWorking.Web.Infrastructure.Lang;

namespace CoWorking.Web.Services;

public record WidgetSource(string Key, WidgetKind Kind, string Title, string? Permission, int Width, string? Link);

public class WidgetView
{
    public required DashboardWidget Widget { get; init; }
    public string Title { get; set; } = "";
    public string? Value { get; set; }
    public string? Sub { get; set; }
    public TableResult? Table { get; set; }
    public string? Link { get; set; }
    public string? Error { get; set; }
}

public class WidgetService(AppDbContext db, CurrentUser me, DatasetRunner runner)
{
    public static readonly WidgetSource[] Sources =
    [
        new("kpi.bookingsToday", WidgetKind.Kpi, "Đặt chỗ hôm nay", P.BookingsView, 3, "/Bookings"),
        new("kpi.openTickets", WidgetKind.Kpi, "Yêu cầu đang mở", P.TicketsView, 3, "/Tickets"),
        new("kpi.receivable", WidgetKind.Kpi, "Công nợ phải thu", P.InvoicesView, 3, "/Invoices?status=Unpaid"),
        new("kpi.collectedMonth", WidgetKind.Kpi, "Đã thu tháng này", P.InvoicesView, 3, "/Invoices/Payments"),
        new("kpi.occupancy", WidgetKind.Kpi, "Tỷ lệ lấp đầy", P.SpacesView, 3, "/Reports/Run/occupancy"),
        new("kpi.activeContracts", WidgetKind.Kpi, "Hợp đồng hiệu lực", P.ContractsView, 3, "/Contracts?status=Active"),
        new("kpi.overdue", WidgetKind.Kpi, "Nợ quá hạn", P.InvoicesView, 3, "/Reports/Run/overdue"),
        new("chart.revenue", WidgetKind.Chart, "Doanh thu 12 tháng", P.InvoicesView, 8, "/Reports/Run/revenue"),
        new("chart.occupancy", WidgetKind.Chart, "Lấp đầy theo tòa nhà (%)", P.SpacesView, 4, "/Reports/Run/occupancy"),
        new("chart.bookings", WidgetKind.Chart, "Lượt đặt chỗ 14 ngày gần đây", P.BookingsView, 6, "/Reports/Run/bookings"),
        new("chart.payMethods", WidgetKind.Chart, "Thu tiền theo phương thức (năm nay)", P.InvoicesView, 6, "/Reports/Run/payments"),
        new("list.expiring", WidgetKind.List, "Hợp đồng hết hạn trong 30 ngày", P.ContractsView, 6, "/Reports/Run/expiring"),
        new("list.overdue", WidgetKind.List, "Hóa đơn quá hạn", P.InvoicesView, 6, "/Reports/Run/overdue"),
        new("list.openTickets", WidgetKind.List, "Yêu cầu hỗ trợ đang mở", P.TicketsView, 6, "/Tickets"),
        new("list.todayBookings", WidgetKind.List, "Lịch đặt chỗ hôm nay", P.BookingsView, 6, "/Bookings"),
    ];

    public static readonly string[] DefaultLayout =
    [
        "kpi.bookingsToday", "kpi.openTickets", "kpi.receivable", "kpi.collectedMonth",
        "chart.revenue", "chart.occupancy", "list.expiring", "list.overdue", "chart.bookings", "list.openTickets"
    ];

    public static List<DashboardWidget> NewDefaultWidgets(int? userId) =>
        DefaultLayout.Select((k, i) => Sources.First(s => s.Key == k) is var s
            ? new DashboardWidget { UserId = userId, Order = i, Kind = s.Kind, Source = s.Key, Width = s.Width, Chart = s.Kind == WidgetKind.Chart ? ChartType.Bar : ChartType.None }
            : null!).ToList();

    /// <summary>Bố cục của người dùng; chưa tùy chỉnh thì dùng bố cục mặc định của hệ thống.</summary>
    public async Task<(List<DashboardWidget> Widgets, bool IsOwn)> LayoutAsync()
    {
        var own = await db.Widgets.AsNoTracking().Where(w => w.UserId == me.Id).OrderBy(w => w.Order).ToListAsync();
        if (own.Count > 0) return (own, true);
        return (await db.Widgets.AsNoTracking().Where(w => w.UserId == null).OrderBy(w => w.Order).ToListAsync(), false);
    }

    /// <summary>Lần đầu tùy chỉnh: sao chép bố cục mặc định sang riêng người dùng.</summary>
    public async Task EnsureOwnAsync(int userId)
    {
        if (await db.Widgets.AnyAsync(w => w.UserId == userId)) return;
        var defaults = await db.Widgets.AsNoTracking().Where(w => w.UserId == null).OrderBy(w => w.Order).ToListAsync();
        db.Widgets.AddRange(defaults.Select(d => new DashboardWidget
        {
            UserId = userId, Order = d.Order, Width = d.Width, Kind = d.Kind, Source = d.Source, DatasetId = d.DatasetId,
            Chart = d.Chart, Title = d.Title, LabelColumn = d.LabelColumn, ValueColumns = d.ValueColumns
        }));
        await db.SaveChangesAsync();
    }

    public bool CanSee(DashboardWidget w) =>
        w.Kind == WidgetKind.Dataset ? me.HasAny(P.ReportsDynamic, P.ReportsDesign)
        : Sources.FirstOrDefault(s => s.Key == w.Source) is { } s && (s.Permission is null || me.Has(s.Permission));

    public async Task<WidgetView> RenderAsync(DashboardWidget w)
    {
        var src = Sources.FirstOrDefault(s => s.Key == w.Source);
        var v = new WidgetView { Widget = w, Title = w.Title is { Length: > 0 } ? w.Title : T(src?.Title ?? "Widget"), Link = src?.Link };
        try
        {
            if (w.Kind == WidgetKind.Dataset) await FromDataset(v);
            else await BuiltIn(v);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.SqlClient.SqlException)
        {
            v.Error = ex.Message;
        }
        return v;
    }

    private async Task FromDataset(WidgetView v)
    {
        var w = v.Widget;
        var ds = await db.Datasets.AsNoTracking().FirstOrDefaultAsync(d => d.Id == w.DatasetId);
        if (ds is null) { v.Error = T("Dataset không còn tồn tại."); return; }
        if (w.Title is not { Length: > 0 }) v.Title = ds.Name;
        var t = await runner.RunAsync(ds, new Dictionary<string, string?>(), 200);
        if (t.Error is not null) { v.Error = t.Error; return; }
        v.Link = $"/Datasets/Run/{ds.Id}";
        if (w.Chart == ChartType.None && t.Columns.Count > 0 && t.Rows.Count == 1 && t.Columns.Count <= 2)
        {
            v.Value = Ui.Cell(t.Rows[0][^1], t.Formats[^1]);
            v.Sub = t.Columns[^1];
            return;
        }
        var label = w.LabelColumn is { Length: > 0 } ? w.LabelColumn : t.Columns.FirstOrDefault();
        var values = (w.ValueColumns ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (values.Length == 0) values = t.Columns.Where((c, i) => t.Formats[i] is "int" or "num" or "money" && c != label).Take(1).ToArray();
        if (w.Chart != ChartType.None && label is not null) t.Chart = new ChartSpec(w.Chart, label, values);
        v.Table = t;
    }

    private async Task BuiltIn(WidgetView v)
    {
        var today = DateTime.Today;
        var month = new DateTime(today.Year, today.Month, 1);
        var invoices = db.Invoices.AsNoTracking().InScope(me);
        var open = invoices.Where(i => i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Partial);
        switch (v.Widget.Source)
        {
            case "kpi.bookingsToday":
                v.Value = (await db.Bookings.InScope(me).CountAsync(b => b.Status != BookingStatus.Cancelled && b.Start < today.AddDays(1) && b.End > today)).Num();
                v.Sub = T("lượt, không tính đã hủy");
                break;
            case "kpi.openTickets":
                v.Value = (await db.Tickets.InScope(me).CountAsync(t => t.Status != TicketStatus.Resolved)).Num();
                v.Sub = T("{0} gấp", await db.Tickets.InScope(me).CountAsync(t => t.Status != TicketStatus.Resolved && t.Priority == TicketPriority.High));
                break;
            case "kpi.receivable":
                v.Value = (await open.SumAsync(i => (decimal?)(i.Total - i.PaidAmount)) ?? 0).Money();
                v.Sub = T("{0} hóa đơn chưa thu đủ", await open.CountAsync());
                break;
            case "kpi.collectedMonth":
                v.Value = (await db.Payments.AsNoTracking().InScope(me, db.Invoices).Where(p => p.PaidAt >= month).SumAsync(p => (decimal?)p.Amount) ?? 0).Money();
                v.Sub = T("từ {0}", month.D());
                break;
            case "kpi.occupancy":
            {
                var (total, used) = await OccupancyAsync(today, null);
                v.Value = total == 0 ? "–" : $"{Math.Round(used * 100m / total, 1).Num()}%";
                v.Sub = T("{0}/{1} suất chỗ ngồi và văn phòng", used, total);
                break;
            }
            case "kpi.activeContracts":
                v.Value = (await db.Contracts.InScope(me).CountAsync(c => c.Status == ContractStatus.Active && c.EndDate >= today)).Num();
                v.Sub = T("{0} hết hạn trong 30 ngày", await db.Contracts.InScope(me).CountAsync(c => c.Status == ContractStatus.Active && c.EndDate >= today && c.EndDate <= today.AddDays(30)));
                break;
            case "kpi.overdue":
                v.Value = (await open.Where(i => i.DueDate < today).SumAsync(i => (decimal?)(i.Total - i.PaidAmount)) ?? 0).Money();
                v.Sub = T("{0} hóa đơn quá hạn", await open.CountAsync(i => i.DueDate < today));
                break;
            case "chart.revenue":
            {
                var t = new TableResult().Col(T("Tháng")).Col(T("Phải thu"), "money").Col(T("Đã thu"), "money");
                var start = month.AddMonths(-11);
                var periods = Enumerable.Range(0, 12).Select(i => start.AddMonths(i)).ToList();
                var keys = periods.Select(p => p.ToString("yyyy-MM")).ToList();
                var billed = await invoices.Where(i => i.Status != InvoiceStatus.Void && keys.Contains(i.Period))
                    .GroupBy(i => i.Period).Select(g => new { g.Key, Sum = g.Sum(i => i.Total) }).ToListAsync();
                var paid = await db.Payments.AsNoTracking().InScope(me, db.Invoices).Where(p => p.PaidAt >= start)
                    .GroupBy(p => new { p.PaidAt.Year, p.PaidAt.Month }).Select(g => new { g.Key.Year, g.Key.Month, Sum = g.Sum(p => p.Amount) }).ToListAsync();
                foreach (var p in periods)
                    t.Add(p.ToString("MM/yy"), billed.FirstOrDefault(b => b.Key == p.ToString("yyyy-MM"))?.Sum ?? 0m,
                        paid.FirstOrDefault(x => x.Year == p.Year && x.Month == p.Month)?.Sum ?? 0m);
                t.Chart = new ChartSpec(ChartType.Bar, t.Columns[0], [t.Columns[1], t.Columns[2]]);
                v.Table = t;
                break;
            }
            case "chart.occupancy":
            {
                var t = new TableResult().Col(T("Tòa nhà")).Col(T("Lấp đầy (%)"), "pct");
                foreach (var b in await db.Buildings.AsNoTracking().InScope(me).OrderBy(b => b.Code).ToListAsync())
                {
                    var (total, used) = await OccupancyAsync(today, b.Id);
                    if (total > 0) t.Add(b.Code, Math.Round(used * 100m / total, 1));
                }
                t.Chart = new ChartSpec(ChartType.HBar, t.Columns[0], [t.Columns[1]]);
                v.Table = t;
                break;
            }
            case "chart.bookings":
            {
                var from = today.AddDays(-13);
                var rows = await db.Bookings.AsNoTracking().InScope(me).Where(b => b.Status != BookingStatus.Cancelled && b.Start >= from && b.Start < today.AddDays(1))
                    .GroupBy(b => b.Start.Date).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
                var t = new TableResult().Col(T("Ngày")).Col(T("Lượt đặt"), "int");
                for (var d = from; d <= today; d = d.AddDays(1)) t.Add(d.ToString("dd/MM"), rows.FirstOrDefault(r => r.Key == d)?.Count ?? 0);
                t.Chart = new ChartSpec(ChartType.Line, t.Columns[0], [t.Columns[1]]);
                v.Table = t;
                break;
            }
            case "chart.payMethods":
            {
                var y = new DateTime(today.Year, 1, 1);
                var rows = await db.Payments.AsNoTracking().InScope(me, db.Invoices).Where(p => p.PaidAt >= y)
                    .GroupBy(p => p.Method).Select(g => new { g.Key, Sum = g.Sum(p => p.Amount) }).ToListAsync();
                var t = new TableResult().Col(T("Phương thức")).Col(T("Số tiền"), "money");
                foreach (var r in rows.OrderByDescending(r => r.Sum)) t.Add(r.Key.Label(), r.Sum);
                t.Chart = new ChartSpec(ChartType.HBar, t.Columns[0], [t.Columns[1]]);
                v.Table = t;
                break;
            }
            case "list.expiring":
            {
                var t = new TableResult().Col(T("Số hợp đồng")).Col(T("Khách hàng")).Col(T("Đến ngày"), "date");
                foreach (var c in await db.Contracts.AsNoTracking().InScope(me).Include(c => c.Customer)
                             .Where(c => c.Status == ContractStatus.Active && c.EndDate >= today && c.EndDate <= today.AddDays(30))
                             .OrderBy(c => c.EndDate).Take(8).ToListAsync())
                    t.Add(c.Number, c.Customer!.Name, c.EndDate);
                v.Table = t;
                break;
            }
            case "list.overdue":
            {
                var t = new TableResult().Col(T("Số hóa đơn")).Col(T("Khách hàng")).Col(T("Hạn thu"), "date").Col(T("Còn nợ"), "money");
                foreach (var i in await open.Include(i => i.Customer).Where(i => i.DueDate < today).OrderBy(i => i.DueDate).Take(8).ToListAsync())
                    t.Add(i.Number, i.Customer!.Name, i.DueDate, i.Total - i.PaidAmount);
                v.Table = t;
                break;
            }
            case "list.openTickets":
            {
                var t = new TableResult().Col(T("Tiêu đề")).Col(T("Khách hàng")).Col(T("Mức độ"));
                foreach (var x in await db.Tickets.AsNoTracking().InScope(me).Include(x => x.Customer).Where(x => x.Status != TicketStatus.Resolved)
                             .OrderByDescending(x => x.Priority).ThenBy(x => x.CreatedAt).Take(8).ToListAsync())
                    t.Add(x.Title, x.Customer!.Name, x.Priority.Label());
                v.Table = t;
                break;
            }
            case "list.todayBookings":
            {
                var t = new TableResult().Col(T("Giờ")).Col(T("Không gian")).Col(T("Khách hàng")).Col(T("Trạng thái"));
                foreach (var b in await db.Bookings.AsNoTracking().InScope(me).Include(b => b.Space).Include(b => b.Customer)
                             .Where(b => b.Status != BookingStatus.Cancelled && b.Start < today.AddDays(1) && b.End > today)
                             .OrderBy(b => b.Start).Take(10).ToListAsync())
                    t.Add($"{b.Start:HH:mm}–{b.End:HH:mm}", b.Space!.Code, b.Customer!.Name, b.Status.Label());
                v.Table = t;
                break;
            }
            default:
                v.Error = T("Nguồn dữ liệu không hợp lệ.");
                break;
        }
    }

    private async Task<(int Total, int Used)> OccupancyAsync(DateTime day, int? buildingId)
    {
        var spaces = db.Spaces.AsNoTracking().InScope(me).Where(s => s.IsActive && s.Type <= SpaceType.PrivateOffice);
        if (buildingId is int b) spaces = spaces.Where(s => s.BuildingId == b);
        var ids = spaces.Select(s => s.Id);
        var total = await spaces.SumAsync(s => (int?)s.Units) ?? 0;
        var used = await db.ContractLines.AsNoTracking()
            .Where(l => ids.Contains(l.SpaceId) && (l.Contract!.Status == ContractStatus.Active || l.Contract.Status == ContractStatus.Terminated)
                        && l.Contract.StartDate <= day && l.Contract.EndDate >= day)
            .SumAsync(l => (int?)l.Quantity) ?? 0;
        return (total, Math.Min(used, total));
    }
}
