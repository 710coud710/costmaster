using System.Text.Json;

namespace QES.Models;

// Màn hình BOM (/Bom): danh sách vật tư, nút Tính, trang kết quả (/Bom/Result), xuất Excel.

/// Tham số trang BOM: search, sortBy, sortDir, page, pageSize (mặc định 10 dòng / trang).
public class BomQuery : QueryParams
{
    public override int DefaultPageSize => 10;
}

/// 
/// Một dòng trang Chi tiết BOM = một bản ghi material_item; item chỉ được JOIN vào để hiện ItemNo / DWGNo.
/// Item có nhiều vật tư → nhiều dòng (cùng ItemId).
/// 
public class BomRowDto
{
    public int ItemId { get; set; }
    public string ItemNo { get; set; } = null!;
    /// Phiên bản của item (hiện "ItemNo (R2)" từ phiên bản 2).
    public int Revision { get; set; }
    public string? DwgNo { get; set; }
    /// Id của material_item.
    public int MaterialItemId { get; set; }
    /// material_item.material_no (cột "Material Item").
    public string MaterialNo { get; set; } = null!;
    /// 
    /// Tên vật tư (cột "Material Name"): ProductName trong store getPriceProduct, khớp SKU = material_no.
    /// Không lưu trong DB, điền sau khi phân trang (<c>BomService.FillMaterialNamesAsync</c>).
    /// null = SKU không có trong bảng giá; "" = có SKU nhưng store không ghi tên.
    /// 
    public string? MaterialName { get; set; }
    /// material_item.weight (cột "Khối lượng phôi").
    public decimal? Weight { get; set; }
    /// material_item.bom (cột "BOM").
    public decimal? Bom { get; set; }
}

/// Trang Chi tiết BOM.
public class BomIndexViewModel
{
    public BomQuery Query { get; init; } = new();
    public List<BomRowDto> Rows { get; init; } = [];
    public ListState State { get; init; } = null!;
    /// Không đọc được store getPriceProduct → thông báo lỗi, cột Material Name để trống.
    public string? NameError { get; init; }

    /// Các lựa chọn "Hiển thị N dòng".
    public static readonly int[] PageSizes = [10, 25, 50, 100];
}

/// Kết quả nút Tính: Id các item đã lưu + cảnh báo (item thiếu chi phí nên không lưu, kèm lý do).
public record BomCalcOutcome(List<int> ItemIds, List<string> Warnings);

///
/// Dữ liệu dùng để tính một item, chụp lại lúc bấm Tính (results_cost.calc_data, JSON camelCase):
/// cấu hình (giá nhân công, tỉ giá USD, % cộng thêm), mọi trạm (mã, tên, giá công đoạn, thời gian của item),
/// các vật tư (SKU, BOM, đơn giá). Trang kết quả / Excel đọc lại từ đây, nên sau này đổi giá công đoạn, cấu hình,
/// thời gian (wo_config) hay bảng giá thì kết quả đã tính vẫn hiện như lúc tính.
///
public record BomCalcSnapshot(PricingConfig Config, List<BomCalcStation> Stations, List<BomCalcMaterial> Materials)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static BomCalcSnapshot FromJson(string json) => JsonSerializer.Deserialize<BomCalcSnapshot>(json, Json)!;
}

/// Một trạm lúc tính: giá công đoạn (VND / phút, null = chưa có giá), thời gian của item tại trạm (phút, 0 = không qua).
public record BomCalcStation(int Id, string Code, string Name, decimal? Cost, decimal Time);

/// Một vật tư lúc tính: SKU (material_no), BOM, đơn giá VND (getPriceProduct), thành tiền = Price × Bom (chưa làm tròn).
public record BomCalcMaterial(string MaterialNo, decimal Bom, decimal Price, decimal Cost);

/// Một cột trạm của một bảng giá (Metal002, Metal003...): giá công đoạn lúc tính (VND / phút, null = chưa có giá).
public record StationColumnDto(int Id, string Code, string Name, decimal? Cost);

