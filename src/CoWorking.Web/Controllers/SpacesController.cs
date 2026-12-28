using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using static CoWorking.Web.Infrastructure.Lang;

namespace CoWorking.Web.Controllers;

[Perm(P.SpacesView)]
public class SpacesController(AppDbContext db, BookingService bookings) : AppController
{
    public async Task<IActionResult> Index(string? q, int? buildingId, SpaceType? type)
    {
        await LoadLookups();
        return View(await PageAsync(db.Spaces.AsNoTracking().InScope(Me).Include(x => x.Building)
            .Where(x => q == null || x.Name.Contains(q) || x.Code.Contains(q))
            .Where(x => buildingId == null || x.BuildingId == buildingId)
            .Where(x => type == null || x.Type == type)
            .OrderBy(x => x.Building!.Code).ThenBy(x => x.Code)));
    }

    [Perm(P.SpacesEdit)]
    public async Task<IActionResult> Edit(int? id)
    {
        var item = id is null ? new Space() : await db.Spaces.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        await LoadLookups();
        return View(item);
    }

    [HttpPost, ActionName("Edit"), Perm(P.SpacesEdit)]
    public async Task<IActionResult> Save(int? id)
    {
        var item = id is null ? new Space() : await db.Spaces.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        ApplyRowVersion(item);
        var oldUnits = item.Units;
        var wasActive = item.IsActive;
        if (await TryUpdateModelAsync(item, "", x => x.BuildingId, x => x.Code, x => x.Name, x => x.Type, x => x.Floor, x => x.Capacity, x => x.Units, x => x.HourlyRate, x => x.DailyRate, x => x.MonthlyRate, x => x.IsActive))
        {
            item.Code = item.Code.Trim().ToUpperInvariant();
            if (!Me.CanAccessBuilding(item.BuildingId) || !await db.Buildings.AnyAsync(b => b.Id == item.BuildingId))
                ModelState.AddModelError(nameof(item.BuildingId), T("Tòa nhà không hợp lệ."));
            else if (await db.Spaces.AnyAsync(s => s.BuildingId == item.BuildingId && s.Code == item.Code && s.Id != item.Id))
                ModelState.AddModelError(nameof(item.Code), T("Mã đã tồn tại trong tòa nhà này."));
            else if (id is not null && (item.Units < oldUnits || (wasActive && !item.IsActive)))
            {
                // Không để số suất nhỏ hơn số đang/ sẽ cho thuê (hợp đồng + đặt chỗ từ hôm nay).
                var used = await bookings.FutureUsedUnitsAsync(item.Id);
                if (item.Units < used)
                    ModelState.AddModelError(nameof(item.Units), T("Đang có {0} suất được thuê/đặt từ hôm nay; không thể giảm xuống {1}.", used, item.Units));
                else if (!item.IsActive && used > 0)
                    ModelState.AddModelError(nameof(item.IsActive), T("Còn {0} suất đang được thuê/đặt; hãy thanh lý hoặc hủy trước khi ngưng khai thác.", used));
            }
            if (ModelState.IsValid)
            {
                if (id is null) db.Spaces.Add(item);
                if (await TrySaveAsync(db)) return Done(null, "Đã lưu.");
            }
        }
        await LoadLookups();
        return View(item);
    }

    private async Task LoadLookups() =>
        ViewBag.Buildings = new SelectList(await db.Buildings.AsNoTracking().InScope(Me).OrderBy(x => x.Code).ToListAsync(), "Id", "Name");
}
