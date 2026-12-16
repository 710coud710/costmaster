using costmaster.DTOs.History;
using costmaster.ViewModels.Shared;

namespace costmaster.ViewModels.History;

/// <summary>Tab Lịch sử tính (GET /History).</summary>
public class HistoryIndexViewModel
{
    public HistoryQuery Query { get; init; } = new();
    public List<HistoryRowDto> Rows { get; init; } = [];
    public ListState State { get; init; } = null!;

    /// <summary>Các lựa chọn "Hiển thị N dòng".</summary>
    public static readonly int[] PageSizes = [10, 25, 50, 100];

    /// <summary>Số item tối đa mở cùng lúc trên trang kết quả (bằng giới hạn của /Bom/Result).</summary>
    public const int MaxView = 100;
}
