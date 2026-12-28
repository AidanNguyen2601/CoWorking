using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;
using static CoWorking.Web.Infrastructure.Lang;

namespace CoWorking.Web.Services;

/// <summary>Bộ lọc chung của báo cáo chuẩn.</summary>
public class ReportFilter
{
    public int Year { get; set; } = DateTime.Today.Year;
    public DateTime From { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public DateTime To { get; set; } = DateTime.Today;
    public DateTime AsOf { get; set; } = DateTime.Today;
    public int Days { get; set; } = 60;
    public int? BuildingId { get; set; }
}

[Flags] public enum FilterKind { None = 0, Year = 1, Range = 2, AsOf = 4, Days = 8, Building = 16 }

public record ReportInfo(string Key, string Group, string Name, string Description, FilterKind Filters, string Permission);

public class StandardReports(AppDbContext db, CurrentUser me)
{
    public static readonly ReportInfo[] Catalog =
    [
        new("revenue", "Doanh thu", "Doanh thu theo kỳ", "Phải thu (theo kỳ cước, gồm VAT) và đã thu (theo ngày nhận tiền) từng tháng trong năm.", FilterKind.Year | FilterKind.Building, P.ReportsStandard),
        new("customers", "Doanh thu", "Doanh thu theo khách hàng", "Tổng phải thu, đã thu, còn nợ của từng khách hàng trong năm.", FilterKind.Year | FilterKind.Building, P.ReportsStandard),
        new("payments", "Doanh thu", "Thu tiền theo phương thức", "Số giao dịch và số tiền thu theo tiền mặt, chuyển khoản, thẻ, ví.", FilterKind.Range | FilterKind.Building, P.ReportsStandard),
        new("aging", "Công nợ", "Tuổi nợ phải thu", "Công nợ còn lại của từng khách hàng chia theo số ngày quá hạn.", FilterKind.AsOf | FilterKind.Building, P.ReportsStandard),
        new("overdue", "Công nợ", "Hóa đơn quá hạn", "Danh sách hóa đơn đã quá hạn thu và số tiền còn nợ.", FilterKind.AsOf | FilterKind.Building, P.ReportsStandard),
        new("occupancy", "Vận hành", "Tỷ lệ lấp đầy theo không gian", "Số suất đã cho thuê bằng hợp đồng / tổng số suất tại một ngày.", FilterKind.AsOf | FilterKind.Building, P.ReportsStandard),
        new("expiring", "Vận hành", "Hợp đồng sắp hết hạn", "Hợp đồng hiệu lực sẽ hết hạn trong số ngày tới — dùng để chăm sóc gia hạn.", FilterKind.Days | FilterKind.Building, P.ReportsStandard),
        new("bookings", "Vận hành", "Đặt chỗ theo không gian", "Số lượt, số giờ, doanh thu và tỷ lệ hủy đặt chỗ của từng không gian.", FilterKind.Range | FilterKind.Building, P.ReportsStandard),
        new("services", "Vận hành", "Sử dụng dịch vụ", "Số lượt, số lượng và thành tiền theo từng dịch vụ.", FilterKind.Range | FilterKind.Building, P.ReportsStandard),
        new("tickets", "Chăm sóc", "Yêu cầu hỗ trợ theo mức độ", "Số yêu cầu theo mức độ và trạng thái trong khoảng thời gian.", FilterKind.Range | FilterKind.Building, P.ReportsStandard),
    ];

