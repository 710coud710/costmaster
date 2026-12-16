using costmaster.DTOs.PriceProducts;
using costmaster.ViewModels.Shared;

namespace costmaster.ViewModels.PriceProducts;

/// <summary>Trang tra cứu Price Product (store getPriceProduct).</summary>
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
