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
            if (!space.IsActive) return Infrastructure.Lang.T("{0}: không gian đã ngưng khai thác.", space.Code);
            if (space.BuildingId != c.BuildingId) return Infrastructure.Lang.T("{0}: không thuộc tòa nhà của hợp đồng.", space.Code);
            var used = await bookings.UsedUnitsAsync(space.Id, c.StartDate.Date, c.EndDate.Date.AddDays(1), c.Id);
            if (used + g.Sum(l => l.Quantity) > space.Units)
                return Infrastructure.Lang.T("{0}: chỉ còn {1} suất trống trong thời hạn hợp đồng.", space.Code, Math.Max(space.Units - used, 0));
        }
        c.Status = ContractStatus.Active;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }

    public static string NewNumber() => $"HDT{DateTime.Now:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
}