    public async Task<TableResult> RunAsync(string key, ReportFilter f)
    {
        // Chuẩn hóa bộ lọc ngay từ đầu để màn hình hiển thị đúng giá trị đã dùng để tính.
        f.Year = Math.Clamp(f.Year, 2000, 2100);
        f.Days = Math.Clamp(f.Days, 1, 365);
        if (f.To < f.From) (f.From, f.To) = (f.To, f.From);
        if (f.BuildingId is int b && !me.CanAccessBuilding(b)) f.BuildingId = null;
        var r = key switch
        {
            "revenue" => await Revenue(f),
            "customers" => await Customers(f),
            "payments" => await Payments(f),
            "aging" => await Aging(f),
            "overdue" => await Overdue(f),
            "occupancy" => await Occupancy(f),
            "expiring" => await Expiring(f),
            "bookings" => await BookingsBySpace(f),
            "services" => await Services(f),
            "tickets" => await Tickets(f),
            _ => new TableResult { Error = T("Không có báo cáo này.") }
        };
        r.Title = T(Catalog.FirstOrDefault(c => c.Key == key)?.Name ?? key);
        return r;
    }

    private IQueryable<Invoice> Invoices(ReportFilter f)
    {
        var q = db.Invoices.AsNoTracking().InScope(me).Where(i => i.Status != InvoiceStatus.Void);
        return f.BuildingId is int b ? q.Where(i => i.BuildingId == b) : q;
    }

    private async Task<TableResult> Revenue(ReportFilter f)
    {
        var year = Math.Clamp(f.Year, 2000, 2100);
        var prefix = $"{year}-";
        var inv = Invoices(f);
        var billed = await inv.Where(i => i.Period.StartsWith(prefix)).GroupBy(i => i.Period)
            .Select(g => new { g.Key, Total = g.Sum(i => i.Total), Paid = g.Sum(i => i.PaidAmount) }).ToListAsync();
        var from = new DateTime(year, 1, 1);
        var to = from.AddYears(1);
        var ids = inv.Select(i => i.Id);
        var paid = await db.Payments.AsNoTracking().Where(p => p.PaidAt >= from && p.PaidAt < to && ids.Contains(p.InvoiceId))
            .GroupBy(p => p.PaidAt.Month).Select(g => new { g.Key, Sum = g.Sum(p => p.Amount) }).ToListAsync();
        var r = new TableResult().Col(T("Kỳ")).Col(T("Phải thu"), "money").Col(T("Đã thu"), "money").Col(T("Còn nợ của kỳ"), "money");
        for (var m = 1; m <= 12; m++)
        {
            var b = billed.FirstOrDefault(x => x.Key == $"{year}-{m:00}");
            r.Add($"{m:00}/{year}", b?.Total ?? 0m, paid.FirstOrDefault(x => x.Key == m)?.Sum ?? 0m, (b?.Total ?? 0) - (b?.Paid ?? 0));
        }
        r.Totals = [T("Tổng"), r.Rows.Sum(x => (decimal)x[1]!), r.Rows.Sum(x => (decimal)x[2]!), r.Rows.Sum(x => (decimal)x[3]!)];
        r.Chart = new ChartSpec(ChartType.Bar, r.Columns[0], [r.Columns[1], r.Columns[2]]);
        return r;
    }

    private async Task<TableResult> Customers(ReportFilter f)
    {
        var prefix = $"{Math.Clamp(f.Year, 2000, 2100)}-";
        var rows = await Invoices(f).Where(i => i.Period.StartsWith(prefix))
            .GroupBy(i => new { i.CustomerId, i.Customer!.Name })
            .Select(g => new { g.Key.Name, Count = g.Count(), Total = g.Sum(i => i.Total), Paid = g.Sum(i => i.PaidAmount) })
            .OrderByDescending(x => x.Total).ToListAsync();
        var r = new TableResult().Col(T("Khách hàng")).Col(T("Số hóa đơn"), "int").Col(T("Phải thu"), "money").Col(T("Đã thu"), "money").Col(T("Còn nợ"), "money");
        foreach (var x in rows) r.Add(x.Name, x.Count, x.Total, x.Paid, x.Total - x.Paid);
        r.Totals = [T("Tổng"), rows.Sum(x => x.Count), rows.Sum(x => x.Total), rows.Sum(x => x.Paid), rows.Sum(x => x.Total - x.Paid)];
        r.Chart = new ChartSpec(ChartType.HBar, r.Columns[0], [r.Columns[2]]);
        return r;
    }

