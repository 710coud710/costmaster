using QES.Helpers;
using QES.Models;
using QES.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace QES.Controllers;

/// Màn hình Upload File: import capacity / BOM theo 2 bước Preview (dryRun) → Confirm.
public class ImportController(ImportService import, ILogger<ImportController> logger) : AppController
{
    // GET /Import?type=capacity|bom
    [HttpGet]
    public IActionResult Index(string? type)
    {
        return View(new ImportIndexViewModel
        {
            ActiveType = ImportTypes.Normalize(type) ?? ImportTypes.Capacity,
            MaxFileSizeMB = import.MaxFileSizeMB,
        });
    }

    // GET /Import/Sample?type=capacity|bom[&format=csv] — file mẫu: dòng tiêu đề + 1 dòng mẫu, mặc định .xlsx.
    [HttpGet]
    public IActionResult Sample(string? type, string? format)
    {
        var t = ImportTypes.Normalize(type);
        if (t is null || import.BuildSample(t, format) is not { } sample) return NotFound();
        return File(sample.Content, sample.ContentType, sample.FileName);
    }

    // POST /Import/Preview — lưu file tạm, chạy dryRun.
    [HttpPost, ValidateAntiForgeryToken, ImportUploadLimit]
    public async Task<IActionResult> Preview(string? type, IFormFile? file)
    {
        var t = ImportTypes.Normalize(type);
        if (t is null)
        {
            Error(L["Import.InvalidType"]);
            return RedirectToAction(nameof(Index));
        }

        // Binding lỗi (vd. body quá lớn) → ModelState không hợp lệ / file null.
        if (!ModelState.IsValid || file is null || file.Length == 0)
            return BackToIndex(t, L["Import.SelectFile"]);
        var ext = Path.GetExtension(file.FileName);
        if (!ImportService.IsSupported(ext))
            return BackToIndex(t, L["Import.UnsupportedFormat"]);
        if (file.Length > import.MaxFileSizeMB * 1024L * 1024L)
            return BackToIndex(t, L["Import.FileTooLarge", import.MaxFileSizeMB]);

        import.CleanupExpiredTemp();
        var token = await import.SaveTempAsync(file, ext);

        var vm = new ImportPreviewViewModel
        {
            Type = t,
            FileName = Path.GetFileName(file.FileName),
            Token = token,
        };
        try
        {
            List<List<string>> rows;
            await using (var stream = System.IO.File.OpenRead(import.FindTemp(token)!))
                rows = await import.ReadFileAsync(stream, ext);
            await RunAsync(vm, rows, dryRun: true);
            // Bảng xem trước: đúng các dòng vừa kiểm tra.
            vm.LoadPreview(rows);
        }
        catch (ImportFileFormatException ex)
        {
            import.DeleteTemp(token);
            return BackToIndex(t, ex.Message);
        }
        catch
        {
            import.DeleteTemp(token);
            throw;
        }

        if (vm.HasErrors)
        {
            // Có lỗi: không cho xác nhận, bỏ file tạm.
            import.DeleteTemp(token);
            vm.Token = null;
        }
        return View(vm);
    }

