using costmaster.DTOs.Import;
using costmaster.Helpers;
using costmaster.Services.Interfaces;
using costmaster.ViewModels.Import;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Controllers;

/// <summary>Upload File: import capacity / BOM theo 2 bước Preview (dryRun) → Confirm.</summary>
public class ImportController : AppController
{
    private readonly ICapacityImportService _capacity;
    private readonly IBomImportService _bom;
    private readonly IWebHostEnvironment _env;
    private readonly ImportFileStore _store;
    private readonly ILogger<ImportController> _logger;
    private readonly int _maxFileSizeMB;

    public ImportController(
        ICapacityImportService capacity,
        IBomImportService bom,
        IWebHostEnvironment env,
        IConfiguration config,
        ILogger<ImportController> logger)
    {
        _capacity = capacity;
        _bom = bom;
        _env = env;
        _logger = logger;
        _maxFileSizeMB = MaxFileSizeMB(config);
        var folder = config["Import:TempFolder"];
        _store = new ImportFileStore(Path.Combine(env.ContentRootPath,
            string.IsNullOrWhiteSpace(folder) ? "App_Data/uploads" : folder));
    }

    internal static int MaxFileSizeMB(IConfiguration config)
    {
        var mb = config.GetValue<int?>("Import:MaxFileSizeMB") ?? 5;
        return mb > 0 ? mb : 5;
    }

    // GET /Import?type=capacity|bom
    [HttpGet]
    public IActionResult Index(string? type)
    {
        return View(new ImportIndexViewModel
        {
            ActiveType = ImportTypes.Normalize(type) ?? ImportTypes.Capacity,
            MaxFileSizeMB = _maxFileSizeMB,
        });
    }

