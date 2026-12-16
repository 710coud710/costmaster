using costmaster.DTOs.Stations;
using costmaster.Exceptions;
using costmaster.Services.Interfaces;
using costmaster.ViewModels.Shared;
using costmaster.ViewModels.Stations;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

public class StationsController(IStationService stations) : AppController
{
    // GET /Stations?search=&isActive=&page=&sortBy=&sortDir=
    public async Task<IActionResult> Index([FromQuery] StationQuery q)
    {
        var result = await stations.GetListAsync(q);

        // Trang vượt quá số trang (vd. sau khi xóa dòng cuối) → về trang cuối.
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

    // returnUrl: danh sách đang xem (search / lọc / sắp xếp / trang) để quay lại sau khi lưu hoặc Hủy.
    public IActionResult Create(string? returnUrl)
    {
        ViewData["ReturnUrl"] = LocalOrNull(returnUrl);
        return View(new StationFormViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StationFormViewModel vm, string? returnUrl)
    {
        ViewData["ReturnUrl"] = LocalOrNull(returnUrl);
        if (!ModelState.IsValid) return View(vm);
        try
        {
            var created = await stations.CreateAsync(vm.ToRequest());
            Success($"Đã thêm trạm '{created.StationCode}'.");
            return BackToList(returnUrl);
        }
        catch (ConflictException ex)
        {
            ModelState.AddModelError(nameof(vm.StationCode), ex.Message);
            return View(vm);
        }
    }

    public async Task<IActionResult> Edit(int id, string? returnUrl)
    {
        try
        {
            ViewData["Id"] = id;
            ViewData["ReturnUrl"] = LocalOrNull(returnUrl);
            return View(StationFormViewModel.From(await stations.GetByIdAsync(id)));
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, StationFormViewModel vm, string? returnUrl)
    {
        ViewData["Id"] = id;
        ViewData["ReturnUrl"] = LocalOrNull(returnUrl);
        if (!ModelState.IsValid) return View(vm);
        try
        {
            var updated = await stations.UpdateAsync(id, vm.ToRequest());
            Success($"Đã cập nhật trạm '{updated.StationCode}'.");
            return BackToList(returnUrl);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ConflictException ex)
        {
            ModelState.AddModelError(nameof(vm.StationCode), ex.Message);
            return View(vm);
        }
    }

    // POST /Stations/ToggleActive/{id}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id, string? returnUrl)
    {
        try
        {
            var current = await stations.GetByIdAsync(id);
            var updated = await stations.SetActiveAsync(id, !current.IsActive);
            Success(updated.IsActive
                ? $"Đã bật trạm '{updated.StationCode}'."
                : $"Đã tắt trạm '{updated.StationCode}'.");
        }
        catch (NotFoundException ex)
        {
            Error(ex.Message);
        }
        return BackToList(returnUrl);
    }

    // POST /Stations/Delete/{id}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? returnUrl)
    {
        try
        {
            var station = await stations.GetByIdAsync(id);
            await stations.DeleteAsync(id);
            Success($"Đã xóa trạm '{station.StationCode}'.");
        }
        catch (Exception ex) when (ex is NotFoundException or ConflictException)
        {
            // Service báo lỗi khi trạm còn công đoạn và đã gợi ý dùng Tắt thay vì xóa.
            Error(ex.Message);
        }
        return BackToList(returnUrl);
    }

    /// <summary>Quay lại danh sách đang xem (giữ search / lọc / trang) nếu returnUrl hợp lệ.</summary>
    private IActionResult BackToList(string? returnUrl) =>
        LocalOrNull(returnUrl) is { } url ? LocalRedirect(url) : RedirectToAction(nameof(Index));

    /// <summary>Chỉ nhận URL nội bộ (chống open redirect / link javascript:), còn lại → null.</summary>
    private string? LocalOrNull(string? url) => !string.IsNullOrEmpty(url) && Url.IsLocalUrl(url) ? url : null;
}
