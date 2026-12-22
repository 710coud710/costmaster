using System.Linq.Expressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Models;

// Dùng chung cho mọi màn hình: phân trang / sắp xếp, trạng thái danh sách, lỗi nghiệp vụ, trang lỗi, người dùng hiện tại.

/// <summary>
/// Người dùng đang thao tác (ghi vào create_by). Chưa có đăng nhập → luôn "admin".
/// Khi có đăng nhập: chỉ sửa chỗ này (đọc HttpContext.User.Identity.Name).
/// </summary>
public static class CurrentUser
{
    public const string Name = "admin";
}

// ---------- Lỗi nghiệp vụ: service ném, controller bắt và hiện thông báo ----------

public class NotFoundException(string message) : Exception(message);

public class ConflictException(string message) : Exception(message);

public class BadRequestException(string message) : Exception(message);

// ---------- Phân trang, tìm kiếm, sắp xếp ----------

/// <summary>Tham số chung của trang danh sách: search, sortBy, sortDir, page, pageSize.</summary>
public class QueryParams
{
    /// <summary>Giới hạn trang để (Page - 1) * PageSize không tràn int (OFFSET âm → lỗi SQL).</summary>
    public const int MaxPage = 1_000_000;

    private int _page = 1;
    private int? _pageSize;

    /// <summary>Số dòng / trang khi không truyền pageSize. Lớp con đổi được (vd. trang BOM = 10).</summary>
    public virtual int DefaultPageSize => 20;

    public int Page { get => _page; set => _page = Math.Clamp(value, 1, MaxPage); }
    public int PageSize { get => _pageSize ?? DefaultPageSize; set => _pageSize = Math.Clamp(value, 1, 100); }
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }

    public bool Desc => string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase);
    public string SortKey => (SortBy ?? "id").Trim().ToLowerInvariant();
}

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
    public static IOrderedQueryable<T> OrderByDir<T, TKey>(this IQueryable<T> q, Expression<Func<T, TKey>> key, bool desc)
        => desc ? q.OrderByDescending(key) : q.OrderBy(key);
}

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

    /// <param name="filters">Bộ lọc thêm, ví dụ new { currency = q.Currency }.</param>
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

// ---------- Trang lỗi (Views/Shared/Error.cshtml) ----------

public class ErrorViewModel
{
    public string? RequestId { get; set; }
    public int? StatusCode { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
