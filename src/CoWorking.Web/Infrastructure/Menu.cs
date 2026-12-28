using CoWorking.Web.Models;

namespace CoWorking.Web.Infrastructure;

/// <summary>Một mục menu. Shortcut là phím thứ hai sau "g" (vd: g h → Hợp đồng).</summary>
public record MenuItem(string Text, string Controller, string Action, string Icon, string? Shortcut, string[] Permissions);
public record MenuGroup(string Key, string Text, string Icon, MenuItem[] Items);

public static class Menu
{
    public static readonly MenuGroup[] Groups =
    [
        new("home", "Tổng quan", "bi-speedometer2", [
            new("Dashboard", "Home", "Index", "bi-grid-1x2", "d", []),
        ]),
        new("catalog", "Danh mục", "bi-buildings", [
            new("Tòa nhà", "Buildings", "Index", "bi-building", "b", [P.BuildingsView]),
            new("Không gian", "Spaces", "Index", "bi-door-open", "s", [P.SpacesView]),
            new("Danh mục dịch vụ", "Services", "Catalog", "bi-cup-hot", "v", [P.ServicesView]),
        ]),
        new("sales", "Kinh doanh", "bi-briefcase", [
            new("Khách hàng", "Customers", "Index", "bi-people", "c", [P.CustomersView]),
            new("Hợp đồng", "Contracts", "Index", "bi-file-earmark-text", "h", [P.ContractsView]),
            new("Đặt chỗ", "Bookings", "Index", "bi-calendar-check", "o", [P.BookingsView]),
            new("Ghi nhận dịch vụ", "Services", "Index", "bi-receipt", "u", [P.ServicesView]),
        ]),
        new("finance", "Tài chính", "bi-cash-coin", [
            new("Hóa đơn", "Invoices", "Index", "bi-file-earmark-ruled", "i", [P.InvoicesView]),
            new("Nhật ký thu tiền", "Invoices", "Payments", "bi-wallet2", "y", [P.InvoicesView]),
        ]),
        new("support", "Chăm sóc", "bi-life-preserver", [
            new("Yêu cầu hỗ trợ", "Tickets", "Index", "bi-chat-left-dots", "t", [P.TicketsView]),
        ]),
        new("reports", "Báo cáo", "bi-bar-chart-line", [
            new("Báo cáo chuẩn", "Reports", "Index", "bi-clipboard-data", "r", [P.ReportsStandard]),
            new("Báo cáo động", "DynamicReports", "Index", "bi-table", "e", [P.ReportsDynamic, P.ReportsDesign]),
            new("Dataset T-SQL", "Datasets", "Index", "bi-database", "q", [P.ReportsDesign]),
        ]),
        new("admin", "Quản trị", "bi-shield-lock", [
            new("Người dùng", "Users", "Index", "bi-person-gear", "n", [P.AdminUsers]),
            new("Nhóm quyền", "Groups", "Index", "bi-person-lock", "p", [P.AdminGroups]),
            new("Nhật ký thao tác", "Audit", "Index", "bi-journal-text", "l", [P.AdminAudit]),
            new("Cài đặt hệ thống", "Settings", "System", "bi-sliders", "x", [P.AdminSettings]),
        ]),
        new("help", "Trợ giúp", "bi-question-circle", [
            new("Hướng dẫn sử dụng", "Help", "Index", "bi-book", "g", []),
            new("Kịch bản nghiệp vụ", "Help", "Scenarios", "bi-signpost-split", "k", []),
            new("Cấu hình giao diện", "Settings", "Ui", "bi-palette", "a", []),
        ]),
    ];

    public static IEnumerable<MenuGroup> For(CurrentUser me) =>
        Groups.Select(g => g with { Items = g.Items.Where(i => i.Permissions.Length == 0 || me.HasAny(i.Permissions)).ToArray() })
            .Where(g => g.Items.Length > 0);
}
