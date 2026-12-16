namespace costmaster.DTOs.Common;

public class QueryParams
{
    /// <summary>Giới hạn trang để (Page - 1) * PageSize không tràn int (OFFSET âm → lỗi SQL).</summary>
    public const int MaxPage = 1_000_000;

    private int _page = 1;
    private int _pageSize = 20;

    public int Page { get => _page; set => _page = Math.Clamp(value, 1, MaxPage); }
    public int PageSize { get => _pageSize; set => _pageSize = Math.Clamp(value, 1, 100); }
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }

    public bool Desc => string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase);
    public string SortKey => (SortBy ?? "id").Trim().ToLowerInvariant();
}
