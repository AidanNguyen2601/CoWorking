using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static CoWorking.Web.Infrastructure.Lang;

namespace CoWorking.Web.Controllers;

/// <summary>Nhóm quyền: tập quyền theo tính năng × thao tác.</summary>
[Perm(P.AdminGroups)]
public class GroupsController(AppDbContext db, UserContextCache cache) : AppController
{
    public async Task<IActionResult> Index() =>
        View(await db.Groups.AsNoTracking().Include(g => g.Permissions).Include(g => g.Members).OrderBy(g => g.Name).ToListAsync());

    public async Task<IActionResult> Edit(int? id)
    {
        var g = id is null ? new PermissionGroup() : await db.Groups.AsNoTracking().Include(x => x.Permissions).Include(x => x.Members).FirstOrDefaultAsync(x => x.Id == id);
        if (g is null) return NotFound();
        ViewBag.Members = id is null ? [] : await db.Users.AsNoTracking().Where(u => u.Groups.Any(m => m.GroupId == id)).OrderBy(u => u.UserName).ToListAsync();
        return View(g);
    }

    [HttpPost, ActionName("Edit")]
    public async Task<IActionResult> Save(int? id, string name, string? description, string[]? permissions)
    {
        var g = id is null ? new PermissionGroup() : await db.Groups.Include(x => x.Permissions).FirstOrDefaultAsync(x => x.Id == id);
        if (g is null) return NotFound();
        ApplyRowVersion(g);
        name = (name ?? "").Trim();
        var wanted = (permissions ?? []).Where(P.All.Contains).Distinct().ToList();
        string? error = null;
        if (name.Length is 0 or > 100) error = "Nhập tên nhóm (tối đa 100 ký tự).";
        else if (await db.Groups.AnyAsync(x => x.Name == name && x.Id != g.Id)) error = "Tên nhóm đã tồn tại.";
        else if (id is not null && !wanted.Contains(P.AdminGroups) && await LosesLastAdminAsync(g.Id))
            error = "Không thể bỏ quyền quản trị nhóm khỏi nhóm duy nhất đang giữ quyền này.";
        if (error is not null)
        {
            g.Name = name;
            g.Description = description;
            g.Permissions = wanted.Select(p => new GroupPermission { Permission = p }).ToList();
            ViewBag.Error = T(error);
            ViewBag.Members = new List<AppUser>();
            return View(g);
        }
        g.Name = name;
        g.Description = description?.Trim() is { Length: > 300 } d ? d[..300] : description?.Trim();
        g.Permissions.RemoveAll(p => !wanted.Contains(p.Permission));
        foreach (var p in wanted.Where(p => g.Permissions.All(x => x.Permission != p))) g.Permissions.Add(new GroupPermission { Permission = p });
        if (id is null) db.Groups.Add(g);
        await db.SaveChangesAsync();
        cache.Clear();
        return Done(null, "Đã lưu nhóm quyền.", nameof(Edit), new { id = g.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var g = await db.Groups.Include(x => x.Members).FirstOrDefaultAsync(x => x.Id == id);
        if (g is null) return NotFound();
        if (g.Members.Count > 0) return Done("Nhóm đang có thành viên, hãy chuyển họ sang nhóm khác trước.", "");
        if (await LosesLastAdminAsync(id)) return Done("Không thể xóa nhóm duy nhất có quyền quản trị nhóm.", "");
        db.Groups.Remove(g);
        await db.SaveChangesAsync();
        cache.Clear();
        return Done(null, "Đã xóa nhóm quyền.");
    }

    /// <summary>Nhóm này có phải nhóm duy nhất cấp quyền quản trị nhóm cho một người đang hoạt động không.</summary>
    private async Task<bool> LosesLastAdminAsync(int groupId) =>
        !await db.Groups.AnyAsync(x => x.Id != groupId && x.Permissions.Any(p => p.Permission == P.AdminGroups) && x.Members.Any())
        && !await db.UserPermissions.AnyAsync(p => p.Permission == P.AdminGroups && p.IsGranted);
}
