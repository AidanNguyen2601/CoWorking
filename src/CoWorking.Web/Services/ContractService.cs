using System.Data;
using CoWorking.Web.Data;
using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Services;

public class ContractService(AppDbContext db, BookingService bookings)
{
    public async Task<string?> ActivateAsync(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var c = await db.Contracts.Include(x => x.Lines).ThenInclude(l => l.Space).FirstOrDefaultAsync(x => x.Id == id);
        if (c is null || c.Status != ContractStatus.Draft) return "Chỉ kích hoạt được hợp đồng nháp.";
        if (c.Lines.Count == 0) return "Hợp đồng chưa có không gian thuê.";
        foreach (var g in c.Lines.GroupBy(l => l.SpaceId))
        {
            var space = g.First().Space!;
            var used = await bookings.UsedUnitsAsync(space.Id, c.StartDate.Date, c.EndDate.Date.AddDays(1), c.Id);
            if (used + g.Sum(l => l.Quantity) > space.Units)
                return $"{space.Code}: chỉ còn {Math.Max(space.Units - used, 0)} suất trống trong thời hạn hợp đồng.";
        }
        c.Status = ContractStatus.Active;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }
}
