namespace CoWorking.Web.Models;

/// <summary>Danh mục quyền theo tính năng. Mã quyền = "Tính năng.Thao tác".</summary>
public static class P
{
    public const string BuildingsView = "Buildings.View", BuildingsEdit = "Buildings.Edit";
    public const string SpacesView = "Spaces.View", SpacesEdit = "Spaces.Edit";
    public const string CustomersView = "Customers.View", CustomersEdit = "Customers.Edit";
    public const string ContractsView = "Contracts.View", ContractsEdit = "Contracts.Edit", ContractsApprove = "Contracts.Approve";
    public const string BookingsView = "Bookings.View", BookingsEdit = "Bookings.Edit";
    public const string ServicesView = "Services.View", ServicesManage = "Services.Manage", ServicesUse = "Services.Use";
    public const string InvoicesView = "Invoices.View", InvoicesGenerate = "Invoices.Generate", InvoicesPay = "Invoices.Pay", InvoicesVoid = "Invoices.Void";
    public const string TicketsView = "Tickets.View", TicketsEdit = "Tickets.Edit";
    public const string ReportsStandard = "Reports.Standard", ReportsDynamic = "Reports.Dynamic", ReportsDesign = "Reports.Design";
    public const string DashboardDefault = "Dashboard.Default";
    public const string AdminUsers = "Admin.Users", AdminGroups = "Admin.Groups", AdminAudit = "Admin.Audit", AdminSettings = "Admin.Settings";

    public record Feature(string Name, (string Code, string Action)[] Actions);

    /// <summary>Ma trận tính năng × thao tác hiển thị trên màn hình phân quyền.</summary>
    public static readonly Feature[] Features =
    [
        new("Tòa nhà", [(BuildingsView, "Xem"), (BuildingsEdit, "Thêm/sửa")]),
        new("Không gian", [(SpacesView, "Xem"), (SpacesEdit, "Thêm/sửa")]),
        new("Khách hàng", [(CustomersView, "Xem"), (CustomersEdit, "Thêm/sửa")]),
        new("Hợp đồng", [(ContractsView, "Xem"), (ContractsEdit, "Thêm/sửa"), (ContractsApprove, "Kích hoạt/thanh lý")]),
        new("Đặt chỗ", [(BookingsView, "Xem"), (BookingsEdit, "Đặt/nhận/trả/hủy")]),
        new("Dịch vụ", [(ServicesView, "Xem"), (ServicesManage, "Quản lý danh mục"), (ServicesUse, "Ghi nhận sử dụng")]),
        new("Hóa đơn", [(InvoicesView, "Xem"), (InvoicesGenerate, "Lập hóa đơn"), (InvoicesPay, "Thu tiền"), (InvoicesVoid, "Hủy hóa đơn")]),
        new("Hỗ trợ", [(TicketsView, "Xem"), (TicketsEdit, "Thêm/sửa")]),
        new("Báo cáo", [(ReportsStandard, "Báo cáo chuẩn"), (ReportsDynamic, "Báo cáo động"), (ReportsDesign, "Thiết kế dataset/báo cáo")]),
        new("Dashboard", [(DashboardDefault, "Sửa bố cục mặc định")]),
        new("Quản trị", [(AdminUsers, "Người dùng"), (AdminGroups, "Nhóm quyền"), (AdminAudit, "Nhật ký thao tác"), (AdminSettings, "Cài đặt hệ thống")]),
    ];

    public static readonly string[] All = Features.SelectMany(f => f.Actions.Select(a => a.Code)).ToArray();

    public static readonly string[] AllViews =
        [BuildingsView, SpacesView, CustomersView, ContractsView, BookingsView, ServicesView, InvoicesView, TicketsView];

    /// <summary>Nhóm quyền mặc định, tương ứng 4 vai trò cũ.</summary>
    public static readonly (string Name, string Description, string LegacyRole, string[] Perms)[] DefaultGroups =
    [
        ("Quản trị hệ thống", "Toàn quyền", "Admin", All),
        ("Kinh doanh", "Khách hàng, hợp đồng, đặt chỗ", "Sales",
            [.. AllViews, CustomersEdit, ContractsEdit, ContractsApprove, BookingsEdit, TicketsEdit, ReportsStandard, ReportsDynamic]),
        ("Lễ tân", "Đặt chỗ, khách hàng, dịch vụ, hỗ trợ", "Reception",
            [.. AllViews, CustomersEdit, BookingsEdit, ServicesUse, TicketsEdit]),
        ("Kế toán", "Hóa đơn, thu tiền, báo cáo", "Accountant",
            [.. AllViews, ServicesUse, InvoicesGenerate, InvoicesPay, InvoicesVoid, ReportsStandard, ReportsDynamic]),
    ];
}
