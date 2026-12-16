using costmaster.DTOs.Bom;
using costmaster.Exceptions;
using costmaster.Services.Interfaces;
using costmaster.ViewModels.Bom;
using costmaster.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Controllers;

/// <summary>Trang Chi tiết BOM (material_item kèm ItemNo / DWGNo), nút Tính và trang kết quả.</summary>
public class BomController(IBomService bomService) : AppController
{
    private const string CalcOptionKey = "BomCalcOption";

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

        return View(new BomIndexViewModel
        {
            Query = q,
            Rows = result.Items,
            State = ListState.From(q, result),
            CalcOption = TempData[CalcOptionKey] as string,
        });
    }

    // POST /Bom/Calculate — nút "Tính": tính riêng từng item đã chọn, lưu results_cost, sang trang kết quả.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Calculate(string? option, int[]? itemIds, string? returnUrl)
    {
        IActionResult Back() =>
            LocalOrNull(returnUrl) is { } url ? LocalRedirect(url) : RedirectToAction(nameof(Index));

        if (BomCalcOptions.LabelOf(option) is null)
        {
            Error("Vui lòng chọn một lựa chọn trước khi bấm Tính.");
            return Back();
        }
        TempData[CalcOptionKey] = option; // giữ lựa chọn trên ô select khi quay lại trang BOM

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
            Success($"Đã tính {done.ItemIds.Count} item.");
            if (done.Warnings.Count > 0)
                Info("Chưa tính được Chi phí NVL (để trống) cho: " + string.Join(" | ", done.Warnings));
            // Post / Redirect / Get: F5 trang kết quả chỉ đọc lại, không tính lại.
            return LocalRedirect(ResultUrl(done.ItemIds));
        }
        catch (BadRequestException ex)
        {
            Error(ex.Message);
        }
        catch (DbUpdateException)
        {
            // Hai lần Tính cùng lúc cho cùng item mới → vi phạm UNIQUE (item_id); transaction đã rollback.
            Error("Dữ liệu vừa bị thay đổi bởi thao tác khác, chưa lưu được kết quả. Vui lòng bấm Tính lại.");
        }
        return Back();
    }

    // GET /Bom/Result?itemIds=1&itemIds=2 — kết quả đã lưu của các item vừa tính.
    public async Task<IActionResult> Result([FromQuery] int[]? itemIds)
    {
        var ids = (itemIds ?? []).Where(id => id > 0).Distinct().Take(MaxItems).ToArray();
        var data = ids.Length == 0 ? null : await bomService.GetResultAsync(ids);
        if (data is null || data.Rows.Count == 0)
        {
            Error("Không có kết quả tính cho các item đã chọn.");
            return RedirectToAction(nameof(Index));
        }
        return View(new BomResultViewModel { Stations = data.Stations, Rows = data.Rows });
    }

    /// <summary>/Bom/Result?itemIds=1&amp;itemIds=2 (route values không tự tách mảng thành nhiều tham số).</summary>
    private string ResultUrl(IEnumerable<int> ids) =>
        Url.Action(nameof(Result)) + "?" + string.Join("&", ids.Select(id => $"itemIds={id}"));
}
