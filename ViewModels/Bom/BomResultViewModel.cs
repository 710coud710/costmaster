using costmaster.DTOs.Bom;

namespace costmaster.ViewModels.Bom;

/// <summary>Trang kết quả tính (GET /Bom/Result?itemIds=...).</summary>
public class BomResultViewModel
{
    /// <summary>Cột trạm (Metal002...), sắp theo station_code.</summary>
    public List<StationColumnDto> Stations { get; init; } = [];
    public List<BomResultRowDto> Rows { get; init; } = [];

    /// <summary>
    /// Các cột "Đơn giá sản xuất tại ADV (VND)" theo số lượng: Đơn giá = Đơn giá 1PCS × Percent / 100, làm tròn theo trăm đồng.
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
    /// <summary>
    /// Đơn giá theo tỷ lệ, làm tròn theo trăm đồng: lấy đơn giá 1PCS đã làm tròn × Percent / 100 rồi làm tròn lại
    /// (như Excel: ROUND(ô 1PCS × %, -2) với ô 1PCS = ROUND(tổng 3 chi phí, -2)). Đơn giá 1PCS trống → trống.
    /// </summary>
    public decimal? PriceOf(decimal? unitPrice1Pcs) =>
        unitPrice1Pcs is { } p ? RoundHundred(RoundHundred(p) * Percent / 100m) : null;

    /// <summary>Làm tròn đến trăm đồng như ROUND(x, -2) của Excel, 50 làm tròn lên: 271,350 → 271,400; 271,349 → 271,300.</summary>
    public static decimal RoundHundred(decimal v) => Math.Round(v / 100m, 0, MidpointRounding.AwayFromZero) * 100m;
}
