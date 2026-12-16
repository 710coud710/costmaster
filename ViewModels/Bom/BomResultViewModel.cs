using costmaster.DTOs.Bom;

namespace costmaster.ViewModels.Bom;

/// <summary>Trang kết quả tính (GET /Bom/Result?itemIds=...).</summary>
public class BomResultViewModel
{
    /// <summary>Cột trạm (Metal002...), sắp theo station_code.</summary>
    public List<StationColumnDto> Stations { get; init; } = [];
    public List<BomResultRowDto> Rows { get; init; } = [];

    /// <summary>Các cột "Đơn giá sản xuất tại ADV (VND)" theo số lượng (công thức bổ sung sau).</summary>
    public static readonly int[] PriceQuantities = [1, 2, 5, 10, 20];
}
