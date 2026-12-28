using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

[Perm(P.ServicesView)]
public class ServicesController(AppDbContext db) : AppController
{
    /// <summary>Ghi nhận sử dụng dịch vụ (theo tòa nhà trong vùng dữ liệu).</summary>
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, int? buildingId, string? q, bool? billed)
    {
        var start = (from ?? DateTime.Today.AddDays(-30)).Date;
        var end = (to ?? DateTime.Today).Date;
        ViewBag.From = start;
        ViewBag.To = end;
        await LoadLookups();
        var next = end.AddDays(1);
        return View(await PageAsync(db.ServiceUsages.AsNoTracking().InScope(Me).Include(x => x.Customer).Include(x => x.ServiceItem).Include(x => x.Building)
            .Where(x => x.Date >= start && x.Date < next)
            .Where(x => buildingId == null || x.BuildingId == buildingId)
            .Where(x => billed == null || (x.InvoiceId != null) == billed)
            .Where(x => q == null || x.Customer!.Name.Contains(q) || x.ServiceItem!.Name.Contains(q))
            .OrderByDescending(x => x.Date).ThenByDescending(x => x.Id)));
    }

    public async Task<IActionResult> Catalog() => View(await db.Services.AsNoTracking().OrderBy(x => x.Name).ToListAsync());

    [HttpPost, Perm(P.ServicesManage)]
    public async Task<IActionResult> Create(string name, string unitName, decimal price)
    {
        name = (name ?? "").Trim();
        unitName = (unitName ?? "").Trim();
        if (name.Length is 0 or > 150 || unitName.Length is 0 or > 30 || price is < 0 or > 1_000_000_000_000m)
            return Done("Dữ liệu không hợp lệ.", "", nameof(Catalog));
        db.Services.Add(new ServiceItem { Name = name, UnitName = unitName, Price = price });
        await db.SaveChangesAsync();
        return Done(null, "Đã thêm dịch vụ.", nameof(Catalog));
    }

    [HttpPost, Perm(P.ServicesManage)]
    public async Task<IActionResult> Update(int id, decimal price)
    {
        var s = await db.Services.FindAsync(id);
        if (s is null) return NotFound();
        ApplyRowVersion(s);
        if (price is < 0 or > 1_000_000_000_000m) return Done("Dữ liệu không hợp lệ.", "", nameof(Catalog));
        s.Price = price;
        await db.SaveChangesAsync();
        return Done(null, "Đã cập nhật.", nameof(Catalog));
    }

    [HttpPost, Perm(P.ServicesManage)]
    public async Task<IActionResult> Toggle(int id)
    {
        var s = await db.Services.FindAsync(id);
        if (s is null) return NotFound();
        s.IsActive = !s.IsActive;
        await db.SaveChangesAsync();
        return Done(null, "Đã cập nhật.", nameof(Catalog));
    }

    [HttpPost, Perm(P.ServicesUse)]
    public async Task<IActionResult> Use(int customerId, int buildingId, int serviceItemId, decimal quantity, DateTime date)
    {
        var s = await db.Services.FindAsync(serviceItemId);
        if (s is null || !s.IsActive || quantity is <= 0 or > 1_000_000 || date == default || date > DateTime.Today.AddDays(1)
            || !Me.CanAccessBuilding(buildingId) || !await db.Buildings.AnyAsync(b => b.Id == buildingId)
            || !await db.Customers.AnyAsync(c => c.Id == customerId))
            return Done("Dữ liệu không hợp lệ.", "");
        db.ServiceUsages.Add(new ServiceUsage
        {
            CustomerId = customerId, BuildingId = buildingId, ServiceItemId = s.Id,
            Quantity = Math.Round(quantity, 2), Price = s.Price, Date = date.Date
        });
        await db.SaveChangesAsync();
        return Done(null, "Đã ghi nhận sử dụng dịch vụ.");
    }

    [HttpPost, Perm(P.ServicesUse)]
    public async Task<IActionResult> Delete(int id)
    {
        var u = await db.ServiceUsages.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        if (u is null) return NotFound();
        if (u.InvoiceId is not null) return Done("Đã lên hóa đơn, không xóa được.", "");
        db.ServiceUsages.Remove(u);
        await db.SaveChangesAsync();
        return Done(null, "Đã xóa.");
    }

    private async Task LoadLookups()
    {
        ViewBag.Customers = new SelectList(await db.Customers.AsNoTracking().OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
        ViewBag.Services = new SelectList((await db.Services.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync())
            .Select(x => new { x.Id, Text = $"{x.Name} ({x.Price.Money()}/{x.UnitName})" }), "Id", "Text");
        ViewBag.Buildings = new SelectList(await db.Buildings.AsNoTracking().InScope(Me).OrderBy(x => x.Code).ToListAsync(), "Id", "Name");
    }
}
