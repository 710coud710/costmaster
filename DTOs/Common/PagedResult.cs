using Microsoft.EntityFrameworkCore;

namespace costmaster.DTOs.Common;

public class PagedResult<T>
{
    public List<T> Items { get; set; } = [];
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public static class PagingExtensions
{
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, QueryParams p)
    {
        var total = await query.CountAsync();
        var items = await query.Skip((p.Page - 1) * p.PageSize).Take(p.PageSize).ToListAsync();
        return new PagedResult<T> { Items = items, Page = p.Page, PageSize = p.PageSize, TotalCount = total };
    }

    /// <summary>Phân trang dữ liệu đã nằm trong bộ nhớ (vd. kết quả store procedure).</summary>
    public static PagedResult<T> ToPaged<T>(this IEnumerable<T> source, QueryParams p)
    {
        var list = source as IList<T> ?? source.ToList();
        var items = list.Skip((p.Page - 1) * p.PageSize).Take(p.PageSize).ToList();
        return new PagedResult<T> { Items = items, Page = p.Page, PageSize = p.PageSize, TotalCount = list.Count };
    }

    /// <summary>Sắp xếp tăng / giảm dần; trả IOrderedQueryable để nối thêm ThenBy (thứ tự phụ).</summary>
    public static IOrderedQueryable<T> OrderByDir<T, TKey>(this IQueryable<T> q, System.Linq.Expressions.Expression<Func<T, TKey>> key, bool desc)
        => desc ? q.OrderByDescending(key) : q.OrderBy(key);
}
