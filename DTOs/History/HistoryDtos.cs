using costmaster.DTOs.Common;

namespace costmaster.DTOs.History;

/// <summary>GET /History?search=&amp;from=&amp;to=&amp;page=&amp;pageSize=&amp;sortBy=&amp;sortDir=</summary>
public class HistoryQuery : QueryParams
{
    public override int DefaultPageSize => 25;
    /// <summary>Từ ngày tính (giờ Việt Nam, tính cả ngày này).</summary>
    public DateOnly? From { get; set; }
    /// <summary>Đến ngày tính (giờ Việt Nam, tính cả ngày này).</summary>
    public DateOnly? To { get; set; }
}

/// <summary>Một dòng Lịch sử tính: kết quả đã lưu của một item.</summary>
public class HistoryRowDto
{
    public int ItemId { get; set; }
    public string ItemNo { get; set; } = null!;
    public string? DwgNo { get; set; }
    public decimal? MaterialCost { get; set; }
    public decimal? LaborCost { get; set; }
    public decimal? ProcessCost { get; set; }
    /// <summary>Tổng 3 chi phí (chưa làm tròn trăm đồng).</summary>
    public decimal? CostSum => MaterialCost + LaborCost + ProcessCost;
    /// <summary>Thời điểm tính, UTC.</summary>
    public DateTime CreateAt { get; set; }
    public string CreateBy { get; set; } = null!;
}
