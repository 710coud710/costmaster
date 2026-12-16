using costmaster.DTOs.Common;
using Microsoft.AspNetCore.Routing;

namespace costmaster.ViewModels.Shared;

/// <summary>
/// Trạng thái của một trang danh sách (tìm kiếm, bộ lọc, sắp xếp, phân trang).
/// Dùng cho Views/Shared/_Pager.cshtml và Html.SortHeader(...) để tạo link giữ nguyên các tham số đang dùng.
/// </summary>
public class ListState
{
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
    public string? SortBy { get; init; }
    public bool Desc { get; init; }

    /// <summary>Tham số query hiện tại: search, sortBy, sortDir, page, pageSize và các bộ lọc.</summary>
    public RouteValueDictionary Values { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="filters">Bộ lọc thêm, ví dụ new { isActive = q.IsActive }.</param>
    public static ListState From<T>(QueryParams q, PagedResult<T> r, object? filters = null)
    {
        var s = new ListState
        {
            Page = r.Page, PageSize = r.PageSize, TotalCount = r.TotalCount, TotalPages = r.TotalPages,
            SortBy = q.SortBy, Desc = q.Desc,
        };
        void Set(string k, object? v) { if (v is not null && v.ToString() != "") s.Values[k] = v; }
        Set("search", q.Search);
        Set("sortBy", q.SortBy);
        Set("sortDir", q.SortDir);
        Set("page", q.Page);
        if (q.PageSize != q.DefaultPageSize) Set("pageSize", q.PageSize);
        if (filters is not null)
            foreach (var kv in new RouteValueDictionary(filters)) Set(kv.Key, kv.Value);
        return s;
    }

    /// <summary>Bản sao các tham số, đổi một vài giá trị (null = bỏ tham số).</summary>
    public RouteValueDictionary With(params (string Key, object? Value)[] changes)
    {
        var d = new RouteValueDictionary(Values);
        foreach (var (k, v) in changes)
        {
            if (v is null) d.Remove(k);
            else d[k] = v;
        }
        return d;
    }

    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastIndex => Math.Min(Page * PageSize, TotalCount);
}
