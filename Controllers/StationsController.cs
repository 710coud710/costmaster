using QES.Helpers;
using QES.Models;
using QES.Services;
using Microsoft.AspNetCore.Mvc;

namespace QES.Controllers;

/// Màn hình Danh sách công đoạn: danh sách trạm, thêm, sửa giá, tạm dừng / kích hoạt lại, lịch sử giá (modal).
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
            PriceHistory = await stations.GetPriceHistoryAsync(),
        });
    }

    // POST /Stations/Create — nút "Thêm công đoạn": mã, tên, giá. Công đoạn mới ở trạng thái hoạt động.
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(StationFormModel form, string? returnUrl)
        => RunAndBack(returnUrl, async () =>
            Success(L["Station.Created", (await stations.CreateAsync(form)).StationCode]));

    // POST /Stations/EditCost — menu "⋯" → Sửa giá: chỉ đổi giá (mã, tên giữ nguyên), lưu thành 1 dòng lịch sử giá.
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> EditCost(StationCostFormModel form, string? returnUrl)
        => RunAndBack(returnUrl, async () =>
        {
            var change = await stations.UpdateCostAsync(form);
            if (change.Changed) Success(L["Station.CostChanged", change.StationCode, Fmt.Time(change.AppliedFrom)]);
            else Info(L["Station.CostUnchanged", change.StationCode]);
        });

    // POST /Stations/SetActive — menu "⋯" → Tạm dừng (active=false) / Kích hoạt lại (active=true).
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> SetActive(int id, bool active, string? returnUrl)
        => RunAndBack(returnUrl, async () =>
            Success(L[active ? "Station.Resumed" : "Station.Paused", (await stations.SetActiveAsync(id, active)).StationCode]));

    /// Kiểm tra ModelState, chạy thao tác (tự ghi thông báo Success / Info), lỗi → Error (gộp các lỗi thành một thông báo),
    /// rồi quay lại trang đang xem (giữ sắp xếp / trang) nếu returnUrl hợp lệ.
    private async Task<IActionResult> RunAndBack(string? returnUrl, Func<Task> action)
    {
        if (!ModelState.IsValid)
        {
            var messages = ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? L["Product.InvalidInput"].Value : e.ErrorMessage)
                .Distinct();
            Error(string.Join(" ", messages));
        }
        else
        {
            try
            {
                await action();
            }
            catch (Exception ex) when (ex is NotFoundException or ConflictException or BadRequestException)
            {
                Error(ex.Message);
            }
        }
        return LocalOrNull(returnUrl) is { } url ? LocalRedirect(url) : RedirectToAction(nameof(Index));
    }
}
