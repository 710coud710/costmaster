using costmaster.DTOs.Common;
using costmaster.DTOs.Config;

namespace costmaster.DTOs.Bom;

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
    /// Không lưu trong DB, điền sau khi phân trang (<c>IBomService.FillMaterialNamesAsync</c>).
    /// null = SKU không có trong bảng giá; "" = có SKU nhưng store không ghi tên.
    /// </summary>
    public string? MaterialName { get; set; }
    /// <summary>material_item.weight (cột "Khối lượng phôi").</summary>
    public decimal? Weight { get; set; }
    /// <summary>material_item.bom (cột "BOM").</summary>
    public decimal? Bom { get; set; }
}

/// <summary>Tham số trang BOM: search, sortBy, sortDir, page, pageSize (mặc định 10 dòng / trang).</summary>
public class BomQuery : QueryParams
{
    public override int DefaultPageSize => 10;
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

/// <summary>Dữ liệu trang kết quả tính.</summary>
public class BomResultDto
{
    /// <summary>Tất cả trạm, sắp theo station_code.</summary>
    public List<StationColumnDto> Stations { get; set; } = [];
    public List<BomResultRowDto> Rows { get; set; } = [];
}
