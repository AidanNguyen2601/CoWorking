using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

/// <summary>Danh bạ khách hàng dùng chung mọi tòa nhà (một khách có thể thuê ở nhiều nơi).</summary>
[Perm(P.CustomersView)]
public class CustomersController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index(string? q, CustomerType? type) =>
        View(await PageAsync(db.Customers.AsNoTracking()
            .Where(x => q == null || x.Name.Contains(q) || x.Phone.Contains(q) || (x.TaxCode != null && x.TaxCode.Contains(q)) || (x.Email != null && x.Email.Contains(q)))
            .Where(x => type == null || x.Type == type)
            .OrderBy(x => x.Name)));

    public async Task<IActionResult> Details(int id)
    {
        var c = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        ViewBag.Contracts = await db.Contracts.AsNoTracking().InScope(Me).Include(x => x.Building).Include(x => x.Lines)
            .Where(x => x.CustomerId == id).OrderByDescending(x => x.StartDate).ToListAsync();
        ViewBag.Invoices = Me.Has(P.InvoicesView)
            ? await db.Invoices.AsNoTracking().InScope(Me).Where(x => x.CustomerId == id).OrderByDescending(x => x.Period).Take(24).ToListAsync()
            : new List<Invoice>();
        ViewBag.Bookings = await db.Bookings.AsNoTracking().InScope(Me).Include(x => x.Space)
            .Where(x => x.CustomerId == id).OrderByDescending(x => x.Start).Take(20).ToListAsync();
        ViewBag.Tickets = await db.Tickets.AsNoTracking().InScope(Me).Where(x => x.CustomerId == id).OrderByDescending(x => x.CreatedAt).Take(20).ToListAsync();
        return View(c);
    }

    [Perm(P.CustomersEdit)]
    public async Task<IActionResult> Edit(int? id)
    {
        var item = id is null ? new Customer() : await db.Customers.FindAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost, ActionName("Edit"), Perm(P.CustomersEdit)]
    public async Task<IActionResult> Save(int? id)
    {
        var item = id is null ? new Customer() : await db.Customers.FindAsync(id);
        if (item is null) return NotFound();
        ApplyRowVersion(item);
        if (await TryUpdateModelAsync(item, "", x => x.Type, x => x.Name, x => x.TaxCode, x => x.ContactName, x => x.Phone, x => x.Email, x => x.Address))
        {
            if (item.TaxCode is { Length: > 0 } tax && await db.Customers.AnyAsync(c => c.TaxCode == tax && c.Id != item.Id))
                ModelState.AddModelError(nameof(item.TaxCode), Lang.T("Mã số thuế đã có ở khách hàng khác."));
            else
            {
                if (id is null) db.Customers.Add(item);
                if (await TrySaveAsync(db)) return Done(null, "Đã lưu.", nameof(Details), new { id = item.Id });
            }
        }
        return View(item);
    }
}
