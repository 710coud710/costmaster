using costmaster.DTOs.Bom;

namespace costmaster.ViewModels.Bom;

/// <summary>Trang kết quả tính (GET /Bom/Result?itemIds=...).</summary>
public class BomResultViewModel
{
    /// <summary>Cột trạm (Metal002...), sắp theo station_code.</summary>
    public List<StationColumnDto> Stations { get; init; } = [];
    public List<BomResultRowDto> Rows { get; init; } = [];

    /// <summary>
    /// Các cột "Đơn giá sản xuất tại ADV (VND)" theo số lượng: Đơn giá = Đơn giá 1PCS × Percent / 100.
    /// Đơn giá 1PCS (100%) = Chi phí NVL + nhân công + công đoạn. Đổi tỷ lệ chỉ cần sửa danh sách này.
    /// </summary>
    public static readonly IReadOnlyList<PriceTier> PriceTiers =
    [
        new(1, 100m),
        new(2, 97.5m),
        new(5, 97.5m),
        new(10, 95m),
        new(20, 95.5m),
    ];
}

/// <summary>Một cột đơn giá: số lượng (PCS) và tỷ lệ % so với đơn giá 1PCS.</summary>
public record PriceTier(int Quantity, decimal Percent)
{
    /// <summary>Đơn giá theo tỷ lệ; đơn giá 1PCS trống → trống.</summary>
    public decimal? PriceOf(decimal? unitPrice1Pcs) =>
        unitPrice1Pcs is { } p ? Math.Round(p * Percent / 100m, 2, MidpointRounding.AwayFromZero) : null;
}
