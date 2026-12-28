using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class HomeController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var month = new DateTime(today.Year, today.Month, 1);
        var soon = today.AddDays(30);

        // Lấp đầy = suất đang có hợp đồng thuê / tổng suất (trừ phòng họp, sự kiện, VP ảo).
        var spaces = await db.Spaces.Include(s => s.Building)
            .Where(s => s.IsActive && s.Type <= SpaceType.PrivateOffice).ToListAsync();
        var leased = await db.ContractLines
            .Where(l => (l.Contract!.Status == ContractStatus.Active || l.Contract.Status == ContractStatus.Terminated)
                        && l.Contract.StartDate <= today && l.Contract.EndDate >= today)
            .Select(l => new { l.SpaceId, l.Quantity }).ToListAsync();
        var occupancy = spaces.GroupBy(s => s.Building!.Name)
            .Select(g => new OccupancyRow(g.Key, g.Sum(s => s.Units),
                leased.Where(l => g.Any(s => s.Id == l.SpaceId)).Sum(l => l.Quantity))).ToList();

        var open = await db.Invoices.Include(i => i.Customer)
            .Where(i => i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Partial).ToListAsync();

        return View(new DashboardVm(
            occupancy,
            await db.Bookings.CountAsync(b => b.Status != BookingStatus.Cancelled && b.Start < tomorrow && b.End > today),
            await db.Tickets.CountAsync(t => t.Status != TicketStatus.Resolved),
            open.Sum(i => i.Outstanding),
            await db.Payments.Where(p => p.PaidAt >= month).SumAsync(p => p.Amount),
            await db.Contracts.Include(c => c.Customer)
                .Where(c => c.Status == ContractStatus.Active && c.EndDate >= today && c.EndDate <= soon)
                .OrderBy(c => c.EndDate).ToListAsync(),
            open.Where(i => i.DueDate < today).OrderBy(i => i.DueDate).ToList()));
    }

    [AllowAnonymous]
    public IActionResult Error() => View();
}
