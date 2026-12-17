using costmaster.DTOs.Bom;
using costmaster.ViewModels.Shared;

namespace costmaster.ViewModels.Bom;

/// <summary>Trang Chi tiết BOM.</summary>
public class BomIndexViewModel
{
    public BomQuery Query { get; init; } = new();
    public List<BomRowDto> Rows { get; init; } = [];
    public ListState State { get; init; } = null!;
    /// <summary>Không đọc được store getPriceProduct → thông báo lỗi, cột Material Name để trống.</summary>
    public string? NameError { get; init; }

    /// <summary>Các lựa chọn "Hiển thị N dòng".</summary>
    public static readonly int[] PageSizes = [10, 25, 50, 100];
}
