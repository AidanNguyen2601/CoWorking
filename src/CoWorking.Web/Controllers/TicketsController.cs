using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

[Perm(P.TicketsView)]
public class TicketsController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index(string? q, TicketStatus? status, TicketPriority? priority, int? buildingId, bool open = false)
    {
        ViewBag.Buildings = new SelectList(await db.Buildings.AsNoTracking().InScope(Me).OrderBy(x => x.Code).ToListAsync(), "Id", "Name");
        return View(await PageAsync(db.Tickets.AsNoTracking().InScope(Me).Include(x => x.Customer).Include(x => x.Building)
            .Where(x => q == null || x.Title.Contains(q) || x.Customer!.Name.Contains(q))
            .Where(x => status == null || x.Status == status)
            .Where(x => !open || x.Status != TicketStatus.Resolved)
            .Where(x => priority == null || x.Priority == priority)
            .Where(x => buildingId == null || x.BuildingId == buildingId)
            .OrderBy(x => x.Status).ThenByDescending(x => x.Priority).ThenByDescending(x => x.CreatedAt)));
    }

    [Perm(P.TicketsEdit)]
    public async Task<IActionResult> Edit(int? id)
    {
        var item = id is null ? new Ticket() : await db.Tickets.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        await LoadLookups();
        return View(item);
    }

    [HttpPost, ActionName("Edit"), Perm(P.TicketsEdit)]
    public async Task<IActionResult> Save(int? id)
    {
        var item = id is null ? new Ticket() : await db.Tickets.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        ApplyRowVersion(item);
        if (await TryUpdateModelAsync(item, "", x => x.BuildingId, x => x.CustomerId, x => x.Title, x => x.Description, x => x.Priority, x => x.Status))
        {
            if (item.BuildingId is null || !Me.CanAccessBuilding(item.BuildingId) || !await db.Buildings.AnyAsync(b => b.Id == item.BuildingId))
                ModelState.AddModelError(nameof(item.BuildingId), Lang.T("Chọn tòa nhà hợp lệ."));
            else if (!await db.Customers.AnyAsync(c => c.Id == item.CustomerId))
                ModelState.AddModelError(nameof(item.CustomerId), Lang.T("Chọn khách hàng."));
            else
            {
                if (id is null) { item.CreatedAt = DateTime.Now; db.Tickets.Add(item); }
                if (await TrySaveAsync(db)) return Done(null, "Đã lưu.");
            }
        }
        await LoadLookups();
        return View(item);
    }

    private async Task LoadLookups()
    {
        ViewBag.Customers = new SelectList(await db.Customers.AsNoTracking().OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
        ViewBag.Buildings = new SelectList(await db.Buildings.AsNoTracking().InScope(Me).OrderBy(x => x.Code).ToListAsync(), "Id", "Name");
    }
}
