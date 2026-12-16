using costmaster.DTOs.Common;
using costmaster.DTOs.PriceProducts;

namespace costmaster.Services.Interfaces;

public interface IPriceProductService
{
    /// <summary>
    /// Toàn bộ bảng giá: gọi thẳng store QES.dbo.getPriceProduct (không tham số).
    /// Không gọi được store → BadRequestException (thông điệp kèm lỗi SQL).
    /// </summary>
    Task<List<PriceProductDto>> GetAllAsync();

    /// <summary>Trang tra cứu: gọi store rồi lọc / sắp xếp / phân trang trong bộ nhớ.</summary>
    Task<(PagedResult<PriceProductRowDto> Page, List<string> Currencies)> GetListAsync(PriceProductQuery q);
}
