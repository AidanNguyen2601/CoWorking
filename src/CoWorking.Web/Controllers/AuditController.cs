using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

/// <summary>Nhật ký thao tác: ai, lúc nào, làm gì, dữ liệu trước/sau.</summary>
[Perm(P.AdminAudit)]
public class AuditController(AppDbContext db) : AppController
{
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, string? user, string? op, string? entity, string? q)
    {
        var start = (from ?? DateTime.Today.AddDays(-7)).Date;
        var end = (to ?? DateTime.Today).Date;
        ViewBag.From = start;
        ViewBag.To = end;
        ViewBag.Actions = await db.AuditLogs.AsNoTracking().Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync();
        ViewBag.Entities = await db.AuditLogs.AsNoTracking().Where(a => a.Entity != null).Select(a => a.Entity!).Distinct().OrderBy(a => a).ToListAsync();
        var next = end.AddDays(1);
        return View(await PageAsync(db.AuditLogs.AsNoTracking()
            .Where(a => a.At >= start && a.At < next)
            .Where(a => user == null || a.UserName!.Contains(user))
            .Where(a => op == null || a.Action == op)
            .Where(a => entity == null || a.Entity == entity)
            .Where(a => q == null || a.Summary!.Contains(q) || a.EntityId == q || a.Changes!.Contains(q))
            .OrderByDescending(a => a.Id)));
    }

    public async Task<IActionResult> Details(long id)
    {
        var a = await db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return a is null ? NotFound() : View(a);
    }
}
