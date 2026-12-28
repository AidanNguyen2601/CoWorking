using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Infrastructure;

public interface IPaged
{
    int Page { get; }
    int Size { get; }
    int Total { get; }
    int Pages { get; }
}

public class Paged<T>(List<T> items, int page, int size, int total) : IPaged
{
    public static readonly int[] Sizes = [20, 50, 100];
    public List<T> Items { get; } = items;
    public int Page { get; } = page;
    public int Size { get; } = size;
    public int Total { get; } = total;
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)Size));
}

public static class PagingExtensions
{
    public static async Task<Paged<T>> ToPagedAsync<T>(this IQueryable<T> query, int page, int size)
    {
        if (!Paged<T>.Sizes.Contains(size)) size = 20;
        var total = await query.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
        page = Math.Clamp(page, 1, pages);
        var items = await query.Skip((page - 1) * size).Take(size).ToListAsync();
        return new Paged<T>(items, page, size, total);
    }

    public static Paged<T> ToPaged<T>(this IEnumerable<T> source, int page, int size)
    {
        if (!Paged<T>.Sizes.Contains(size)) size = 20;
        var list = source as IList<T> ?? source.ToList();
        var pages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)size));
        page = Math.Clamp(page, 1, pages);
        return new Paged<T>(list.Skip((page - 1) * size).Take(size).ToList(), page, size, list.Count);
    }
}
