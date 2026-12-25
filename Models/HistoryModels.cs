namespace QES.Models;

// Màn hình Lịch sử tính (/History).

/// GET /History?search=&amp;from=&amp;to=&amp;page=&amp;pageSize=&amp;sortBy=&amp;sortDir=
public class HistoryQuery : QueryParams
{
    public override int DefaultPageSize => 25;
    /// Từ ngày tính (giờ Việt Nam, tính cả ngày này).
    public DateOnly? From { get; set; }
    /// Đến ngày tính (giờ Việt Nam, tính cả ngày này).
    public DateOnly? To { get; set; }
}

/// Một dòng Lịch sử tính: kết quả đã lưu của một item.
public class HistoryRowDto
{
    public int ItemId { get; set; }
    public string ItemNo { get; set; } = null!;
    /// Phiên bản của item (hiện "ItemNo (R2)" từ phiên bản 2).
    public int Revision { get; set; }
    public string? DwgNo { get; set; }
    public decimal? MaterialCost { get; set; }
    public decimal? LaborCost { get; set; }
    public decimal? ProcessCost { get; set; }
    /// Tổng 3 chi phí (chưa làm tròn trăm đồng).
    public decimal? CostSum => MaterialCost + LaborCost + ProcessCost;
    /// Thời điểm tính, UTC.
    public DateTime CreateAt { get; set; }
    public string CreateBy { get; set; } = null!;
}

/// Tab Lịch sử tính (GET /History).
public class HistoryIndexViewModel
{
    public HistoryQuery Query { get; init; } = new();
    public List<HistoryRowDto> Rows { get; init; } = [];
    public ListState State { get; init; } = null!;

    /// Các lựa chọn "Hiển thị N dòng".
    public static readonly int[] PageSizes = [10, 25, 50, 100];

    /// Số item tối đa mở cùng lúc trên trang kết quả (bằng giới hạn của /Bom/Result).
    public const int MaxView = 100;
}
