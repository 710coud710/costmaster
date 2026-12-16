using costmaster.DTOs.Common;
using costmaster.DTOs.PriceProducts;
using costmaster.Exceptions;
using costmaster.Services.Interfaces;
using costmaster.ViewModels.PriceProducts;
using costmaster.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Master data Price Product: tra cứu bảng giá, gọi thẳng store QES.dbo.getPriceProduct (chỉ đọc).</summary>
public class PriceProductsController(IPriceProductService priceProducts) : AppController
{
    // GET /PriceProducts?search=&currency=&page=&pageSize=&sortBy=&sortDir=
    public async Task<IActionResult> Index([FromQuery] PriceProductQuery q)
    {
        try
        {
            var (page, currencies) = await priceProducts.GetListAsync(q);

            // Trang vượt quá số trang → về trang cuối.
            if (page.Items.Count == 0 && page.TotalCount > 0 && q.Page > page.TotalPages)
            {
                q.Page = page.TotalPages;
                (page, currencies) = await priceProducts.GetListAsync(q);
            }

            return View(new PriceProductIndexViewModel
            {
                Query = q, Rows = page.Items, Currencies = currencies,
                State = ListState.From(q, page, new { currency = q.Currency }),
            });
        }
        catch (BadRequestException ex)
        {
            var empty = new PagedResult<PriceProductRowDto> { Page = 1, PageSize = q.PageSize };
            return View(new PriceProductIndexViewModel { Query = q, State = ListState.From(q, empty), LoadError = ex.Message });
        }
    }
}
