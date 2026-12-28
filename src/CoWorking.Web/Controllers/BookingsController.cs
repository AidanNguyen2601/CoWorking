using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

[Perm(P.BookingsView)]
public class BookingsController(AppDbContext db, BookingService service) : AppController
{
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, int? buildingId, BookingStatus? status, string? q)
    {
        var start = (from ?? DateTime.Today).Date;
        var end = (to ?? start).Date;
        if (end < start) end = start;
        ViewBag.From = start;
        ViewBag.To = end;
        ViewBag.Buildings = new SelectList(await db.Buildings.AsNoTracking().InScope(Me).OrderBy(x => x.Code).ToListAsync(), "Id", "Name");
        var next = end.AddDays(1);
        return View(await PageAsync(db.Bookings.AsNoTracking().InScope(Me).Include(x => x.Customer).Include(x => x.Space).ThenInclude(s => s!.Building)
            .Where(x => x.Start < next && x.End > start)
            .Where(x => buildingId == null || x.Space!.BuildingId == buildingId)
            .Where(x => status == null || x.Status == status)
            .Where(x => q == null || x.Customer!.Name.Contains(q) || x.Space!.Code.Contains(q))
            .OrderBy(x => x.Start).ThenBy(x => x.Space!.Code)));
    }

    [Perm(P.BookingsEdit)]
    public async Task<IActionResult> Create(int? spaceId)
    {
        await LoadLookups();
        var start = DateTime.Today.AddHours(DateTime.Now.Hour + 1);
        return View(new Booking { Start = start, End = start.AddHours(1), SpaceId = spaceId ?? 0 });
    }

    [HttpPost, Perm(P.BookingsEdit)]
    public async Task<IActionResult> Create([Bind("CustomerId,SpaceId,Unit,Start,End,Quantity")] Booking booking)
    {
        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == booking.SpaceId);
        if (space is null || !Me.CanAccessBuilding(space.BuildingId)) ModelState.AddModelError(nameof(booking.SpaceId), Lang.T("Không gian không khả dụng."));
        if (ModelState.IsValid)
        {
            var error = await service.CreateAsync(booking);
            if (error is null)
            {
                TempData["Ok"] = Lang.T("Đã đặt chỗ, thành tiền {0}.", booking.Amount.Money());
                return RedirectToAction(nameof(Index), new { from = booking.Start.Iso() });
            }
            ModelState.AddModelError("", Lang.T(error));
        }
        await LoadLookups();
        return View(booking);
    }

    [HttpPost, Perm(P.BookingsEdit)]
    public async Task<IActionResult> SetStatus(int id, BookingStatus status, string? returnUrl)
    {
        var b = await db.Bookings.AsNoTracking().Include(x => x.Space).FirstOrDefaultAsync(x => x.Id == id);
        if (b is null || !Me.CanAccessBuilding(b.Space!.BuildingId)) return NotFound();
        var (error, _) = await service.SetStatusAsync(id, status);
        if (error is null) TempData["Ok"] = Lang.T("Đã cập nhật."); else TempData["Error"] = Lang.T(error);
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction(nameof(Index), new { from = b.Start.Iso() });
    }

    private async Task LoadLookups()
    {
        ViewBag.Customers = new SelectList(await db.Customers.AsNoTracking().OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
        ViewBag.Spaces = (await db.Spaces.AsNoTracking().InScope(Me).Include(x => x.Building).Where(x => x.IsActive && (x.HourlyRate > 0 || x.DailyRate > 0))
                .OrderBy(x => x.Building!.Code).ThenBy(x => x.Code).ToListAsync())
            .Select(x => new SelectListItem($"{x.Building!.Code} · {x.Code} · {x.Name} ({Lang.T("giờ")} {x.HourlyRate.Money()}, {Lang.T("ngày")} {x.DailyRate.Money()})", x.Id.ToString())).ToList();
    }
}
