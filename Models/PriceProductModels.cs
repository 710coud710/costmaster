namespace costmaster.Models;

// Màn hình Price Product (/PriceProducts): tra cứu bảng giá từ store QES.dbo.getPriceProduct (chỉ đọc).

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

/// <summary>Trang tra cứu Price Product.</summary>
public class PriceProductIndexViewModel
{
    public PriceProductQuery Query { get; init; } = new();
    public List<PriceProductRowDto> Rows { get; init; } = [];
    public ListState State { get; init; } = null!;
    /// <summary>Các đơn vị tiền có trong store (cho ô lọc).</summary>
    public List<string> Currencies { get; init; } = [];
    /// <summary>Lỗi khi gọi store (null = gọi được).</summary>
    public string? LoadError { get; init; }

    /// <summary>Các lựa chọn "Hiển thị N dòng".</summary>
    public static readonly int[] PageSizes = [10, 25, 50, 100];
}
