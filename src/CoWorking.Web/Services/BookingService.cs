using System.Data;
using CoWorking.Web.Data;
using CoWorking.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Services;

public class BookingService(AppDbContext db)
{
    /// <summary>Số suất đã bị chiếm (hợp đồng hiệu lực/thanh lý đến ngày cuối + đặt chỗ) trong khoảng thời gian.</summary>
    public async Task<int> UsedUnitsAsync(int spaceId, DateTime from, DateTime to, int? exceptContractId = null)
    {
        var contracts = await db.ContractLines
            .Where(l => l.SpaceId == spaceId && (l.Contract!.Status == ContractStatus.Active || l.Contract.Status == ContractStatus.Terminated) && l.ContractId != exceptContractId)
            .Select(l => new { l.Contract!.StartDate, l.Contract.EndDate, l.Quantity }).ToListAsync();
        var bookings = await db.Bookings
            .Where(x => x.SpaceId == spaceId && x.Status != BookingStatus.Cancelled && x.Start < to && x.End > from)
            .Select(x => new { x.Start, x.End, x.Quantity }).ToListAsync();
        var items = contracts.Select(c => (c.StartDate.Date, c.EndDate.Date.AddDays(1), c.Quantity))
            .Concat(bookings.Select(x => (x.Start, x.End, x.Quantity)));
        return Rules.PeakUsage(items, from, to);
    }

    /// <returns>Thông báo lỗi, hoặc null nếu đặt thành công.</returns>
    public async Task<string?> CreateAsync(Booking booking)
    {
        if (booking.End <= booking.Start) return "Thời gian kết thúc phải sau thời gian bắt đầu.";
        if (booking.Unit == BookingUnit.Day)
        {
            booking.Start = booking.Start.Date;
            booking.End = booking.End.AddTicks(-1).Date.AddDays(1);
        }
        // Serializable: hai lễ tân đặt cùng lúc không thể cùng lấy suất cuối.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var space = await db.Spaces.FindAsync(booking.SpaceId);
        if (space is null || !space.IsActive) return "Không gian không khả dụng.";
        var rate = booking.Unit == BookingUnit.Hour ? space.HourlyRate : space.DailyRate;
        if (rate <= 0) return "Không gian này không bán theo hình thức đã chọn.";
        var free = space.Units - await UsedUnitsAsync(space.Id, booking.Start, booking.End);
        if (booking.Quantity > free) return $"Chỉ còn {Math.Max(free, 0)} suất trống trong khung giờ này.";

        booking.Amount = Rules.BookingAmount(booking.Unit == BookingUnit.Hour, booking.Start, booking.End, space.HourlyRate, space.DailyRate, booking.Quantity);
        booking.Status = BookingStatus.Confirmed;
        booking.InvoiceId = null;
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }
}
