using System.Security.Claims;
using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class AccountController(AppDbContext db) : AppController
{
    [AllowAnonymous]
    public IActionResult Login() => View();

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(string userName, string password, string? returnUrl)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserName == userName && u.IsActive);
        if (user is null || string.IsNullOrEmpty(password) ||
            new PasswordHasher<AppUser>().VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            ViewBag.Error = "Sai tên đăng nhập hoặc mật khẩu.";
            return View();
        }
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName),
            new Claim(ClaimTypes.Role, user.Role)], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    public IActionResult Denied() => View();

    public IActionResult ChangePassword() => View();

    [HttpPost]
    public async Task<IActionResult> ChangePassword(string current, string newPassword)
    {
        var user = await db.Users.FirstAsync(u => u.UserName == User.Identity!.Name);
        var hasher = new PasswordHasher<AppUser>();
        if (string.IsNullOrEmpty(current) || hasher.VerifyHashedPassword(user, user.PasswordHash, current) == PasswordVerificationResult.Failed)
            return Done("Mật khẩu hiện tại không đúng.", "", nameof(ChangePassword));
        if ((newPassword?.Length ?? 0) < 8) return Done("Mật khẩu mới cần ít nhất 8 ký tự.", "", nameof(ChangePassword));
        user.PasswordHash = hasher.HashPassword(user, newPassword!);
        await db.SaveChangesAsync();
        return Done(null, "Đã đổi mật khẩu.", nameof(ChangePassword));
    }
}
