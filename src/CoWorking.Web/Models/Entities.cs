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

public static class Roles
{
    public const string Admin = "Admin", Sales = "Sales", Reception = "Reception", Accountant = "Accountant";
    public static readonly string[] All = [Admin, Sales, Reception, Accountant];
}

public abstract class Entity { public int Id { get; set; } }

public class AppUser : Entity
{
    [Required, StringLength(50), Display(Name = "Tên đăng nhập")] public string UserName { get; set; } = "";
    [Required, StringLength(100), Display(Name = "Họ tên")] public string FullName { get; set; } = "";
    [Required, StringLength(20), Display(Name = "Vai trò")] public string Role { get; set; } = Roles.Reception;
    [Display(Name = "Đang hoạt động")] public bool IsActive { get; set; } = true;
    public string PasswordHash { get; set; } = "";
}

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
    [EmailAddress, StringLength(100)] public string? Email { get; set; }
    [StringLength(250), Display(Name = "Địa chỉ")] public string? Address { get; set; }
}

public class Contract : Entity
{
    [StringLength(30), Display(Name = "Số hợp đồng")] public string Number { get; set; } = "";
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
}

public class Ticket : Entity
{
    [Display(Name = "Khách hàng")] public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    [Required, StringLength(200), Display(Name = "Tiêu đề")] public string Title { get; set; } = "";
    [StringLength(2000), Display(Name = "Nội dung")] public string? Description { get; set; }
    [Display(Name = "Mức độ")] public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    [Display(Name = "Trạng thái")] public TicketStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}
