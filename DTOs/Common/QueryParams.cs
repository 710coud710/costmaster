namespace costmaster.DTOs.Common;

public class QueryParams
{
    private int _page = 1;
    private int _pageSize = 20;

    public int Page { get => _page; set => _page = value < 1 ? 1 : value; }
    public int PageSize { get => _pageSize; set => _pageSize = Math.Clamp(value, 1, 100); }
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }

    public bool Desc => string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase);
    public string SortKey => (SortBy ?? "id").Trim().ToLowerInvariant();
}
