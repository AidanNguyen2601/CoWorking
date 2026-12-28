using System.Security.Claims;
using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using static CoWorking.Web.Infrastructure.Lang;

namespace CoWorking.Web.Controllers;

public class AccountController(AppDbContext db, AuditService audit, UserContextCache cache) : AppController
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);
    private static readonly PasswordHasher<AppUser> Hasher = new();
    /// <summary>Băm giả khi không có người dùng, để thời gian phản hồi không lộ tên đăng nhập có tồn tại.</summary>
    private static readonly string DummyHash = Hasher.HashPassword(new AppUser(), Guid.NewGuid().ToString());

    [AllowAnonymous]
    public IActionResult Login() => User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View();

    [AllowAnonymous, HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string userName, string password, string? returnUrl)
    {
        userName = (userName ?? "").Trim();
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserName == userName);
        if (user is { LockoutEnd: { } until } && until > DateTime.Now)
        {
            ViewBag.Error = T("Tài khoản tạm khóa do nhập sai nhiều lần. Thử lại sau {0} phút.", Math.Ceiling((until - DateTime.Now).TotalMinutes));
            await audit.LogAsync("LoginBlocked", "AppUser", user.Id.ToString(), "Đăng nhập khi đang bị khóa tạm", userName);
            return View();
        }
        var ok = Hasher.VerifyHashedPassword(user ?? new AppUser(), user?.PasswordHash ?? DummyHash, password ?? "") != PasswordVerificationResult.Failed;
        if (user is null || !ok || !user.IsActive || string.IsNullOrEmpty(password))
        {
            if (user is not null && !ok)
            {
                user.FailedLogins++;
                if (user.FailedLogins >= MaxFailures) { user.LockoutEnd = DateTime.Now.Add(LockoutTime); user.FailedLogins = 0; }
                await db.SaveChangesAsync();
            }
            await audit.LogAsync("LoginFailed", "AppUser", user?.Id.ToString(), user is { IsActive: false } ? "Tài khoản đã khóa" : "Sai tên đăng nhập hoặc mật khẩu", userName.Length > 50 ? userName[..50] : userName);
            ViewBag.Error = T("Sai tên đăng nhập hoặc mật khẩu.");
            return View();
        }
        user.FailedLogins = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = DateTime.Now;
        await db.SaveChangesAsync();
        await SignInAsync(user);
        await audit.LogAsync("Login", "AppUser", user.Id.ToString(), "Đăng nhập", user.UserName);
        Response.Cookies.Append(Lang.Cookie, user.Language, new CookieOptions { MaxAge = TimeSpan.FromDays(365), HttpOnly = true, SameSite = SameSiteMode.Lax });
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
    }

    private async Task SignInAsync(AppUser user)
    {
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName),
            new Claim(CurrentUser.StampClaim, user.SecurityStamp)], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await audit.LogAsync("Logout", "AppUser", Me.Id?.ToString(), "Đăng xuất");
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult Denied() => View();

    public IActionResult ChangePassword() => View();

    [HttpPost]
    public async Task<IActionResult> ChangePassword(string current, string newPassword, string confirm)
    {
        var user = await db.Users.FirstAsync(u => u.Id == Me.Id);
        if (string.IsNullOrEmpty(current) || Hasher.VerifyHashedPassword(user, user.PasswordHash, current) == PasswordVerificationResult.Failed)
            return Done("Mật khẩu hiện tại không đúng.", "", nameof(ChangePassword));
        if ((newPassword?.Length ?? 0) < 8) return Done("Mật khẩu mới cần ít nhất 8 ký tự.", "", nameof(ChangePassword));
        if (newPassword != confirm) return Done("Xác nhận mật khẩu không khớp.", "", nameof(ChangePassword));
        user.PasswordHash = Hasher.HashPassword(user, newPassword!);
        user.SecurityStamp = Guid.NewGuid().ToString("N"); // các phiên khác bị đăng xuất
        await db.SaveChangesAsync();
        cache.Remove(user.Id);
        await SignInAsync(user);
        return Done(null, "Đã đổi mật khẩu. Các phiên đăng nhập khác đã bị đăng xuất.", nameof(ChangePassword));
    }

    /// <summary>Đổi ngôn ngữ: lưu vào hồ sơ người dùng (nếu đã đăng nhập) và cookie.</summary>
    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Language(string lang, string? returnUrl)
    {
        if (!Lang.Supported.Contains(lang)) lang = "vi";
        Response.Cookies.Append(Lang.Cookie, lang, new CookieOptions { MaxAge = TimeSpan.FromDays(365), HttpOnly = true, SameSite = SameSiteMode.Lax });
        if (Me.Id is int id && await db.Users.FindAsync(id) is { } user)
        {
            user.Language = lang;
            await db.SaveChangesAsync();
            cache.Remove(id);
        }
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
    }
}
