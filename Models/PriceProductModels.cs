namespace QES.Models;

// Màn hình Price Product (/PriceProducts): tra cứu bảng giá từ store QES.dbo.getPriceProduct (chỉ đọc).

/// Một dòng trả về từ store QES.dbo.getPriceProduct (báo giá đã duyệt, PriorityOrder = 1). Tên property = tên cột.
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

/// Một dòng trang tra cứu Price Product.
public class PriceProductRowDto
{
    public PriceProductDto Quote { get; init; } = null!;
    /// SKU này có nhiều giá khác nhau trong store (trang BOM sẽ không tính Chi phí NVL cho vật tư này).
    public bool HasMultiplePrices { get; init; }
}

/// Tham số trang Price Product: search, currency, sortBy, sortDir, page, pageSize (mặc định 25).
public class PriceProductQuery : QueryParams
{
    public override int DefaultPageSize => 25;
    public string? Currency { get; set; }
}

/// Trang tra cứu Price Product.
public class PriceProductIndexViewModel
{
    public PriceProductQuery Query { get; init; } = new();
    public List<PriceProductRowDto> Rows { get; init; } = [];
    public ListState State { get; init; } = null!;
    /// Các đơn vị tiền có trong store (cho ô lọc).
    public List<string> Currencies { get; init; } = [];
    /// Lỗi khi gọi store (null = gọi được).
    public string? LoadError { get; init; }

    /// Các lựa chọn "Hiển thị N dòng".
    public static readonly int[] PageSizes = [10, 25, 50, 100];
}
