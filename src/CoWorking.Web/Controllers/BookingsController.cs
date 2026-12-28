using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class BookingsController(AppDbContext db, BookingService service) : AppController
{
    private const string Writers = "Admin,Sales,Reception";

    public async Task<IActionResult> Index(DateTime? date)
    {
        var day = (date ?? DateTime.Today).Date;
        var next = day.AddDays(1);
        ViewBag.Date = day;
        return View(await db.Bookings.Include(x => x.Customer).Include(x => x.Space)
            .Where(x => x.Start < next && x.End > day).OrderBy(x => x.Start).ToListAsync());
    }

    [Authorize(Roles = Writers)]
    public async Task<IActionResult> Create()
    {
        await LoadLookups();
        var start = DateTime.Today.AddHours(DateTime.Now.Hour + 1);
        return View(new Booking { Start = start, End = start.AddHours(1) });
    }

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> Create([Bind("CustomerId,SpaceId,Unit,Start,End,Quantity")] Booking booking)
    {
        if (ModelState.IsValid)
        {
            var error = await service.CreateAsync(booking);
            if (error is null) return Done(null, $"Đã đặt chỗ, thành tiền {booking.Amount.Money()}.", route: new { date = booking.Start.ToString("yyyy-MM-dd") });
            ModelState.AddModelError("", error);
        }
        await LoadLookups();
        return View(booking);
    }

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> SetStatus(int id, BookingStatus status)
    {
        var b = await db.Bookings.FindAsync(id);
        if (b is null) return NotFound();
        var allowed = (b.Status, status) is (BookingStatus.Confirmed, BookingStatus.CheckedIn)
            or (BookingStatus.Confirmed, BookingStatus.Cancelled) or (BookingStatus.CheckedIn, BookingStatus.Completed);
        if (!allowed || (status == BookingStatus.Cancelled && b.InvoiceId != null))
            return Done("Không thể chuyển sang trạng thái này.", "");
        b.Status = status;
        await db.SaveChangesAsync();
        return Done(null, "Đã cập nhật.", route: new { date = b.Start.ToString("yyyy-MM-dd") });
    }

    private async Task LoadLookups()
    {
        ViewBag.Customers = new SelectList(await db.Customers.OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
        ViewBag.Spaces = (await db.Spaces.Include(x => x.Building).Where(x => x.IsActive && (x.HourlyRate > 0 || x.DailyRate > 0))
                .OrderBy(x => x.Code).ToListAsync())
            .Select(x => new SelectListItem($"{x.Building!.Code} · {x.Code} · {x.Name} (giờ {x.HourlyRate.Money()}, ngày {x.DailyRate.Money()})", x.Id.ToString())).ToList();
    }
}
