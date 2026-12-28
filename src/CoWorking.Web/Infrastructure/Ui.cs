using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CoWorking.Web.Infrastructure;

public static class Ui
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static CultureInfo NumberCulture => Lang.IsEnglish ? En : Vi;

    public static string Money(this decimal v) => v.ToString("N0", NumberCulture) + " ₫";
    public static string Num(this decimal v) => v.ToString(v == Math.Round(v) ? "N0" : "N2", NumberCulture);
    public static string Num(this int v) => v.ToString("N0", NumberCulture);
    public static string D(this DateTime v) => v.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    public static string Dt(this DateTime v) => v.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    public static string Iso(this DateTime v) => v.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string Label(this Enum v) =>
        Lang.T(v.GetType().GetField(v.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name ?? v.ToString());
    public static List<SelectListItem> Options<T>() where T : struct, Enum =>
        Enum.GetValues<T>().Select(e => new SelectListItem(e.Label(), e.ToString())).ToList();

    private static readonly Dictionary<string, string> AuditActions = new()
    {
        ["Create"] = "Thêm", ["Update"] = "Sửa", ["Delete"] = "Xóa", ["Login"] = "Đăng nhập", ["LoginFailed"] = "Đăng nhập sai",
        ["LoginBlocked"] = "Đăng nhập khi bị khóa", ["Logout"] = "Đăng xuất", ["Export"] = "Xuất file", ["Run"] = "Chạy báo cáo",
        ["Generate"] = "Lập hóa đơn", ["Seed"] = "Nạp dữ liệu mẫu",
    };
    private static readonly Dictionary<string, string> AuditEntities = new()
    {
        ["AppUser"] = "Người dùng", ["Building"] = "Tòa nhà", ["Space"] = "Không gian", ["Customer"] = "Khách hàng",
        ["Contract"] = "Hợp đồng", ["ContractLine"] = "Dòng hợp đồng", ["Booking"] = "Đặt chỗ", ["ServiceItem"] = "Dịch vụ",
        ["ServiceUsage"] = "Ghi nhận dịch vụ", ["Invoice"] = "Hóa đơn", ["Payment"] = "Thu tiền", ["Ticket"] = "Yêu cầu hỗ trợ",
        ["PermissionGroup"] = "Nhóm quyền", ["GroupPermission"] = "Quyền của nhóm", ["UserGroupMember"] = "Thành viên nhóm",
        ["UserPermission"] = "Quyền riêng", ["UserBuilding"] = "Vùng dữ liệu", ["ReportDataset"] = "Dataset",
        ["DynamicReport"] = "Báo cáo động", ["DashboardWidget"] = "Widget", ["SystemSetting"] = "Cài đặt", ["Report"] = "Báo cáo chuẩn",
        ["Demo"] = "Dữ liệu mẫu",
    };
    /// <summary>Nhãn hiển thị cho mã thao tác / đối tượng trong nhật ký.</summary>
    public static string AuditAction(string? code) => code is null ? "" : Lang.T(AuditActions.GetValueOrDefault(code, code));
    public static string AuditEntity(string? code) => code is null ? "" : Lang.T(AuditEntities.GetValueOrDefault(code, code));

    /// <summary>Định dạng một ô bảng báo cáo theo kiểu dữ liệu.</summary>
    public static string Cell(object? v, string? format = null) => v switch
    {
        null or DBNull => "",
        decimal m when format == "money" => m.Money(),
        decimal m => m.Num(),
        double d => ((decimal)d).Num(),
        float f => ((decimal)f).Num(),
        int i when format == "money" => ((decimal)i).Money(),
        int i => i.Num(),
        long l => l.ToString("N0", NumberCulture),
        DateTime dt => dt.TimeOfDay == TimeSpan.Zero ? dt.D() : dt.Dt(),
        bool b => b ? Lang.T("Có") : Lang.T("Không"),
        Enum e => e.Label(),
        _ => v.ToString() ?? ""
    };
}

public abstract class AppController : Controller
{
    protected CurrentUser Me => HttpContext.RequestServices.GetRequiredService<CurrentUser>();

    protected IActionResult Done(string? error, string success, string action = "Index", object? route = null)
    {
        if (error is null) TempData["Ok"] = Lang.T(success); else TempData["Error"] = Lang.T(error);
        return RedirectToAction(action, route);
    }

    protected int PageNo => int.TryParse(Request.Query["page"], out var p) ? p : 1;
    protected int PageSize => int.TryParse(Request.Query["size"], out var s) && Paged<object>.Sizes.Contains(s) ? s : Me.Ui.PageSize;

    protected Task<Paged<T>> PageAsync<T>(IQueryable<T> query) => query.ToPagedAsync(PageNo, PageSize);

    protected IActionResult Forbidden() => RedirectToAction("Denied", "Account");

    /// <summary>
    /// Đặt RowVersion gửi từ form (lúc người dùng mở trang) làm giá trị gốc: nếu ai đó đã lưu bản ghi sau thời điểm này,
    /// SaveChanges ném DbUpdateConcurrencyException thay vì ghi đè lặng lẽ.
    /// </summary>
    protected void ApplyRowVersion<T>(T entity) where T : Models.Entity
    {
        if (entity.Id == 0) return;
        var raw = Request.HasFormContentType ? Request.Form["RowVersion"].ToString() : "";
        if (string.IsNullOrEmpty(raw)) return;
        try
        {
            var db = HttpContext.RequestServices.GetRequiredService<Data.AppDbContext>();
            db.Entry(entity).Property(e => e.RowVersion).OriginalValue = Convert.FromBase64String(raw);
        }
        catch (FormatException) { /* giá trị hỏng: bỏ qua, vẫn được bảo vệ bởi RowVersion lúc tải */ }
    }

    /// <summary>Lưu với kiểm tra xung đột: trả về false (kèm lỗi trên ModelState) nếu người khác vừa sửa.</summary>
    protected async Task<bool> TrySaveAsync(Microsoft.EntityFrameworkCore.DbContext db)
    {
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", Lang.T("Bản ghi vừa được người khác thay đổi sau khi bạn mở trang. Hãy tải lại trang để xem dữ liệu mới nhất rồi sửa lại."));
            return false;
        }
    }
}
