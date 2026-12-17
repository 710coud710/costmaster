using costmaster.DTOs.Bom;
using costmaster.Exceptions;
using costmaster.Services;
using costmaster.Services.Interfaces;
using costmaster.ViewModels.Bom;
using costmaster.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Controllers;

/// <summary>Trang Chi tiết BOM (material_item kèm ItemNo / DWGNo), nút Tính và trang kết quả.</summary>
public class BomController(IBomService bomService) : AppController
{
    /// <summary>Số item tối đa mỗi lần Tính (một trang hiện tối đa 100 dòng).</summary>
    private const int MaxItems = 100;

    // GET /Bom?search=&page=&pageSize=&sortBy=&sortDir=
    public async Task<IActionResult> Index([FromQuery] BomQuery q)
    {
        var result = await bomService.GetListAsync(q);

        // Trang vượt quá số trang → về trang cuối.
        if (result.Items.Count == 0 && result.TotalCount > 0 && q.Page > result.TotalPages)
        {
            q.Page = result.TotalPages;
            result = await bomService.GetListAsync(q);
        }

        // Tên vật tư lấy từ store giá cho các dòng của trang đang xem; store lỗi thì danh sách vẫn hiện.
        var nameError = await bomService.FillMaterialNamesAsync(result.Items);

        return View(new BomIndexViewModel
        {
            Query = q,
            Rows = result.Items,
            State = ListState.From(q, result),
            NameError = nameError,
        });
    }

    // POST /Bom/Calculate — nút "Tính": tính riêng từng item đã chọn, lưu results_cost, sang trang kết quả.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Calculate(int[]? itemIds, string? returnUrl)
    {
        IActionResult Back() =>
            LocalOrNull(returnUrl) is { } url ? LocalRedirect(url) : RedirectToAction(nameof(Index));

        var ids = (itemIds ?? []).Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0)
        {
            Error("Vui lòng chọn ít nhất 1 dòng.");
            return Back();
        }
        if (ids.Length > MaxItems)
        {
            Error($"Mỗi lần chỉ tính tối đa {MaxItems} item.");
            return Back();
        }

        try
        {
            var done = await bomService.CalculateAsync(ids);
            Success($"Đã tính và lưu {done.ItemIds.Count} item.");
            if (done.Warnings.Count > 0)
                Info("Chưa lưu (thiếu chi phí, vẫn ở trang BOM): " + string.Join(" | ", done.Warnings));
            // Post / Redirect / Get: F5 trang kết quả chỉ đọc lại, không tính lại.
            return LocalRedirect(ResultUrl(done.ItemIds));
        }
        catch (BadRequestException ex)
        {
            Error(ex.Message);
        }
        catch (DbUpdateException)
        {
            // Hai lần Tính cùng lúc cho cùng item → vi phạm UNIQUE (item_id); transaction đã rollback.
            Error("Item vừa được tính ở thao tác khác, chưa lưu được kết quả. Xem ở Lịch sử tính hoặc tải lại trang BOM.");
        }
        return Back();
    }

    // GET /Bom/Result?itemIds=1&itemIds=2 — kết quả đã lưu của các item vừa tính.
    // from=history: mở từ trang Lịch sử tính → sidebar vẫn sáng mục "Lịch sử tính", lỗi thì quay về Lịch sử.
    public async Task<IActionResult> Result([FromQuery] int[]? itemIds, [FromQuery] string? from)
    {
        var fromHistory = string.Equals(from, "history", StringComparison.OrdinalIgnoreCase);
        var ids = (itemIds ?? []).Where(id => id > 0).Distinct().Take(MaxItems).ToArray();
        var data = ids.Length == 0 ? null : await bomService.GetResultAsync(ids);
        if (data is null || data.Rows.Count == 0)
        {
            Error("Không có kết quả tính cho các item đã chọn.");
            return fromHistory ? RedirectToAction("Index", "History") : RedirectToAction(nameof(Index));
        }
        if (fromHistory) ViewData["ActiveMenu"] = "History";
        return View(new BomResultViewModel { Stations = data.Stations, Rows = data.Rows });
    }

    // GET /Bom/Export?itemIds=1&itemIds=2 — tải bảng kết quả ra Excel (bang_tinh_gia_tkl_yyyyMMdd_HHmmss.xlsx).
    public async Task<IActionResult> Export([FromQuery] int[]? itemIds)
    {
        var ids = (itemIds ?? []).Where(id => id > 0).Distinct().Take(MaxItems).ToArray();
        var data = ids.Length == 0 ? null : await bomService.GetResultAsync(ids);
        if (data is null || data.Rows.Count == 0)
        {
            Error("Không có kết quả tính cho các item đã chọn.");
            return RedirectToAction("Index", "History");
        }
        var now = DateTime.UtcNow;
        return File(BomExcelExporter.Build(data, now),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            BomExcelExporter.FileName(now));
    }

    /// <summary>/Bom/Result?itemIds=1&amp;itemIds=2 (route values không tự tách mảng thành nhiều tham số).</summary>
    private string ResultUrl(IEnumerable<int> ids) =>
        Url.Action(nameof(Result)) + "?" + string.Join("&", ids.Select(id => $"itemIds={id}"));
}
