using CoWorking.Web.Services;

namespace CoWorking.Tests;

/// <summary>Quy tắc tính tiền và kiểm tra suất (Services/Rules.cs).</summary>
public class RulesTests
{
    [Fact]
    public void Prorate_FullMonth_ChargesFullPrice()
    {
        var r = Rules.Prorate(3_100_000m, new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 2026, 3);
        Assert.Equal((31, 31, 3_100_000m), r);
    }

    [Fact]
    public void Prorate_StartsMidMonth_ChargesActiveDaysIncludingFirstDay()
    {
        // 15/03 → 31/03 = 17 ngày / 31
        var r = Rules.Prorate(3_100_000m, new DateTime(2026, 3, 15), new DateTime(2027, 3, 14), 2026, 3);
        Assert.Equal(17, r.Days);
        Assert.Equal(1_700_000m, r.Amount);
    }

    [Fact]
    public void Prorate_EndsMidMonth_IncludesLastDay()
    {
        // 01/04 → 10/04 = 10 ngày / 30
        var r = Rules.Prorate(3_000_000m, new DateTime(2025, 4, 11), new DateTime(2026, 4, 10), 2026, 4);
        Assert.Equal((10, 30, 1_000_000m), r);
    }

    [Fact]
    public void Prorate_OutsideMonth_ChargesNothing()
    {
        var r = Rules.Prorate(1_000_000m, new DateTime(2026, 5, 1), new DateTime(2026, 6, 30), 2026, 4);
        Assert.Equal(0, r.Days);
        Assert.Equal(0m, r.Amount);
    }

    [Fact]
    public void Prorate_LeapFebruary_Uses29Days()
    {
        var r = Rules.Prorate(2_900_000m, new DateTime(2028, 2, 20), new DateTime(2029, 2, 19), 2028, 2);
        Assert.Equal((10, 29, 1_000_000m), r);
    }

    [Fact]
    public void Prorate_RoundsAwayFromZero()
    {
        // 1.000.000 × 1 / 3? Dùng tháng 30 ngày: 1.000.000 × 1/30 = 33.333,33 → 33.333; 45 × 1/30 = 1,5 → 2
        Assert.Equal(2m, Rules.Prorate(45m, new DateTime(2026, 4, 30), new DateTime(2026, 4, 30), 2026, 4).Amount);
    }

    [Theory]
    [InlineData(9, 0, 10, 0, 1)]     // đúng 1 giờ
    [InlineData(9, 0, 10, 1, 2)]     // 1 giờ 1 phút → làm tròn lên 2 giờ
    [InlineData(14, 0, 15, 30, 2)]   // 1,5 giờ → 2 giờ
    [InlineData(8, 0, 17, 0, 9)]
    public void BookingAmount_Hourly_RoundsUpToWholeHours(int h1, int m1, int h2, int m2, int hours)
    {
        var d = new DateTime(2026, 6, 1);
        var amount = Rules.BookingAmount(true, d.AddHours(h1).AddMinutes(m1), d.AddHours(h2).AddMinutes(m2), 200_000m, 0m, 1);
        Assert.Equal(hours * 200_000m, amount);
    }

    [Fact]
    public void BookingAmount_Daily_CountsCalendarDaysUsed()
    {
        // 01/06 00:00 → 04/06 00:00 = 3 ngày lịch
        Assert.Equal(3 * 160_000m, Rules.BookingAmount(false, new DateTime(2026, 6, 1), new DateTime(2026, 6, 4), 0m, 160_000m, 1));
        // 01/06 22:00 → 02/06 02:00 dùng 2 ngày lịch
        Assert.Equal(2 * 160_000m, Rules.BookingAmount(false, new DateTime(2026, 6, 1, 22, 0, 0), new DateTime(2026, 6, 2, 2, 0, 0), 0m, 160_000m, 1));
    }

    [Fact]
    public void BookingAmount_MultipliesByQuantity()
    {
        var d = new DateTime(2026, 6, 1, 9, 0, 0);
        Assert.Equal(3 * 2 * 35_000m, Rules.BookingAmount(true, d, d.AddHours(2), 35_000m, 0m, 3));
    }

    [Fact]
    public void Overlaps_TouchingIntervalsDoNotOverlap()
    {
        var d = new DateTime(2026, 6, 1);
        Assert.False(Rules.Overlaps(d.AddHours(9), d.AddHours(10), d.AddHours(10), d.AddHours(11)));
        Assert.True(Rules.Overlaps(d.AddHours(9), d.AddHours(10.5), d.AddHours(10), d.AddHours(11)));
    }

    [Fact]
    public void PeakUsage_SumsOnlyConcurrentItems()
    {
        var d = new DateTime(2026, 6, 1);
        var items = new[]
        {
            (d.AddHours(8), d.AddHours(10), 2),
            (d.AddHours(9), d.AddHours(12), 3),   // trùng 9–10 với dòng trên → đỉnh 5
            (d.AddHours(10), d.AddHours(11), 1),  // 10–11: 3 + 1 = 4
            (d.AddHours(13), d.AddHours(14), 10), // ngoài khoảng xét
        };
        Assert.Equal(5, Rules.PeakUsage(items, d.AddHours(8), d.AddHours(12)));
        Assert.Equal(4, Rules.PeakUsage(items, d.AddHours(10), d.AddHours(12)));
        Assert.Equal(0, Rules.PeakUsage(items, d.AddHours(12), d.AddHours(13)));
    }

    [Fact]
    public void PeakUsage_ItemStartingBeforeWindowCounts()
    {
        var d = new DateTime(2026, 6, 1);
        var items = new[] { (d, d.AddDays(30), 4) }; // hợp đồng dài hạn
        Assert.Equal(4, Rules.PeakUsage(items, d.AddDays(5).AddHours(9), d.AddDays(5).AddHours(10)));
    }
}
