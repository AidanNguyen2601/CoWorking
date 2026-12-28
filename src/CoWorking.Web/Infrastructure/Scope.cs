using CoWorking.Web.Models;

namespace CoWorking.Web.Infrastructure;

/// <summary>Lọc theo vùng dữ liệu (tòa nhà) của người dùng hiện tại.</summary>
public static class Scope
{
    public static IQueryable<Building> InScope(this IQueryable<Building> q, CurrentUser u)
    {
        if (u.AllBuildings) return q;
        var ids = u.BuildingIds;
        return q.Where(x => ids.Contains(x.Id));
    }

    public static IQueryable<Space> InScope(this IQueryable<Space> q, CurrentUser u)
    {
        if (u.AllBuildings) return q;
        var ids = u.BuildingIds;
        return q.Where(x => ids.Contains(x.BuildingId));
    }

    public static IQueryable<Contract> InScope(this IQueryable<Contract> q, CurrentUser u)
    {
        if (u.AllBuildings) return q;
        var ids = u.BuildingIds;
        return q.Where(x => x.BuildingId != null && ids.Contains(x.BuildingId.Value));
    }

    public static IQueryable<Booking> InScope(this IQueryable<Booking> q, CurrentUser u)
    {
        if (u.AllBuildings) return q;
        var ids = u.BuildingIds;
        return q.Where(x => ids.Contains(x.Space!.BuildingId));
    }

    public static IQueryable<Invoice> InScope(this IQueryable<Invoice> q, CurrentUser u)
    {
        if (u.AllBuildings) return q;
        var ids = u.BuildingIds;
        return q.Where(x => x.BuildingId != null && ids.Contains(x.BuildingId.Value));
    }

    public static IQueryable<ServiceUsage> InScope(this IQueryable<ServiceUsage> q, CurrentUser u)
    {
        if (u.AllBuildings) return q;
        var ids = u.BuildingIds;
        return q.Where(x => x.BuildingId != null && ids.Contains(x.BuildingId.Value));
    }

    public static IQueryable<Ticket> InScope(this IQueryable<Ticket> q, CurrentUser u)
    {
        if (u.AllBuildings) return q;
        var ids = u.BuildingIds;
        return q.Where(x => x.BuildingId != null && ids.Contains(x.BuildingId.Value));
    }

    public static IQueryable<Payment> InScope(this IQueryable<Payment> q, CurrentUser u, IQueryable<Invoice> invoices)
    {
        if (u.AllBuildings) return q;
        var allowed = invoices.InScope(u).Select(i => i.Id);
        return q.Where(p => allowed.Contains(p.InvoiceId));
    }

    /// <summary>Danh sách tòa nhà của người dùng dạng CSV cho T-SQL; null = mọi tòa nhà.</summary>
    public static string? ScopeCsv(this CurrentUser u) => u.AllBuildings ? null : string.Join(',', u.BuildingIds.DefaultIfEmpty(0));
}