    private async Task<TableResult> Payments(ReportFilter f)
    {
        var to = f.To.Date.AddDays(1);
        var ids = Invoices(f).Select(i => i.Id);
        var rows = await db.Payments.AsNoTracking().Where(p => p.PaidAt >= f.From.Date && p.PaidAt < to && ids.Contains(p.InvoiceId))
            .GroupBy(p => p.Method).Select(g => new { g.Key, Count = g.Count(), Sum = g.Sum(p => p.Amount) }).ToListAsync();
        var r = new TableResult().Col(T("Phương thức")).Col(T("Số giao dịch"), "int").Col(T("Số tiền"), "money").Col(T("Tỷ trọng"), "pct");
        var total = rows.Sum(x => x.Sum);
        foreach (var x in rows.OrderByDescending(x => x.Sum)) r.Add(x.Key.Label(), x.Count, x.Sum, total == 0 ? 0m : Math.Round(x.Sum * 100 / total, 1));
        r.Totals = [T("Tổng"), rows.Sum(x => x.Count), total, total == 0 ? 0m : 100m];
        r.Chart = new ChartSpec(ChartType.HBar, r.Columns[0], [r.Columns[2]]);
        return r;
    }

    private async Task<TableResult> Aging(ReportFilter f)
    {
        var asOf = f.AsOf.Date;
        var open = await Invoices(f).Where(i => i.Total > i.PaidAmount && i.IssueDate <= asOf)
            .Select(i => new { i.Customer!.Name, i.DueDate, Due = i.Total - i.PaidAmount }).ToListAsync();
        var r = new TableResult().Col(T("Khách hàng")).Col(T("Chưa đến hạn"), "money").Col(T("1–30 ngày"), "money")
            .Col(T("31–60 ngày"), "money").Col(T("61–90 ngày"), "money").Col(T("Trên 90 ngày"), "money").Col(T("Tổng nợ"), "money");
        foreach (var g in open.GroupBy(x => x.Name).OrderByDescending(g => g.Sum(x => x.Due)))
        {
            decimal Bucket(int lo, int hi) => g.Where(x => (asOf - x.DueDate.Date).Days is var d && d >= lo && d <= hi).Sum(x => x.Due);
            r.Add(g.Key, Bucket(int.MinValue, 0), Bucket(1, 30), Bucket(31, 60), Bucket(61, 90), Bucket(91, int.MaxValue), g.Sum(x => x.Due));
        }
        r.Totals = [T("Tổng"), .. Enumerable.Range(1, 6).Select(i => (object?)r.Rows.Sum(x => (decimal)x[i]!))];
        r.Chart = new ChartSpec(ChartType.HBar, r.Columns[0], [r.Columns[6]]);
        return r;
    }

    private async Task<TableResult> Overdue(ReportFilter f)
    {
        var asOf = f.AsOf.Date;
        var rows = await Invoices(f).Where(i => i.Total > i.PaidAmount && i.DueDate < asOf)
            .OrderBy(i => i.DueDate)
            .Select(i => new { i.Number, Customer = i.Customer!.Name, Building = i.Building!.Code, i.Period, i.DueDate, Due = i.Total - i.PaidAmount }).ToListAsync();
        var r = new TableResult().Col(T("Số hóa đơn")).Col(T("Khách hàng")).Col(T("Tòa nhà")).Col(T("Kỳ")).Col(T("Hạn thu"), "date")
            .Col(T("Số ngày quá hạn"), "int").Col(T("Còn nợ"), "money");
        foreach (var x in rows) r.Add(x.Number, x.Customer, x.Building, x.Period, x.DueDate, (asOf - x.DueDate.Date).Days, x.Due);
        r.Totals = [T("Tổng"), null, null, null, null, null, rows.Sum(x => x.Due)];
        return r;
    }

