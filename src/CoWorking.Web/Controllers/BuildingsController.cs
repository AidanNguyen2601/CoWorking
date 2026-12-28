using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class BuildingsController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index(string? q) =>
        View(await db.Buildings.Include(x => x.Spaces).Where(x => q == null || x.Name.Contains(q) || x.Code.Contains(q)).OrderBy(x => x.Code).ToListAsync());

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int? id)
    {
        var item = id is null ? new Building() : await db.Buildings.FindAsync(id);
        if (item is null) return NotFound();
        await LoadLookups();
        return View(item);
    }

    [HttpPost, ActionName("Edit"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Save(int? id)
    {
        var item = id is null ? new Building() : await db.Buildings.FindAsync(id);
        if (item is null) return NotFound();
        // Chỉ cập nhật các trường cho phép (chống over-posting).
        if (await TryUpdateModelAsync(item, "", x => x.Code, x => x.Name, x => x.Address, x => x.Floors))
        {
            if (id is null) {  db.Buildings.Add(item); }
            try
            {
                await db.SaveChangesAsync();
                return Done(null, "Đã lưu.");
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError("", "Không lưu được: mã bị trùng hoặc dữ liệu liên quan không hợp lệ.");
            }
        }
        await LoadLookups();
        return View(item);
    }

    private async Task LoadLookups()
    {
        await Task.CompletedTask;
    }
}
