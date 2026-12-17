using costmaster.DTOs.Import;
using costmaster.Helpers;
using costmaster.Localization;
using costmaster.Services;
using costmaster.Services.Interfaces;
using costmaster.ViewModels.Import;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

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

    // GET /Import/Sample?type=capacity|bom[&format=csv] — file mẫu: dòng tiêu đề + 1 dòng mẫu, mặc định .xlsx.
    // Lấy từ 2 file mẫu cố định docs/capacity.csv, docs/bom.csv (dòng tiêu đề + dòng dữ liệu đầu tiên).
    [HttpGet]
    public IActionResult Sample(string? type, string? format)
    {
        var t = ImportTypes.Normalize(type);
        if (t is null) return NotFound();

        var path = Path.Combine(_env.ContentRootPath, "docs", $"{t}.csv");
        if (!System.IO.File.Exists(path)) return NotFound();

        var rows = CsvParser.Parse(System.IO.File.ReadAllText(path));
        if (rows.Count == 0) return NotFound();
        var header = rows[0].Select(h => h.Trim()).ToList();
        var sample = rows.Skip(1).FirstOrDefault(r => !r.All(string.IsNullOrWhiteSpace)) ?? [];

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
            return File(ImportSampleBuilder.Csv(header, sample), "text/csv", $"{t}.csv");
        return File(ImportSampleBuilder.Xlsx(header, sample, ImportTypes.Label(t)),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{t}.xlsx");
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
        if (!ImportFileReader.IsSupported(ext))
            return BackToIndex(t, L["Import.UnsupportedFormat"]);
        if (file.Length > _maxFileSizeMB * 1024L * 1024L)
            return BackToIndex(t, L["Import.FileTooLarge", _maxFileSizeMB]);

        _store.CleanupExpired();
        var token = await _store.SaveAsync(file, ext);

        var vm = new ImportPreviewViewModel
        {
            Type = t,
            FileName = Path.GetFileName(file.FileName),
            Token = token,
        };
        try
        {
            List<List<string>> rows;
            await using (var stream = System.IO.File.OpenRead(_store.Find(token)!))
                rows = await ImportFileReader.ReadAsync(stream, ext, L);
            await RunAsync(vm, rows, dryRun: true);
            // Bảng xem trước: đúng các dòng vừa kiểm tra.
            vm.LoadPreview(rows);
        }
        catch (ImportFileFormatException ex)
        {
            _store.Delete(token);
            return BackToIndex(t, ex.Message);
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
            Error(L["Import.InvalidType"]);
            return RedirectToAction(nameof(Index));
        }

        // Mở file tạm độc quyền, tự xóa khi đóng: Confirm gửi 2 lần / song song cùng token thì chỉ một request được import.
        await using var file = _store.Claim(token);
        if (file is null) return BackToIndex(t, L["Import.FileExpired"]);

        var vm = new ImportPreviewViewModel { Type = t };
        try
        {
            var rows = await ImportFileReader.ReadAsync(file, Path.GetExtension(file.Name), L);
            await RunAsync(vm, rows, dryRun: false);
        }
        catch (ImportFileFormatException ex)
        {
            return BackToIndex(t, ex.Message);
        }
        catch (DbUpdateException ex)
        {
            // Thao tác khác vừa ghi dữ liệu trùng (vd. cùng tạo một item mới) → vi phạm UNIQUE, transaction đã rollback.
            _logger.LogWarning(ex, "Import {Type} bị hủy do dữ liệu thay đổi đồng thời.", t);
            return BackToIndex(t, L["Import.ConcurrentChange"]);
        }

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

    private async Task RunAsync(ImportPreviewViewModel vm, List<List<string>> rows, bool dryRun)
    {
        if (vm.Type == ImportTypes.Bom) vm.Bom = await _bom.ImportAsync(rows, dryRun);
        else vm.Capacity = await _capacity.ImportAsync(rows, dryRun);
    }

    private string Summary(ImportPreviewViewModel vm) =>
        L["Import.Success", vm.TypeLabel, vm.TotalRows];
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
            var L = http.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
            tempData[AppController.ErrorKey] = L["Import.FileTooLarge", maxMB].Value;
            tempData.Save(); // filter SaveTempData không chạy khi short-circuit ở đây

            var type = ImportTypes.Normalize(http.Request.Query["type"]) ?? ImportTypes.Capacity;
            context.Result = new RedirectToActionResult("Index", "Import", new { type });
        }
    }
}
