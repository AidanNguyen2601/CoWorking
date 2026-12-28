using System.ComponentModel.DataAnnotations;

namespace CoWorking.Web.Models;

public enum SpaceType
{
    [Display(Name = "Chỗ ngồi linh hoạt")] HotDesk,
    [Display(Name = "Bàn cố định")] DedicatedDesk,
    [Display(Name = "Văn phòng riêng")] PrivateOffice,
    [Display(Name = "Phòng họp")] MeetingRoom,
    [Display(Name = "Phòng sự kiện")] EventHall,
    [Display(Name = "Văn phòng ảo")] VirtualOffice
}
public enum CustomerType { [Display(Name = "Cá nhân")] Individual, [Display(Name = "Doanh nghiệp")] Company }
public enum ContractStatus { [Display(Name = "Nháp")] Draft, [Display(Name = "Hiệu lực")] Active, [Display(Name = "Đã thanh lý")] Terminated, [Display(Name = "Đã hủy")] Cancelled }
public enum BookingUnit { [Display(Name = "Theo giờ")] Hour, [Display(Name = "Theo ngày")] Day }
public enum BookingStatus { [Display(Name = "Đã đặt")] Confirmed, [Display(Name = "Đã nhận chỗ")] CheckedIn, [Display(Name = "Hoàn tất")] Completed, [Display(Name = "Đã hủy")] Cancelled }
public enum InvoiceStatus { [Display(Name = "Chưa thu")] Unpaid, [Display(Name = "Thu một phần")] Partial, [Display(Name = "Đã thu")] Paid, [Display(Name = "Đã hủy")] Void }
public enum PaymentMethod { [Display(Name = "Tiền mặt")] Cash, [Display(Name = "Chuyển khoản")] BankTransfer, [Display(Name = "Thẻ")] Card, [Display(Name = "Ví điện tử")] EWallet }
public enum TicketStatus { [Display(Name = "Mới")] Open, [Display(Name = "Đang xử lý")] InProgress, [Display(Name = "Đã xong")] Resolved }
public enum TicketPriority { [Display(Name = "Thấp")] Low, [Display(Name = "Thường")] Normal, [Display(Name = "Gấp")] High }
public enum ChartType { [Display(Name = "Không có")] None, [Display(Name = "Cột")] Bar, [Display(Name = "Đường")] Line, [Display(Name = "Thanh ngang")] HBar }
public enum WidgetKind { [Display(Name = "Chỉ số")] Kpi, [Display(Name = "Biểu đồ")] Chart, [Display(Name = "Danh sách")] List, [Display(Name = "Từ dataset")] Dataset }

