using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class UsersController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index() => View(await db.Users.OrderBy(u => u.UserName).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Create(string userName, string fullName, string role, string password)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(fullName) || !Roles.All.Contains(role) || (password?.Length ?? 0) < 8)
            return Done("Nhập đủ thông tin; mật khẩu ít nhất 8 ký tự.", "");
        if (await db.Users.AnyAsync(u => u.UserName == userName)) return Done("Tên đăng nhập đã tồn tại.", "");
        var user = new AppUser { UserName = userName.Trim(), FullName = fullName.Trim(), Role = role };
        user.PasswordHash = new PasswordHasher<AppUser>().HashPassword(user, password!);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return Done(null, "Đã tạo người dùng.");
    }

    [HttpPost]
    public async Task<IActionResult> Toggle(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.UserName == User.Identity!.Name) return Done("Không thể khóa chính mình.", "");
        user.IsActive = !user.IsActive;
        await db.SaveChangesAsync();
        return Done(null, "Đã cập nhật.");
    }
}
