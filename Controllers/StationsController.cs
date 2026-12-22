using costmaster.Models;
using costmaster.Services;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Màn hình Danh sách công đoạn: danh sách trạm + sửa giá công đoạn.</summary>
public class StationsController(StationService stations) : AppController
{
    // GET /Stations?search=&isActive=&page=&sortBy=&sortDir=
    public async Task<IActionResult> Index([FromQuery] StationQuery q)
    {
        var result = await stations.GetListAsync(q);

        // Trang vượt quá số trang → về trang cuối.
        if (result.Items.Count == 0 && result.TotalCount > 0 && q.Page > result.TotalPages)
        {
            q.Page = result.TotalPages;
            result = await stations.GetListAsync(q);
        }

        return View(new StationIndexViewModel
        {
            Query = q,
            Items = result.Items,
            State = ListState.From(q, result, new { isActive = q.IsActive }),
        });
    }

    // POST /Stations/EditCost — modal "Sửa" trên danh sách: chỉ sửa giá công đoạn (VND/phút); để trống = chưa có giá.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCost(int id, decimal? stationCost, string? returnUrl)
    {
        if (!ModelState.IsValid || stationCost is < 0 or > 999999999999m)
        {
            Error(L["Validation.NonNegative", L["Field.StationCost"].Value]);
            return BackToList(returnUrl);
        }
        try
        {
            var updated = await stations.SetCostAsync(id, stationCost);
            Success(L["Station.CostUpdated", updated.StationCode]);
        }
        catch (NotFoundException ex)
        {
            Error(ex.Message);
        }
        return BackToList(returnUrl);
    }

    /// <summary>Quay lại danh sách đang xem (giữ search / lọc / trang) nếu returnUrl hợp lệ.</summary>
    private IActionResult BackToList(string? returnUrl) =>
        LocalOrNull(returnUrl) is { } url ? LocalRedirect(url) : RedirectToAction(nameof(Index));
}
