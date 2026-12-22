namespace costmaster.Models;

// Màn hình BOM (/Bom): danh sách vật tư, nút Tính, trang kết quả (/Bom/Result), xuất Excel.

/// <summary>Tham số trang BOM: search, sortBy, sortDir, page, pageSize (mặc định 10 dòng / trang).</summary>
public class BomQuery : QueryParams
{
    public override int DefaultPageSize => 10;
}

/// <summary>
/// Một dòng trang Chi tiết BOM = một bản ghi material_item; item chỉ được JOIN vào để hiện ItemNo / DWGNo.
/// Item có nhiều vật tư → nhiều dòng (cùng ItemId).
/// </summary>
public class BomRowDto
{
    public int ItemId { get; set; }
    public string ItemNo { get; set; } = null!;
    public string? DwgNo { get; set; }
    /// <summary>Id của material_item.</summary>
    public int MaterialItemId { get; set; }
    /// <summary>material_item.material_no (cột "Material Item").</summary>
    public string MaterialNo { get; set; } = null!;
    /// <summary>
    /// Tên vật tư (cột "Material Name"): ProductName trong store getPriceProduct, khớp SKU = material_no.
    /// Không lưu trong DB, điền sau khi phân trang (<c>BomService.FillMaterialNamesAsync</c>).
    /// null = SKU không có trong bảng giá; "" = có SKU nhưng store không ghi tên.
    /// </summary>
    public string? MaterialName { get; set; }
    /// <summary>material_item.weight (cột "Khối lượng phôi").</summary>
    public decimal? Weight { get; set; }
    /// <summary>material_item.bom (cột "BOM").</summary>
    public decimal? Bom { get; set; }
}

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

/// <summary>Kết quả nút Tính: Id các item đã lưu + cảnh báo (item thiếu chi phí nên không lưu, kèm lý do).</summary>
public record BomCalcOutcome(List<int> ItemIds, List<string> Warnings);

/// <summary>Một cột trạm trên trang kết quả (Metal002, Metal003...) kèm giá công đoạn (VND/phút, null = chưa có giá).</summary>
public record StationColumnDto(int Id, string Code, string Name, decimal? Cost);

/// <summary>Một dòng trang kết quả tính: item + results_cost + thời gian (phút) tại từng trạm.</summary>
public class BomResultRowDto
{
    public int ItemId { get; set; }
    public string ItemNo { get; set; } = null!;
    public string? DwgNo { get; set; }
    public decimal? MaterialCost { get; set; }
    public decimal? LaborCost { get; set; }
    public decimal? ProcessCost { get; set; }
    /// <summary>Tổng 3 chi phí NVL + nhân công + công đoạn (chưa làm tròn trăm đồng); thiếu một trong 3 → null.</summary>
    public decimal? CostSum => MaterialCost + LaborCost + ProcessCost;
    /// <summary>Thời điểm tính (create_at), UTC.</summary>
    public DateTime CalculatedAt { get; set; }
    /// <summary>Người tính (create_by).</summary>
    public string CalculatedBy { get; set; } = null!;
    /// <summary>Cấu hình (giá nhân công, tỉ giá, % USD) có hiệu lực lúc tính (system_config tại create_at).</summary>
    public PricingConfig Config { get; set; } = null!;
    /// <summary>station Id → time (phút) trong wo_config. Trạm item không đi qua thì không có khóa (hiển thị 0).</summary>
    public Dictionary<int, decimal> Times { get; set; } = [];
    /// <summary>Σ time các trạm của item (phút).</summary>
    public decimal TotalTime => Times.Values.Sum();
}

/// <summary>Trang kết quả tính (GET /Bom/Result?itemIds=...), cũng là dữ liệu xuất Excel.</summary>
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
    /// Giá trị cấu hình cho header (đơn giá nhân công, tỉ giá, % USD) của các item đang xem. Mở từ Lịch sử có thể gồm item
    /// tính trước / sau một lần đổi cấu hình → liệt kê các giá trị theo thứ tự thời điểm tính, ngăn bằng " / " (vd. "26,266 / 26,500").
    /// Giá từng dòng vẫn tính theo cấu hình riêng của item (<see cref="BomResultRowDto.Config"/>).
    /// </summary>
    public static string ConfigText(IEnumerable<BomResultRowDto> rows, Func<PricingConfig, decimal> value, Func<decimal, string> format) =>
        string.Join(" / ", rows.OrderBy(r => r.CalculatedAt).Select(r => value(r.Config)).Distinct().Select(format));

    /// <summary>Các item đang xem được tính với cấu hình khác nhau (header ghi nhiều giá trị).</summary>
    public static bool MixedConfig(IEnumerable<BomResultRowDto> rows) => rows.Select(r => r.Config).Distinct().Count() > 1;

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
