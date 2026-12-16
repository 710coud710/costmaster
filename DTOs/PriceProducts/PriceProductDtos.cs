using costmaster.DTOs.Common;

namespace costmaster.DTOs.PriceProducts;

/// <summary>Một dòng trả về từ store QES.dbo.getPriceProduct (báo giá đã duyệt, PriorityOrder = 1). Tên property = tên cột.</summary>
public class PriceProductDto
{
    public string? SKU { get; set; }
    public string? TaxRate { get; set; }
    public string? Currency { get; set; }
    public int? PriorityOrder { get; set; }
    public decimal? Lot { get; set; }
    public decimal? Price { get; set; }
    public string? ProductName { get; set; }
}

/// <summary>Một dòng trang tra cứu Price Product.</summary>
public class PriceProductRowDto
{
    public PriceProductDto Quote { get; init; } = null!;
    /// <summary>SKU này có nhiều giá khác nhau trong store (trang BOM sẽ không tính Chi phí NVL cho vật tư này).</summary>
    public bool HasMultiplePrices { get; init; }
}

/// <summary>Tham số trang Price Product: search, currency, sortBy, sortDir, page, pageSize (mặc định 25).</summary>
public class PriceProductQuery : QueryParams
{
    public override int DefaultPageSize => 25;
    public string? Currency { get; set; }
}