/// <summary>RowVersion: SQL Server tự tăng mỗi lần sửa — dùng để chống ghi đè khi hai người sửa cùng lúc.</summary>
public abstract class Entity
{
    public int Id { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

// ───────────── Người dùng, nhóm quyền, vùng dữ liệu ─────────────

public class AppUser : Entity
{
    [Required, StringLength(50), Display(Name = "Tên đăng nhập")] public string UserName { get; set; } = "";
    [Required, StringLength(100), Display(Name = "Họ tên")] public string FullName { get; set; } = "";
    [EmailAddress, StringLength(100)] public string? Email { get; set; }
    [Display(Name = "Đang hoạt động")] public bool IsActive { get; set; } = true;
    public string PasswordHash { get; set; } = "";
    /// <summary>Đổi khi khóa/đổi mật khẩu/đổi quyền để vô hiệu các phiên đang mở.</summary>
    [StringLength(40)] public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Vùng dữ liệu: true = mọi tòa nhà; false = chỉ các tòa trong <see cref="Buildings"/>.</summary>
    [Display(Name = "Mọi tòa nhà")] public bool AllBuildings { get; set; } = true;
    public int FailedLogins { get; set; }
    public DateTime? LockoutEnd { get; set; }
    public DateTime? LastLoginAt { get; set; }
    /// <summary>Cấu hình giao diện riêng (JSON của <see cref="UiSettings"/>); null = theo mặc định hệ thống.</summary>
    public string? UiSettings { get; set; }
    [StringLength(5)] public string Language { get; set; } = "vi";
    public List<UserGroupMember> Groups { get; set; } = [];
    public List<UserPermission> Permissions { get; set; } = [];
    public List<UserBuilding> Buildings { get; set; } = [];
}

public class PermissionGroup : Entity
{
    [Required, StringLength(100), Display(Name = "Tên nhóm quyền")] public string Name { get; set; } = "";
    [StringLength(300), Display(Name = "Mô tả")] public string? Description { get; set; }
    public List<GroupPermission> Permissions { get; set; } = [];
    public List<UserGroupMember> Members { get; set; } = [];
}

public class GroupPermission
{
    public int GroupId { get; set; }
    [StringLength(60)] public string Permission { get; set; } = "";
}

public class UserGroupMember
{
    public int UserId { get; set; }
    public int GroupId { get; set; }
    public PermissionGroup? Group { get; set; }
}

/// <summary>Quyền gán riêng cho người dùng: cấp thêm (IsGranted) hoặc tước (không IsGranted) so với nhóm.</summary>
public class UserPermission
{
    public int UserId { get; set; }
    [StringLength(60)] public string Permission { get; set; } = "";
    public bool IsGranted { get; set; } = true;
}

public class UserBuilding
{
    public int UserId { get; set; }
    public int BuildingId { get; set; }
    public Building? Building { get; set; }
}

// ───────────── Nghiệp vụ ─────────────

public class Building : Entity
{
    [Required, StringLength(20), Display(Name = "Mã")] public string Code { get; set; } = "";
    [Required, StringLength(150), Display(Name = "Tên tòa nhà")] public string Name { get; set; } = "";
    [Required, StringLength(250), Display(Name = "Địa chỉ")] public string Address { get; set; } = "";
    [Range(1, 200), Display(Name = "Số tầng")] public int Floors { get; set; } = 1;
    public List<Space> Spaces { get; set; } = [];
}

public class Space : Entity
{
    [Display(Name = "Tòa nhà")] public int BuildingId { get; set; }
    public Building? Building { get; set; }
    [Required, StringLength(20), Display(Name = "Mã không gian")] public string Code { get; set; } = "";
    [Required, StringLength(150), Display(Name = "Tên")] public string Name { get; set; } = "";
    [Display(Name = "Loại")] public SpaceType Type { get; set; }
    [Range(1, 200), Display(Name = "Tầng")] public int Floor { get; set; } = 1;
    [Range(1, 1000), Display(Name = "Sức chứa (người)")] public int Capacity { get; set; } = 1;
    /// <summary>Số suất bán đồng thời: khu hot desk = số ghế, phòng = 1.</summary>
    [Range(1, 1000), Display(Name = "Số suất cho thuê")] public int Units { get; set; } = 1;
    [Range(0, 1e12), Display(Name = "Giá giờ")] public decimal HourlyRate { get; set; }
    [Range(0, 1e12), Display(Name = "Giá ngày")] public decimal DailyRate { get; set; }
    [Range(0, 1e12), Display(Name = "Giá tháng")] public decimal MonthlyRate { get; set; }
    [Display(Name = "Đang khai thác")] public bool IsActive { get; set; } = true;
}

public class Customer : Entity
{
    [Display(Name = "Loại khách")] public CustomerType Type { get; set; }
    [Required, StringLength(200), Display(Name = "Tên khách hàng")] public string Name { get; set; } = "";
    [StringLength(20), Display(Name = "Mã số thuế")] public string? TaxCode { get; set; }
    [StringLength(100), Display(Name = "Người liên hệ")] public string? ContactName { get; set; }
    [Required, StringLength(20), Display(Name = "Điện thoại")] public string Phone { get; set; } = "";
    [EmailAddress, StringLength(100), Display(Name = "Email")] public string? Email { get; set; }
    [StringLength(250), Display(Name = "Địa chỉ")] public string? Address { get; set; }
}

public class Contract : Entity
{
    [StringLength(30), Display(Name = "Số hợp đồng")] public string Number { get; set; } = "";
    [Display(Name = "Tòa nhà")] public int? BuildingId { get; set; }
    public Building? Building { get; set; }
    [Display(Name = "Khách hàng")] public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    [Display(Name = "Từ ngày"), DataType(DataType.Date)] public DateTime StartDate { get; set; }
    [Display(Name = "Đến ngày"), DataType(DataType.Date)] public DateTime EndDate { get; set; }
    [Range(0, 1e12), Display(Name = "Tiền cọc")] public decimal Deposit { get; set; }
    [Display(Name = "Trạng thái")] public ContractStatus Status { get; set; }
    [StringLength(500), Display(Name = "Ghi chú")] public string? Note { get; set; }
    public List<ContractLine> Lines { get; set; } = [];
    public decimal MonthlyTotal => Lines.Sum(l => l.Quantity * l.MonthlyPrice);
}

public class ContractLine : Entity
{
    public int ContractId { get; set; }
    public Contract? Contract { get; set; }
    [Display(Name = "Không gian")] public int SpaceId { get; set; }
    public Space? Space { get; set; }
    [Range(1, 1000), Display(Name = "Số suất")] public int Quantity { get; set; } = 1;
    [Range(0, 1e12), Display(Name = "Đơn giá tháng")] public decimal MonthlyPrice { get; set; }
}

public class Booking : Entity
{
    [Display(Name = "Khách hàng")] public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    [Display(Name = "Không gian")] public int SpaceId { get; set; }
    public Space? Space { get; set; }
    [Display(Name = "Hình thức")] public BookingUnit Unit { get; set; }
    [Display(Name = "Bắt đầu")] public DateTime Start { get; set; }
    [Display(Name = "Kết thúc")] public DateTime End { get; set; }
    [Range(1, 1000), Display(Name = "Số suất")] public int Quantity { get; set; } = 1;
    [Display(Name = "Thành tiền")] public decimal Amount { get; set; }
    [Display(Name = "Trạng thái")] public BookingStatus Status { get; set; }
    public int? InvoiceId { get; set; }
}

public class ServiceItem : Entity
{
    [Required, StringLength(150), Display(Name = "Tên dịch vụ")] public string Name { get; set; } = "";
    [Required, StringLength(30), Display(Name = "Đơn vị tính")] public string UnitName { get; set; } = "lần";
    [Range(0, 1e12), Display(Name = "Đơn giá")] public decimal Price { get; set; }
    [Display(Name = "Đang cung cấp")] public bool IsActive { get; set; } = true;
}

public class ServiceUsage : Entity
{
    [Display(Name = "Tòa nhà")] public int? BuildingId { get; set; }
    public Building? Building { get; set; }
    [Display(Name = "Khách hàng")] public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    [Display(Name = "Dịch vụ")] public int ServiceItemId { get; set; }
    public ServiceItem? ServiceItem { get; set; }
    [Display(Name = "Ngày"), DataType(DataType.Date)] public DateTime Date { get; set; }
    [Range(0.01, 1e6), Display(Name = "Số lượng")] public decimal Quantity { get; set; } = 1;
    [Display(Name = "Đơn giá")] public decimal Price { get; set; }
    public int? InvoiceId { get; set; }
}

public class Invoice : Entity
{
    [StringLength(30), Display(Name = "Số hóa đơn")] public string Number { get; set; } = "";
    public int? BuildingId { get; set; }
    public Building? Building { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    /// <summary>Kỳ cước dạng yyyy-MM.</summary>
    [StringLength(7), Display(Name = "Kỳ")] public string Period { get; set; } = "";
    public DateTime IssueDate { get; set; }
    public DateTime DueDate { get; set; }
    public decimal SubTotal { get; set; }
    public decimal Vat { get; set; }
    public decimal Total { get; set; }
    public decimal PaidAmount { get; set; }
    public InvoiceStatus Status { get; set; }
    public List<InvoiceLine> Lines { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
    public decimal Outstanding => Status == InvoiceStatus.Void ? 0 : Total - PaidAmount;
}

public class InvoiceLine : Entity
{
    public int InvoiceId { get; set; }
    [StringLength(300)] public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Dòng tiền thuê của hợp đồng nào — dùng để không lập trùng kỳ.</summary>
    public int? ContractId { get; set; }
}

public class Payment : Entity
{
    public int InvoiceId { get; set; }
    public DateTime PaidAt { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    [StringLength(200)] public string? Note { get; set; }
    [StringLength(50)] public string? CreatedBy { get; set; }
}

public class Ticket : Entity
{
    [Display(Name = "Tòa nhà")] public int? BuildingId { get; set; }
    public Building? Building { get; set; }
    [Display(Name = "Khách hàng")] public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    [Required, StringLength(200), Display(Name = "Tiêu đề")] public string Title { get; set; } = "";
    [StringLength(2000), Display(Name = "Nội dung")] public string? Description { get; set; }
    [Display(Name = "Mức độ")] public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    [Display(Name = "Trạng thái")] public TicketStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}

// ───────────── Hệ thống: nhật ký, báo cáo động, dashboard, cài đặt ─────────────

public class AuditLog
{
    public long Id { get; set; }
    public DateTime At { get; set; }
    public int? UserId { get; set; }
    [StringLength(50)] public string? UserName { get; set; }
    /// <summary>Create, Update, Delete, Login, LoginFailed, Logout, Export, Run, Generate, ...</summary>
    [StringLength(30)] public string Action { get; set; } = "";
    [StringLength(60)] public string? Entity { get; set; }
    [StringLength(40)] public string? EntityId { get; set; }
    [StringLength(500)] public string? Summary { get; set; }
    /// <summary>JSON: [{"f":"Tên trường","o":"cũ","n":"mới"}].</summary>
    public string? Changes { get; set; }
    [StringLength(45)] public string? Ip { get; set; }
}

/// <summary>Tập dữ liệu viết bằng T-SQL (chỉ SELECT), chạy dưới tài khoản CSDL chỉ đọc.</summary>
public class ReportDataset : Entity
{
    [Required, StringLength(150), Display(Name = "Tên dataset")] public string Name { get; set; } = "";
    [StringLength(500), Display(Name = "Mô tả")] public string? Description { get; set; }
    [Required, Display(Name = "Câu lệnh T-SQL")] public string Sql { get; set; } = "";
    /// <summary>Mỗi dòng: Tên|Nhãn|Kiểu(text,int,decimal,date)|Mặc định.</summary>
    [Display(Name = "Tham số")] public string? Parameters { get; set; }
    public DateTime UpdatedAt { get; set; }
    [StringLength(50)] public string? UpdatedBy { get; set; }
}

public class DynamicReport : Entity
{
    [Required, StringLength(150), Display(Name = "Tên báo cáo")] public string Name { get; set; } = "";
    [StringLength(80), Display(Name = "Nhóm báo cáo")] public string? Category { get; set; }
    [StringLength(500), Display(Name = "Mô tả")] public string? Description { get; set; }
    [Display(Name = "Dataset")] public int DatasetId { get; set; }
    public ReportDataset? Dataset { get; set; }
    [Display(Name = "Biểu đồ")] public ChartType Chart { get; set; }
    [StringLength(100), Display(Name = "Cột nhãn (trục X)")] public string? LabelColumn { get; set; }
    [StringLength(300), Display(Name = "Cột giá trị (cách nhau dấu phẩy)")] public string? ValueColumns { get; set; }
    /// <summary>Id nhóm quyền được xem, cách nhau dấu phẩy; trống = ai có quyền xem báo cáo động.</summary>
    [StringLength(300)] public string? GroupIds { get; set; }
    [Display(Name = "Đang dùng")] public bool IsActive { get; set; } = true;
}

public class DashboardWidget : Entity
{
    /// <summary>null = bố cục mặc định của hệ thống.</summary>
    public int? UserId { get; set; }
    public int Order { get; set; }
    /// <summary>Độ rộng theo lưới 12 cột: 3, 4, 6, 8, 12.</summary>
    public int Width { get; set; } = 6;
    public WidgetKind Kind { get; set; }
    /// <summary>Mã nguồn dữ liệu dựng sẵn (vd: kpi.receivable) khi không dùng dataset.</summary>
    [StringLength(60)] public string? Source { get; set; }
    public int? DatasetId { get; set; }
    public ChartType Chart { get; set; }
    [StringLength(150)] public string? Title { get; set; }
    [StringLength(100)] public string? LabelColumn { get; set; }
    [StringLength(300)] public string? ValueColumns { get; set; }
}

public class SystemSetting
{
    [StringLength(60)] public string Key { get; set; } = "";
    public string? Value { get; set; }
}

/// <summary>Cấu hình cột của một bảng (ẩn/hiện, thứ tự, độ rộng) theo từng người dùng — JSON do grid phía trình duyệt tạo.</summary>
public class UserGridSetting
{
    public int UserId { get; set; }
    [StringLength(80)] public string GridKey { get; set; } = "";
    [StringLength(4000)] public string Json { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}
