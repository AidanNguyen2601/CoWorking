using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class CustomersController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index(string? q) =>
        View(await db.Customers.Where(x => q == null || x.Name.Contains(q) || x.Phone.Contains(q) || (x.TaxCode != null && x.TaxCode.Contains(q))).OrderBy(x => x.Name).ToListAsync());

    [Authorize(Roles = "Admin,Sales,Reception")]
    public async Task<IActionResult> Edit(int? id)
    {
        var item = id is null ? new Customer() : await db.Customers.FindAsync(id);
        if (item is null) return NotFound();
        await LoadLookups();
        return View(item);
    }

    [HttpPost, ActionName("Edit"), Authorize(Roles = "Admin,Sales,Reception")]
    public async Task<IActionResult> Save(int? id)
    {
        var item = id is null ? new Customer() : await db.Customers.FindAsync(id);
        if (item is null) return NotFound();
        // Chỉ cập nhật các trường cho phép (chống over-posting).
        if (await TryUpdateModelAsync(item, "", x => x.Type, x => x.Name, x => x.TaxCode, x => x.ContactName, x => x.Phone, x => x.Email, x => x.Address))
        {
            if (id is null) {  db.Customers.Add(item); }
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
