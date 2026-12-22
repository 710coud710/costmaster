using costmaster.Data;
using costmaster.Helpers;
using costmaster.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

/// <summary>Màn hình Price Product: bảng giá vật tư (chỉ đọc) lấy trực tiếp từ store QES.dbo.getPriceProduct.</summary>
public class PriceProductService(AppDbContext db, IStringLocalizer<SharedResource> L)
{
    /// <summary>
    /// Toàn bộ bảng giá: gọi thẳng store QES.dbo.getPriceProduct (không tham số). Dùng chung với BomService (Tính, tên vật tư).
    /// Không gọi được store → BadRequestException (thông điệp kèm lỗi SQL).
    /// </summary>
    public async Task<List<PriceProductDto>> GetAllAsync()
    {
        try
        {
            return await db.Database.SqlQueryRaw<PriceProductDto>("EXEC dbo.getPriceProduct").ToListAsync();
        }
        catch (SqlException ex)
        {
            throw new BadRequestException(L["PriceProduct.FetchFailed", ex.Message.TrimEnd('.')].Value);
        }
    }

    public async Task<(PagedResult<PriceProductRowDto> Page, List<string> Currencies)> GetListAsync(PriceProductQuery q)
    {
        var all = await GetAllAsync();

        // SKU có nhiều giá khác nhau (tính trên toàn bộ store, không phụ thuộc bộ lọc).
        var multi = all.Where(r => !string.IsNullOrWhiteSpace(r.SKU))
            .GroupBy(r => r.SKU!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(r => r.Price).Distinct().Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var currencies = all.Select(r => r.Currency?.Trim() ?? "").Where(c => c != "")
            .Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList();

        IEnumerable<PriceProductDto> rows = all;
        if (!string.IsNullOrWhiteSpace(q.Currency))
            rows = rows.Where(r => string.Equals(r.Currency?.Trim(), q.Currency.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            rows = rows.Where(r => (r.SKU?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.ProductName?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var sorted = q.SortKey switch
        {
            "productname" => Order(rows, r => r.ProductName, q.Desc),
            "price" => Order(rows, r => r.Price, q.Desc),
            "currency" => Order(rows, r => r.Currency, q.Desc),
            "taxrate" => Order(rows, r => r.TaxRate, q.Desc),
            "lot" => Order(rows, r => r.Lot, q.Desc),
            _ => Order(rows, r => r.SKU, q.Desc),
        };
        // Thứ tự phụ cố định để phân trang ổn định.
        var page = sorted.ThenBy(r => r.SKU, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Price)
            .Select(r => new PriceProductRowDto { Quote = r, HasMultiplePrices = r.SKU is not null && multi.Contains(r.SKU.Trim()) })
            .ToPaged(q);
        return (page, currencies);
    }

    private static IOrderedEnumerable<PriceProductDto> Order<TKey>(IEnumerable<PriceProductDto> rows, Func<PriceProductDto, TKey> key, bool desc)
        => desc ? rows.OrderByDescending(key) : rows.OrderBy(key);
}
