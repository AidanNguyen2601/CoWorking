using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

[Perm(P.BuildingsView)]
public class BuildingsController(AppDbContext db, UserContextCache cache) : AppController
{
    public async Task<IActionResult> Index(string? q) =>
        View(await PageAsync(db.Buildings.AsNoTracking().InScope(Me).Include(x => x.Spaces)
            .Where(x => q == null || x.Name.Contains(q) || x.Code.Contains(q) || x.Address.Contains(q)).OrderBy(x => x.Code)));

    [Perm(P.BuildingsEdit)]
    public async Task<IActionResult> Edit(int? id)
    {
        var item = id is null ? new Building() : await db.Buildings.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost, ActionName("Edit"), Perm(P.BuildingsEdit)]
    public async Task<IActionResult> Save(int? id)
    {
        // Tạo tòa mới chỉ khi được xem mọi tòa nhà, nếu không sẽ tạo ra dữ liệu mình không thấy.
        if (id is null && !Me.AllBuildings) return Forbidden();
        var item = id is null ? new Building() : await db.Buildings.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        ApplyRowVersion(item);
        if (await TryUpdateModelAsync(item, "", x => x.Code, x => x.Name, x => x.Address, x => x.Floors))
        {
            item.Code = item.Code.Trim().ToUpperInvariant();
            if (await db.Buildings.AnyAsync(b => b.Code == item.Code && b.Id != item.Id))
                ModelState.AddModelError(nameof(item.Code), Lang.T("Mã đã tồn tại."));
            else
            {
                if (id is null) db.Buildings.Add(item);
                if (await TrySaveAsync(db))
                {
                    cache.Clear();
                    return Done(null, "Đã lưu.");
                }
            }
        }
        return View(item);
    }
}