    // GET /Import/Sample?type=capacity|bom — chỉ phục vụ 2 file mẫu cố định trong docs/.
    [HttpGet]
    public IActionResult Sample(string? type)
    {
        var fileName = ImportTypes.Normalize(type) switch
        {
            ImportTypes.Capacity => "capacity.csv",
            ImportTypes.Bom => "bom.csv",
            _ => null,
        };
        if (fileName is null) return NotFound();

        var path = Path.Combine(_env.ContentRootPath, "docs", fileName);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "text/csv", fileName);
    }

    // POST /Import/Preview — lưu file tạm, chạy dryRun.
    [HttpPost, ValidateAntiForgeryToken, ImportUploadLimit]
    public async Task<IActionResult> Preview(string? type, IFormFile? file)
    {
        var t = ImportTypes.Normalize(type);
        if (t is null)
        {
            Error("Loại file import không hợp lệ.");
            return RedirectToAction(nameof(Index));
        }

        // Binding lỗi (vd. body quá lớn) → ModelState không hợp lệ / file null.
        if (!ModelState.IsValid || file is null || file.Length == 0)
            return BackToIndex(t, "Vui lòng chọn file .csv có dữ liệu.");
        if (!string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
            return BackToIndex(t, "Chỉ chấp nhận file .csv.");
        if (file.Length > _maxFileSizeMB * 1024L * 1024L)
            return BackToIndex(t, $"File vượt quá {_maxFileSizeMB} MB.");

        _store.CleanupExpired();
        var token = await _store.SaveAsync(file);

        var vm = new ImportPreviewViewModel
        {
            Type = t,
            FileName = Path.GetFileName(file.FileName),
            Token = token,
        };
        try
        {
            await using var stream = System.IO.File.OpenRead(_store.Find(token)!);
            await RunAsync(vm, stream, dryRun: true);
        }
        catch
        {
            _store.Delete(token);
            throw;
        }

        if (vm.HasErrors)
        {
            // Có lỗi: không cho xác nhận, bỏ file tạm.
            _store.Delete(token);
            vm.Token = null;
        }
        return View(vm);
    }

    // POST /Import/Confirm — chạy import thật từ file tạm.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string? token, string? type)
    {
        var t = ImportTypes.Normalize(type);
        if (t is null)
        {
            Error("Loại file import không hợp lệ.");
            return RedirectToAction(nameof(Index));
        }

        // Mở file tạm độc quyền, tự xóa khi đóng: Confirm gửi 2 lần / song song cùng token thì chỉ một request được import.
        await using var file = _store.Claim(token);
        if (file is null) return BackToIndex(t, "File đã được xử lý hoặc đã hết hạn, vui lòng upload lại.");

        var vm = new ImportPreviewViewModel { Type = t };
        try
        {
            await RunAsync(vm, file, dryRun: false);
        }
        catch (DbUpdateException ex)
        {
            // Thao tác khác vừa ghi dữ liệu trùng (vd. cùng tạo một item mới) → vi phạm UNIQUE, transaction đã rollback.
            _logger.LogWarning(ex, "Import {Type} bị hủy do dữ liệu thay đổi đồng thời.", t);
            return BackToIndex(t, "Dữ liệu vừa bị thay đổi bởi thao tác khác, không có dữ liệu nào được ghi. Vui lòng kiểm tra và upload lại.");
        }

        if (vm.HasErrors)
        {
            // Dữ liệu đã thay đổi kể từ lúc kiểm tra → service không ghi gì.
            var first = vm.Errors.Take(3).Select(e =>
                $"Dòng {e.Row}{(string.IsNullOrEmpty(e.Column) ? "" : $", cột {e.Column}")}: {e.Message}");
            var more = vm.Errors.Count > 3 ? $" ... (tổng {vm.Errors.Count} lỗi)" : "";
            return BackToIndex(t, $"Import thất bại, không có dữ liệu nào được ghi. {string.Join(" | ", first)}{more}");
        }

        Success(Summary(vm));
        return RedirectToAction(nameof(Index), new { type = t });
    }

    // POST /Import/Cancel — bỏ file tạm.
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(string? token, string? type)
    {
        _store.Delete(token);
        return RedirectToAction(nameof(Index), new { type = ImportTypes.Normalize(type) ?? ImportTypes.Capacity });
    }

    // ---------- Helpers ----------

    private IActionResult BackToIndex(string type, string message)
    {
        Error(message);
        return RedirectToAction(nameof(Index), new { type });
    }

    private async Task RunAsync(ImportPreviewViewModel vm, Stream stream, bool dryRun)
    {
        if (vm.Type == ImportTypes.Bom) vm.Bom = await _bom.ImportAsync(stream, dryRun);
        else vm.Capacity = await _capacity.ImportAsync(stream, dryRun);
    }

    private static string Summary(ImportPreviewViewModel vm)
    {
        if (vm.Capacity is { } c)
            return $"Import capacity thành công ({c.TotalRows} dòng). " +
                   $"Item: tạo {c.Items.Created}, cập nhật {c.Items.Updated}, không đổi {c.Items.Unchanged}. " +
                   $"Công đoạn: tạo {c.WoConfigs.Created}, cập nhật {c.WoConfigs.Updated}, " +
                   $"xóa {c.WoConfigs.Deleted}, không đổi {c.WoConfigs.Unchanged}.";

        var b = vm.Bom!;
        return $"Import BOM thành công ({b.TotalRows} dòng, {b.Items} item). " +
               $"Vật tư: tạo {b.MaterialItems.Created}, cập nhật {b.MaterialItems.Updated}, " +
               $"xóa {b.MaterialItems.Deleted}, không đổi {b.MaterialItems.Unchanged}.";
    }
}

/// <summary>
/// Giới hạn kích thước request upload theo Import:MaxFileSizeMB (+1 MB cho phần multipart).
/// Chạy trước kiểm tra antiforgery (vốn đọc cả body): request khai báo Content-Length quá lớn
/// được chuyển về trang Upload kèm thông báo thay vì trang lỗi 400/413.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class ImportUploadLimitAttribute : Attribute, IAuthorizationFilter, IOrderedFilter
{
    // Nhỏ hơn ValidateAntiForgeryToken (Order = 1000) để chạy trước.
    public int Order => -1000;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var maxMB = ImportController.MaxFileSizeMB(http.RequestServices.GetRequiredService<IConfiguration>());
        var limit = (maxMB + 1) * 1024L * 1024L;

        // Tương đương [RequestSizeLimit] nhưng lấy giá trị từ cấu hình.
        var sizeFeature = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = limit;

        if (http.Request.ContentLength > limit)
        {
            var tempData = http.RequestServices.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(http);
            tempData[AppController.ErrorKey] = $"File vượt quá {maxMB} MB.";
            tempData.Save(); // filter SaveTempData không chạy khi short-circuit ở đây

            var type = ImportTypes.Normalize(http.Request.Query["type"]) ?? ImportTypes.Capacity;
            context.Result = new RedirectToActionResult("Index", "Import", new { type });
        }
    }
}