    private async Task<TableResult> Occupancy(ReportFilter f)
    {
        var day = f.AsOf.Date;
        var spaces = db.Spaces.AsNoTracking().InScope(me).Where(s => s.IsActive && s.Type <= SpaceType.PrivateOffice);
        if (f.BuildingId is int b) spaces = spaces.Where(s => s.BuildingId == b);
        var list = await spaces.Include(s => s.Building).OrderBy(s => s.Building!.Code).ThenBy(s => s.Code).ToListAsync();
        var ids = list.Select(s => s.Id).ToList();
        var leased = await db.ContractLines.AsNoTracking()
            .Where(l => ids.Contains(l.SpaceId) && (l.Contract!.Status == ContractStatus.Active || l.Contract.Status == ContractStatus.Terminated)
                        && l.Contract.StartDate <= day && l.Contract.EndDate >= day)
            .GroupBy(l => l.SpaceId).Select(g => new { g.Key, Qty = g.Sum(l => l.Quantity) }).ToListAsync();
        var r = new TableResult().Col(T("Tòa nhà")).Col(T("Mã")).Col(T("Không gian")).Col(T("Loại")).Col(T("Tổng suất"), "int")
            .Col(T("Đã cho thuê"), "int").Col(T("Còn trống"), "int").Col(T("Tỷ lệ lấp đầy (%)"), "pct");
        foreach (var s in list)
        {
            var used = leased.FirstOrDefault(x => x.Key == s.Id)?.Qty ?? 0;
            r.Add(s.Building!.Code, s.Code, s.Name, s.Type.Label(), s.Units, used, Math.Max(s.Units - used, 0), Math.Round(used * 100m / s.Units, 1));
        }
        var tot = r.Rows.Sum(x => (int)x[4]!); var usedAll = r.Rows.Sum(x => (int)x[5]!);
        r.Totals = [T("Tổng"), null, null, null, tot, usedAll, tot - usedAll, tot == 0 ? 0m : Math.Round(usedAll * 100m / tot, 1)];
        r.Chart = new ChartSpec(ChartType.HBar, r.Columns[1], [r.Columns[7]]);
        return r;
    }

    private async Task<TableResult> Expiring(ReportFilter f)
    {
        var today = DateTime.Today;
        var until = today.AddDays(Math.Clamp(f.Days, 1, 365));
        var q = db.Contracts.AsNoTracking().InScope(me).Where(c => c.Status == ContractStatus.Active && c.EndDate >= today && c.EndDate <= until);
        if (f.BuildingId is int b) q = q.Where(c => c.BuildingId == b);
        var rows = await q.Include(c => c.Customer).Include(c => c.Building).Include(c => c.Lines).OrderBy(c => c.EndDate).ToListAsync();
        var r = new TableResult().Col(T("Số hợp đồng")).Col(T("Khách hàng")).Col(T("Tòa nhà")).Col(T("Từ ngày"), "date").Col(T("Đến ngày"), "date")
            .Col(T("Còn lại (ngày)"), "int").Col(T("Tiền thuê/tháng"), "money").Col(T("Tiền cọc"), "money");
        foreach (var c in rows) r.Add(c.Number, c.Customer!.Name, c.Building?.Code, c.StartDate, c.EndDate, (c.EndDate - today).Days, c.MonthlyTotal, c.Deposit);
        r.Totals = [T("Tổng"), null, null, null, null, null, rows.Sum(c => c.MonthlyTotal), rows.Sum(c => c.Deposit)];
        return r;
    }

