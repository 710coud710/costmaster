using System.Globalization;
using costmaster.Models;
using costmaster.Services;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Màn hình Lịch sử tính: tra cứu các item đã tính (results_cost), mở lại bảng kết quả.</summary>
public class HistoryController(HistoryService history) : AppController
{
    // GET /History?search=&from=&to=&page=&pageSize=&sortBy=&sortDir=
    public async Task<IActionResult> Index([FromQuery] HistoryQuery q)
    {
        var page = await history.GetListAsync(q);

        // Trang vượt quá số trang → về trang cuối.
        if (page.Items.Count == 0 && page.TotalCount > 0 && q.Page > page.TotalPages)
        {
            q.Page = page.TotalPages;
            page = await history.GetListAsync(q);
        }

        return View(new HistoryIndexViewModel
        {
            Query = q,
            Rows = page.Items,
            State = ListState.From(q, page, new
            {
                from = q.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                to = q.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            }),
        });
    }
}