/// Một dòng trang kết quả tính: item + results_cost + thời gian (phút) tại từng trạm.
public class BomResultRowDto
{
    public int ItemId { get; set; }
    public string ItemNo { get; set; } = null!;
    /// Phiên bản của item (hiện "ItemNo (R2)" từ phiên bản 2).
    public int Revision { get; set; }
    public string? DwgNo { get; set; }
    public decimal? MaterialCost { get; set; }
    public decimal? LaborCost { get; set; }
    public decimal? ProcessCost { get; set; }
    /// Tổng 3 chi phí NVL + nhân công + công đoạn (chưa làm tròn trăm đồng); thiếu một trong 3 → null.
    public decimal? CostSum => MaterialCost + LaborCost + ProcessCost;
    /// Thời điểm tính (create_at), UTC.
    public DateTime CalculatedAt { get; set; }
    /// Người tính (create_by).
    public string CalculatedBy { get; set; } = null!;
    /// Cấu hình (giá nhân công, tỉ giá, % USD) lúc tính (calc_data), = cấu hình của bảng giá chứa item.
    public PricingConfig Config { get; set; } = null!;
    /// station Id → time (phút) lúc tính (calc_data). Trạm item không đi qua thì không có khóa (hiển thị 0).
    public Dictionary<int, decimal> Times { get; set; } = [];
    /// Σ time các trạm của item (phút).
    public decimal TotalTime => Times.Values.Sum();
}

///
/// Các item tính với cùng một bảng giá: cùng cấu hình (giá nhân công, tỉ giá, % USD) và cùng mã, tên, giá của mọi trạm
/// lúc tính (results_cost.calc_data). Mỗi bảng giá là một bảng trên trang kết quả và một sheet Excel, header ghi đúng giá của nhóm.
///
public class BomPriceGroup
{
    /// Số thứ tự (#1, #2...) theo thời điểm tính sớm nhất của nhóm.
    public int No { get; init; }
    public PricingConfig Config { get; init; } = null!;
    /// Cột trạm, sắp theo mã, kèm giá lúc tính.
    public List<StationColumnDto> Stations { get; init; } = [];
    /// Item của nhóm, theo thứ tự itemIds.
    public List<BomResultRowDto> Rows { get; init; } = [];
    /// Khác bảng giá liền trước (#No - 1) ở đâu, đã dịch (vd. "Metal005: 6,598.58 → 7,000.00"). Nhóm đầu: rỗng.
    public List<string> Changes { get; init; } = [];
}

/// Trang kết quả tính (GET /Bom/Result?itemIds=...), cũng là dữ liệu xuất Excel.
public class BomResultViewModel
{
    /// Các bảng giá, theo thời điểm tính sớm nhất. Thường chỉ 1.
    public List<BomPriceGroup> Groups { get; init; } = [];

    /// Mọi item đang xem: theo bảng giá, trong mỗi bảng giá theo thứ tự itemIds.
    public List<BomResultRowDto> Rows => Groups.SelectMany(g => g.Rows).ToList();

    /// Các item được tính với nhiều bảng giá khác nhau → trang / Excel tách thành nhiều bảng.
    public bool Mixed => Groups.Count > 1;

    ///
    /// Giá gốc = ROUND(NVL + nhân công + công đoạn, -2), như Excel =ROUND(SUM($K:$M),-2). Thiếu một chi phí → null.
    ///
    public static decimal? BasePriceOf(decimal? costSum) =>
        costSum is { } s ? PriceTier.RoundHundred(s) : null;

    /// 
    /// Các cột "Đơn giá sản xuất tại ADV (VND)" theo số lượng: Đơn giá = ROUND(Giá gốc × Percent / 100, -2).
    /// Đổi tỷ lệ chỉ cần sửa danh sách này.
    /// 
    public static readonly IReadOnlyList<PriceTier> PriceTiers =
    [
        new(1, 100m),
        new(2, 97.5m),
        new(5, 97.5m),
        new(10, 95m),
        new(20, 95m),
    ];
}

/// Một cột đơn giá: số lượng (PCS) và tỷ lệ % so với giá gốc.
public record PriceTier(int Quantity, decimal Percent)
{
    /// 
    /// Đơn giá = ROUND(Giá gốc × Percent / 100, -2), Giá gốc đã làm tròn trăm đồng (<see cref="BomResultViewModel.BasePriceOf"/>).
    /// Giống Excel =ROUND($I$8*$F2718,-2). Giá gốc trống → trống.
    /// 
    public decimal? PriceOf(decimal? basePrice) =>
        basePrice is { } p ? RoundHundred(p * Percent / 100m) : null;

    /// Làm tròn đến trăm đồng như ROUND(x, -2) của Excel, 50 làm tròn lên: 271,350 → 271,400; 271,349 → 271,300.
    public static decimal RoundHundred(decimal v) => Math.Round(v / 100m, 0, MidpointRounding.AwayFromZero) * 100m;
}