    private async Task<TableResult> BookingsBySpace(ReportFilter f)
    {
        var to = f.To.Date.AddDays(1);
        var q = db.Bookings.AsNoTracking().InScope(me).Where(x => x.Start >= f.From.Date && x.Start < to);
        if (f.BuildingId is int b) q = q.Where(x => x.Space!.BuildingId == b);
        var list = await q.Select(x => new { Building = x.Space!.Building!.Code, x.Space.Code, x.Space.Name, x.Start, x.End, x.Amount, x.Status }).ToListAsync();
        var r = new TableResult().Col(T("Tòa nhà")).Col(T("Mã")).Col(T("Không gian")).Col(T("Số lượt"), "int").Col(T("Số giờ"), "num")
            .Col(T("Doanh thu"), "money").Col(T("Tỷ lệ hủy (%)"), "pct");
        foreach (var g in list.GroupBy(x => (x.Building, x.Code, x.Name)).OrderByDescending(g => g.Where(x => x.Status != BookingStatus.Cancelled).Sum(x => x.Amount)))
        {
            var ok = g.Where(x => x.Status != BookingStatus.Cancelled).ToList();
            r.Add(g.Key.Building, g.Key.Code, g.Key.Name, ok.Count, Math.Round((decimal)ok.Sum(x => (x.End - x.Start).TotalHours), 1),
                ok.Sum(x => x.Amount), Math.Round(g.Count(x => x.Status == BookingStatus.Cancelled) * 100m / g.Count(), 1));
        }
        r.Totals = [T("Tổng"), null, null, r.Rows.Sum(x => (int)x[3]!), r.Rows.Sum(x => (decimal)x[4]!), r.Rows.Sum(x => (decimal)x[5]!), null];
        r.Chart = new ChartSpec(ChartType.HBar, r.Columns[1], [r.Columns[5]]);
        return r;
    }

    private async Task<TableResult> Services(ReportFilter f)
    {
        var to = f.To.Date.AddDays(1);
        var q = db.ServiceUsages.AsNoTracking().InScope(me).Where(u => u.Date >= f.From.Date && u.Date < to);
        if (f.BuildingId is int b) q = q.Where(u => u.BuildingId == b);
        var rows = await q.GroupBy(u => new { u.ServiceItem!.Name, u.ServiceItem.UnitName })
            .Select(g => new { g.Key.Name, g.Key.UnitName, Count = g.Count(), Qty = g.Sum(u => u.Quantity), Amount = g.Sum(u => u.Quantity * u.Price) })
            .OrderByDescending(x => x.Amount).ToListAsync();
        var r = new TableResult().Col(T("Dịch vụ")).Col(T("Đơn vị tính")).Col(T("Số lượt"), "int").Col(T("Số lượng"), "num").Col(T("Thành tiền"), "money");
        foreach (var x in rows) r.Add(x.Name, x.UnitName, x.Count, x.Qty, Math.Round(x.Amount, 0));
        r.Totals = [T("Tổng"), null, rows.Sum(x => x.Count), null, rows.Sum(x => Math.Round(x.Amount, 0))];
        r.Chart = new ChartSpec(ChartType.HBar, r.Columns[0], [r.Columns[4]]);
        return r;
    }

    private async Task<TableResult> Tickets(ReportFilter f)
    {
        var to = f.To.Date.AddDays(1);
        var q = db.Tickets.AsNoTracking().InScope(me).Where(t => t.CreatedAt >= f.From.Date && t.CreatedAt < to);
        if (f.BuildingId is int b) q = q.Where(t => t.BuildingId == b);
        var rows = await q.GroupBy(t => new { t.Priority, t.Status }).Select(g => new { g.Key.Priority, g.Key.Status, Count = g.Count() }).ToListAsync();
        var r = new TableResult().Col(T("Mức độ"));
        foreach (var s in Enum.GetValues<TicketStatus>()) r.Col(s.Label(), "int");
        r.Col(T("Tổng"), "int");
        foreach (var p in Enum.GetValues<TicketPriority>().Reverse())
        {
            var counts = Enum.GetValues<TicketStatus>().Select(s => rows.FirstOrDefault(x => x.Priority == p && x.Status == s)?.Count ?? 0).ToList();
            r.Add([p.Label(), .. counts.Cast<object?>(), counts.Sum()]);
        }
        r.Totals = [T("Tổng"), .. Enumerable.Range(1, r.Columns.Count - 1).Select(i => (object?)r.Rows.Sum(x => (int)x[i]!))];
        r.Chart = new ChartSpec(ChartType.Bar, r.Columns[0], Enum.GetValues<TicketStatus>().Select(s => s.Label()).ToArray());
        return r;
    }
}
