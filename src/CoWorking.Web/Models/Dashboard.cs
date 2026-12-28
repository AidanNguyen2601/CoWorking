namespace CoWorking.Web.Models;

public record OccupancyRow(string Building, int Total, int Used)
{
    public int Percent => Total == 0 ? 0 : (int)Math.Round(Used * 100.0 / Total);
}
public record DashboardVm(List<OccupancyRow> Occupancy, int TodayBookings, int OpenTickets, decimal Receivable,
    decimal CollectedThisMonth, List<Contract> Expiring, List<Invoice> Overdue);
public record RevenueRow(string Period, decimal Billed, decimal Collected);
