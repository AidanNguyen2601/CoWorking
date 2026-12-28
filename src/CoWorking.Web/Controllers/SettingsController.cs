using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class SettingsController(AppDbContext db, UserContextCache cache, DemoData demo, AuditService audit) : AppController
{
    /// <summary>Cấu hình giao diện cá nhân.</summary>
    public async Task<IActionResult> Ui()
    {
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == Me.Id);
        ViewBag.IsCustom = user.UiSettings is not null;
        return View(Me.Ui);
    }

    [HttpPost]
    public async Task<IActionResult> Ui(UiSettings s)
    {
        var user = await db.Users.FirstAsync(u => u.Id == Me.Id);
        user.UiSettings = s.Normalize().ToJson();
        await db.SaveChangesAsync();
        cache.Remove(user.Id);
        return Done(null, "Đã lưu cấu hình giao diện.", nameof(Ui));
    }

    [HttpPost]
    public async Task<IActionResult> ResetUi()
    {
        var user = await db.Users.FirstAsync(u => u.Id == Me.Id);
        user.UiSettings = null;
        await db.SaveChangesAsync();
        cache.Remove(user.Id);
        return Done(null, "Đã dùng lại giao diện mặc định của hệ thống.", nameof(Ui));
    }

    public record GridDto(string Key, string? Json);

    /// <summary>Lưu cấu hình cột (ẩn/hiện, thứ tự, độ rộng) của một bảng cho người dùng hiện tại. Json null = khôi phục mặc định.</summary>
    [HttpPost]
    public async Task<IActionResult> Grid([FromBody] GridDto dto)
    {
        if (dto is null || !global::System.Text.RegularExpressions.Regex.IsMatch(dto.Key ?? "", "^[a-z0-9-]{1,80}$")) return BadRequest();
        var uid = Me.Id!.Value;
        var row = await db.GridSettings.FindAsync(uid, dto.Key);
        if (dto.Json is null)
        {
            if (row is not null) { db.GridSettings.Remove(row); await db.SaveChangesAsync(); }
            return Ok();
        }
        if (dto.Json.Length > 4000 || !IsGridJson(dto.Json)) return BadRequest();
        if (row is null) db.GridSettings.Add(row = new UserGridSetting { UserId = uid, GridKey = dto.Key! });
        row.Json = dto.Json;
        row.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok();
    }

    /// <summary>Chỉ chấp nhận đúng dạng {order:[...], hidden:[...], widths:{...}} để không lưu nội dung tùy ý.</summary>
    private static bool IsGridJson(string json)
    {
        try
        {
            using var doc = global::System.Text.Json.JsonDocument.Parse(json);
            var r = doc.RootElement;
            return r.ValueKind == global::System.Text.Json.JsonValueKind.Object
                && r.TryGetProperty("order", out var o) && o.ValueKind == global::System.Text.Json.JsonValueKind.Array
                && r.TryGetProperty("hidden", out var h) && h.ValueKind == global::System.Text.Json.JsonValueKind.Array
                && r.TryGetProperty("widths", out var w) && w.ValueKind == global::System.Text.Json.JsonValueKind.Object
                && o.EnumerateArray().All(x => x.ValueKind == global::System.Text.Json.JsonValueKind.String)
                && h.EnumerateArray().All(x => x.ValueKind == global::System.Text.Json.JsonValueKind.String)
                && w.EnumerateObject().All(x => x.Value.ValueKind == global::System.Text.Json.JsonValueKind.Number);
        }
        catch (global::System.Text.Json.JsonException) { return false; }
    }

    [Perm(P.AdminSettings)]
    public async Task<IActionResult> System()
    {
        ViewBag.DemoLoaded = await demo.IsLoadedAsync();
        ViewBag.Stats = new (string, int)[]
        {
            ("Tòa nhà", await db.Buildings.CountAsync()), ("Không gian", await db.Spaces.CountAsync()), ("Khách hàng", await db.Customers.CountAsync()),
            ("Hợp đồng", await db.Contracts.CountAsync()), ("Đặt chỗ", await db.Bookings.CountAsync()), ("Hóa đơn", await db.Invoices.CountAsync()),
            ("Người dùng", await db.Users.CountAsync()), ("Nhật ký thao tác", await db.AuditLogs.CountAsync()),
        };
        return View(await Me.DefaultUiAsync());
    }

    /// <summary>Giao diện mặc định cho mọi người chưa tự cấu hình.</summary>
    [HttpPost, Perm(P.AdminSettings)]
    public async Task<IActionResult> SaveDefaultUi(UiSettings s)
    {
        var json = s.Normalize().ToJson();
        var row = await db.Settings.FindAsync(SettingKeys.DefaultUi);
        if (row is null) db.Settings.Add(new SystemSetting { Key = SettingKeys.DefaultUi, Value = json });
        else row.Value = json;
        await db.SaveChangesAsync();
        cache.Clear();
        return Done(null, "Đã lưu giao diện mặc định của hệ thống.", nameof(System));
    }

    [HttpPost, Perm(P.AdminSettings)]
    public async Task<IActionResult> LoadDemo()
    {
        var message = await demo.LoadAsync();
        await audit.LogAsync("Seed", "Demo", null, message);
        cache.Clear();
        return Done(null, message, nameof(System));
    }
}