    // POST /Import/Confirm — chạy import thật từ file tạm.
    // plan: dấu cách xử lý từng item lúc kiểm tra (tạo mới / cập nhật / phiên bản mới...); khác lúc ghi → không ghi gì.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string? token, string? type, string? plan)
    {
        var t = ImportTypes.Normalize(type);
        if (t is null)
        {
            Error(L["Import.InvalidType"]);
            return RedirectToAction(nameof(Index));
        }

        // Mở file tạm độc quyền, tự xóa khi đóng: Confirm gửi 2 lần / song song cùng token thì chỉ một request được import.
        await using var file = import.ClaimTemp(token);
        if (file is null) return BackToIndex(t, L["Import.FileExpired"]);

        var vm = new ImportPreviewViewModel { Type = t };
        try
        {
            var rows = await import.ReadFileAsync(file, Path.GetExtension(file.Name));
            await RunAsync(vm, rows, dryRun: false, plan);
        }
        catch (ImportFileFormatException ex)
        {
            return BackToIndex(t, ex.Message);
        }
        catch (DbUpdateException ex)
        {
            // Thao tác khác vừa ghi dữ liệu trùng (vd. cùng tạo một item mới) → vi phạm UNIQUE, transaction đã rollback.
            logger.LogWarning(ex, "Import {Type} bị hủy do dữ liệu thay đổi đồng thời.", t);
            return BackToIndex(t, L["Import.ConcurrentChange"]);
        }

        // Dữ liệu đã đổi từ lúc kiểm tra làm cách xử lý item khác đi (vd. item vừa được tính) → không ghi gì.
        if (vm.Result.PlanChanged) return BackToIndex(t, L["Import.PlanChanged"]);

        if (vm.HasErrors)
        {
            // Dữ liệu đã thay đổi kể từ lúc kiểm tra → service không ghi gì.
            var first = string.Join(" | ", vm.Errors.Take(3).Select(e => string.IsNullOrEmpty(e.Column)
                ? L["Import.ErrorAtRow", e.Row, e.Message].Value
                : L["Import.ErrorAtRowColumn", e.Row, e.Column, e.Message].Value));
            return BackToIndex(t, vm.Errors.Count > 3
                ? L["Import.ConfirmFailedMore", first, vm.Errors.Count]
                : L["Import.ConfirmFailed", first]);
        }

        Success(L["Import.Success", vm.TypeLabel, vm.TotalRows]);
        return RedirectToAction(nameof(Index), new { type = t });
    }

    // POST /Import/Cancel — bỏ file tạm.
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(string? token, string? type)
    {
        import.DeleteTemp(token);
        return RedirectToAction(nameof(Index), new { type = ImportTypes.Normalize(type) ?? ImportTypes.Capacity });
    }

    private IActionResult BackToIndex(string type, string message)
    {
        Error(message);
        return RedirectToAction(nameof(Index), new { type });
    }

    private async Task RunAsync(ImportPreviewViewModel vm, List<List<string>> rows, bool dryRun, string? plan = null)
    {
        vm.Result = vm.Type == ImportTypes.Bom
            ? await import.ImportBomAsync(rows, dryRun, plan)
            : await import.ImportCapacityAsync(rows, dryRun, plan);
    }
}

/// 
/// Giới hạn kích thước request upload theo Import:MaxFileSizeMB (+1 MB cho phần multipart).
/// Chạy trước kiểm tra antiforgery (vốn đọc cả body): request khai báo Content-Length quá lớn
/// được chuyển về trang Upload kèm thông báo thay vì trang lỗi 400/413.
/// 
[AttributeUsage(AttributeTargets.Method)]
public class ImportUploadLimitAttribute : Attribute, IAuthorizationFilter, IOrderedFilter
{
    // Nhỏ hơn ValidateAntiForgeryToken (Order = 1000) để chạy trước.
    public int Order => -1000;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var maxMB = ImportService.MaxFileSizeMBOf(http.RequestServices.GetRequiredService<IConfiguration>());
        var limit = (maxMB + 1) * 1024L * 1024L;

        // Tương đương [RequestSizeLimit] nhưng lấy giá trị từ cấu hình.
        var sizeFeature = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = limit;

        if (http.Request.ContentLength > limit)
        {
            var tempData = http.RequestServices.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(http);
            var L = http.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
            tempData[AppController.ErrorKey] = L["Import.FileTooLarge", maxMB].Value;
            tempData.Save(); // filter SaveTempData không chạy khi short-circuit ở đây

            var type = ImportTypes.Normalize(http.Request.Query["type"]) ?? ImportTypes.Capacity;
            context.Result = new RedirectToActionResult("Index", "Import", new { type });
        }
    }
}
