namespace CoWorking.Web.Services;

/// <summary>Quy tắc nghiệp vụ thuần (không phụ thuộc CSDL) để dễ kiểm thử.</summary>
public static class Rules
{
    public static bool Overlaps(DateTime s1, DateTime e1, DateTime s2, DateTime e2) => s1 < e2 && s2 < e1;

    /// <summary>Số suất bị chiếm cao nhất tại một thời điểm trong [from, to).</summary>
    public static int PeakUsage(IEnumerable<(DateTime Start, DateTime End, int Qty)> items, DateTime from, DateTime to)
    {
        var list = items.Where(i => Overlaps(i.Start, i.End, from, to)).ToList();
        return list.Select(i => i.Start > from ? i.Start : from)
            .Select(t => list.Where(i => i.Start <= t && t < i.End).Sum(i => i.Qty))
            .DefaultIfEmpty(0).Max();
    }

    /// <summary>Tiền thuê trong tháng, tính theo số ngày hiệu lực (ngày cuối được tính).</summary>
    public static (int Days, int DaysInMonth, decimal Amount) Prorate(decimal monthly, DateTime start, DateTime end, int year, int month)
    {
        var first = new DateTime(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var from = start.Date > first ? start.Date : first;
        var to = end.Date < last ? end.Date : last;
        var total = last.Day;
        if (to < from) return (0, total, 0);
        var days = (to - from).Days + 1;
        return (days, total, Math.Round(monthly * days / total, 0, MidpointRounding.AwayFromZero));
    }

    /// <summary>Theo giờ: làm tròn lên từng giờ. Theo ngày: mỗi ngày lịch có sử dụng.</summary>
    public static decimal BookingAmount(bool byHour, DateTime start, DateTime end, decimal hourly, decimal daily, int qty)
    {
        var units = byHour
            ? (decimal)Math.Ceiling((end - start).TotalHours)
            : (end.AddTicks(-1).Date - start.Date).Days + 1;
        return units * (byHour ? hourly : daily) * qty;
    }
}
