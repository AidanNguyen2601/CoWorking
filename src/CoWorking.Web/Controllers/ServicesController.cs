using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class ServicesController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Customers = new SelectList(await db.Customers.OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
        ViewBag.Services = new SelectList(await db.Services.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
        ViewBag.Usages = await db.ServiceUsages.Include(x => x.Customer).Include(x => x.ServiceItem)
            .OrderByDescending(x => x.Date).ThenByDescending(x => x.Id).Take(100).ToListAsync();
        return View(await db.Services.OrderBy(x => x.Name).ToListAsync());
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(string name, string unitName, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(unitName) || price < 0) return Done("Dữ liệu không hợp lệ.", "");
        db.Services.Add(new ServiceItem { Name = name.Trim(), UnitName = unitName.Trim(), Price = price });
        await db.SaveChangesAsync();
        return Done(null, "Đã thêm dịch vụ.");
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Toggle(int id)
    {
        var s = await db.Services.FindAsync(id);
        if (s is null) return NotFound();
        s.IsActive = !s.IsActive;
        await db.SaveChangesAsync();
        return Done(null, "Đã cập nhật.");
    }

    [HttpPost, Authorize(Roles = "Admin,Reception,Accountant")]
    public async Task<IActionResult> Use(int customerId, int serviceItemId, decimal quantity, DateTime date)
    {
        var s = await db.Services.FindAsync(serviceItemId);
        if (s is null || !s.IsActive || quantity <= 0 || date == default || !await db.Customers.AnyAsync(c => c.Id == customerId))
            return Done("Dữ liệu không hợp lệ.", "");
        db.ServiceUsages.Add(new ServiceUsage { CustomerId = customerId, ServiceItemId = s.Id, Quantity = quantity, Price = s.Price, Date = date });
        await db.SaveChangesAsync();
        return Done(null, "Đã ghi nhận sử dụng dịch vụ.");
    }
}
