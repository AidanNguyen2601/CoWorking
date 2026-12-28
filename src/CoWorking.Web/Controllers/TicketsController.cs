using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class TicketsController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index(string? q) =>
        View(await db.Tickets.Include(x => x.Customer).Where(x => q == null || x.Title.Contains(q)).OrderBy(x => x.Status).ThenByDescending(x => x.Priority).ThenByDescending(x => x.CreatedAt).ToListAsync());

    [Authorize(Roles = "Admin,Sales,Reception")]
    public async Task<IActionResult> Edit(int? id)
    {
        var item = id is null ? new Ticket() : await db.Tickets.FindAsync(id);
        if (item is null) return NotFound();
        await LoadLookups();
        return View(item);
    }

    [HttpPost, ActionName("Edit"), Authorize(Roles = "Admin,Sales,Reception")]
    public async Task<IActionResult> Save(int? id)
    {
        var item = id is null ? new Ticket() : await db.Tickets.FindAsync(id);
        if (item is null) return NotFound();
        // Chỉ cập nhật các trường cho phép (chống over-posting).
        if (await TryUpdateModelAsync(item, "", x => x.CustomerId, x => x.Title, x => x.Description, x => x.Priority, x => x.Status))
        {
            if (id is null) { item.CreatedAt = DateTime.Now; db.Tickets.Add(item); }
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
        ViewBag.Customers = new SelectList(await db.Customers.OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
    }
}
