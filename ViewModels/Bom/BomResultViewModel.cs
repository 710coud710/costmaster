using costmaster.DTOs.Bom;

namespace costmaster.ViewModels.Bom;

/// <summary>Trang kết quả tính (GET /Bom/Result?itemIds=...).</summary>
public class BomResultViewModel
{
    /// <summary>Cột trạm (Metal002...), sắp theo station_code.</summary>
    public List<StationColumnDto> Stations { get; init; } = [];
    public List<BomResultRowDto> Rows { get; init; } = [];

    /// <summary>
    /// Giá gốc = ROUND(NVL + nhân công + công đoạn, -2), như Excel =ROUND(SUM($K:$M),-2). Thiếu một chi phí → null.
    /// </summary>
    public static decimal? BasePriceOf(decimal? costSum) =>
        costSum is { } s ? PriceTier.RoundHundred(s) : null;

    /// <summary>
    /// Quy đổi đơn giá sang USD (tab / sheet "Tỉ giá"): ROUND(VND / <see cref="Services.BomService.UsdExchangeRate"/>
    /// × <see cref="Services.BomService.UsdMarkup"/>, 2), như Excel =ROUND(E/$H$1*1.05,2). VND trống → trống.
    /// </summary>
    public static decimal? UsdOf(decimal? vnd) =>
        vnd is { } v
            ? Math.Round(v / Services.BomService.UsdExchangeRate * Services.BomService.UsdMarkup, 2, MidpointRounding.AwayFromZero)
            : null;

    /// <summary>
    /// Các cột "Đơn giá sản xuất tại ADV (VND)" theo số lượng: Đơn giá = ROUND(Giá gốc × Percent / 100, -2).
    /// Đổi tỷ lệ chỉ cần sửa danh sách này.
    /// </summary>
    public static readonly IReadOnlyList<PriceTier> PriceTiers =
    [
        new(1, 100m),
        new(2, 97.5m),
        new(5, 97.5m),
        new(10, 95m),
        new(20, 95m),
    ];
}

/// <summary>Một cột đơn giá: số lượng (PCS) và tỷ lệ % so với giá gốc.</summary>
public record PriceTier(int Quantity, decimal Percent)
{
    /// <summary>
    /// Đơn giá = ROUND(Giá gốc × Percent / 100, -2), Giá gốc đã làm tròn trăm đồng (<see cref="BomResultViewModel.BasePriceOf"/>).
    /// Giống Excel =ROUND($I$8*$F2718,-2). Giá gốc trống → trống.
    /// </summary>
    public decimal? PriceOf(decimal? basePrice) =>
        basePrice is { } p ? RoundHundred(p * Percent / 100m) : null;

    /// <summary>Làm tròn đến trăm đồng như ROUND(x, -2) của Excel, 50 làm tròn lên: 271,350 → 271,400; 271,349 → 271,300.</summary>
    public static decimal RoundHundred(decimal v) => Math.Round(v / 100m, 0, MidpointRounding.AwayFromZero) * 100m;
}
