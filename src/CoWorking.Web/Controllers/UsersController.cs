using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using static CoWorking.Web.Infrastructure.Lang;

namespace CoWorking.Web.Controllers;

[Perm(P.AdminUsers)]
public class UsersController(AppDbContext db, UserContextCache cache) : AppController
{
    public async Task<IActionResult> Index(string? q, int? groupId, bool? active)
    {
        ViewBag.Groups = new SelectList(await db.Groups.AsNoTracking().OrderBy(g => g.Name).ToListAsync(), "Id", "Name");
        return View(await PageAsync(db.Users.AsNoTracking().Include(u => u.Groups).ThenInclude(g => g.Group).Include(u => u.Buildings).ThenInclude(b => b.Building)
            .Where(u => q == null || u.UserName.Contains(q) || u.FullName.Contains(q))
            .Where(u => groupId == null || u.Groups.Any(g => g.GroupId == groupId))
            .Where(u => active == null || u.IsActive == active)
            .OrderBy(u => u.UserName)));
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var user = id is null ? new AppUser() : await db.Users.AsNoTracking().Include(u => u.Groups).Include(u => u.Permissions).Include(u => u.Buildings).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();
        await LoadLookups();
        return View(user);
    }

    [HttpPost, ActionName("Edit")]
    public async Task<IActionResult> Save(int? id, string? userName, string fullName, string? email, bool isActive, bool allBuildings,
        int[]? groupIds, int[]? buildingIds, string? newPassword)
    {
        var user = id is null ? new AppUser() : await db.Users.Include(u => u.Groups).Include(u => u.Permissions).Include(u => u.Buildings).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();
        ApplyRowVersion(user);
        var isSelf = user.Id == Me.Id;
        groupIds ??= [];
        buildingIds ??= [];

        if (id is null)
        {
            userName = (userName ?? "").Trim();
            if (userName.Length is < 3 or > 50 || userName.Any(char.IsWhiteSpace))
                ModelState.AddModelError("UserName", T("Tên đăng nhập 3–50 ký tự, không có khoảng trắng."));
            else if (await db.Users.AnyAsync(u => u.UserName == userName))
                ModelState.AddModelError("UserName", T("Tên đăng nhập đã tồn tại."));
            user.UserName = userName;
            if ((newPassword?.Length ?? 0) < 8) ModelState.AddModelError("NewPassword", T("Mật khẩu ít nhất 8 ký tự."));
        }
        else if (!string.IsNullOrEmpty(newPassword) && newPassword.Length < 8)
            ModelState.AddModelError("NewPassword", T("Mật khẩu ít nhất 8 ký tự."));
        fullName = (fullName ?? "").Trim();
        if (fullName.Length is 0 or > 100) ModelState.AddModelError("FullName", T("Nhập họ tên (tối đa 100 ký tự)."));
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        if (email is { Length: > 100 }) ModelState.AddModelError("Email", T("Email tối đa 100 ký tự."));
        if (!allBuildings && buildingIds.Length == 0) ModelState.AddModelError("Buildings", T("Chọn ít nhất một tòa nhà hoặc \"Mọi tòa nhà\"."));
        if (isSelf && !isActive) ModelState.AddModelError("IsActive", T("Không thể khóa chính mình."));

        // Quyền riêng: perm[Mã] = "" (theo nhóm) | "1" (cấp thêm) | "0" (tước).
        var overrides = P.All.Select(p => (p, v: Request.Form[$"perm[{p}]"].ToString())).Where(x => x.v is "0" or "1")
            .Select(x => new UserPermission { Permission = x.p, IsGranted = x.v == "1" }).ToList();
        var validGroups = await db.Groups.Where(g => groupIds.Contains(g.Id)).Select(g => g.Id).ToListAsync();
        var validBuildings = await db.Buildings.Where(b => buildingIds.Contains(b.Id)).Select(b => b.Id).ToListAsync();

        if (isSelf && ModelState.IsValid)
        {
            // Không tự tước quyền quản trị người dùng của chính mình.
            var perms = await db.GroupPermissions.Where(g => validGroups.Contains(g.GroupId)).Select(g => g.Permission).ToListAsync();
            var effective = perms.ToHashSet();
            foreach (var o in overrides) if (o.IsGranted) effective.Add(o.Permission); else effective.Remove(o.Permission);
            if (!effective.Contains(P.AdminUsers)) ModelState.AddModelError("", T("Không thể tự bỏ quyền quản trị người dùng của chính mình."));
        }

        if (!ModelState.IsValid)
        {
            user.FullName = fullName; user.Email = email; user.IsActive = isActive; user.AllBuildings = allBuildings;
            await LoadLookups();
            ViewBag.PostedGroups = validGroups;
            ViewBag.PostedBuildings = validBuildings;
            ViewBag.PostedPerms = overrides;
            return View(user);
        }

        var securityChanged = user.IsActive != isActive || !string.IsNullOrEmpty(newPassword);
        user.FullName = fullName;
        user.Email = email;
        user.IsActive = isActive;
        user.AllBuildings = allBuildings;
        if (!string.IsNullOrEmpty(newPassword))
        {
            user.PasswordHash = new PasswordHasher<AppUser>().HashPassword(user, newPassword);
            user.FailedLogins = 0;
            user.LockoutEnd = null;
        }
        if (securityChanged) user.SecurityStamp = Guid.NewGuid().ToString("N");

        Sync(user.Groups, validGroups, g => g.GroupId, gid => new UserGroupMember { GroupId = gid });
        Sync(user.Buildings, allBuildings ? [] : validBuildings, b => b.BuildingId, bid => new UserBuilding { BuildingId = bid });
        foreach (var p in user.Permissions.Where(p => overrides.All(o => o.Permission != p.Permission)).ToList()) user.Permissions.Remove(p);
        foreach (var o in overrides)
        {
            if (user.Permissions.FirstOrDefault(p => p.Permission == o.Permission) is { } existing) existing.IsGranted = o.IsGranted;
            else user.Permissions.Add(o);
        }
        if (id is null) db.Users.Add(user);
        await db.SaveChangesAsync();
        cache.Remove(user.Id);
        return Done(null, id is null ? "Đã tạo người dùng." : "Đã lưu người dùng.", nameof(Edit), new { id = user.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Toggle(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.Id == Me.Id) return Done("Không thể khóa chính mình.", "");
        user.IsActive = !user.IsActive;
        user.SecurityStamp = Guid.NewGuid().ToString("N"); // đăng xuất ngay mọi phiên của người bị khóa
        await db.SaveChangesAsync();
        cache.Remove(id);
        return Done(null, user.IsActive ? "Đã mở khóa." : "Đã khóa và đăng xuất người dùng.");
    }

    [HttpPost]
    public async Task<IActionResult> Unlock(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        user.FailedLogins = 0;
        user.LockoutEnd = null;
        await db.SaveChangesAsync();
        return Done(null, "Đã gỡ khóa tạm do nhập sai mật khẩu.", nameof(Edit), new { id });
    }

    private static void Sync<T>(List<T> current, List<int> wanted, Func<T, int> key, Func<int, T> create)
    {
        current.RemoveAll(x => !wanted.Contains(key(x)));
        foreach (var w in wanted.Where(w => current.All(x => key(x) != w))) current.Add(create(w));
    }

    private async Task LoadLookups()
    {
        ViewBag.AllGroups = await db.Groups.AsNoTracking().Include(g => g.Permissions).OrderBy(g => g.Name).ToListAsync();
        ViewBag.AllBuildings = await db.Buildings.AsNoTracking().OrderBy(b => b.Code).ToListAsync();
    }
}
