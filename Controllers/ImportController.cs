using costmaster.DTOs.Import;
using costmaster.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace costmaster.Controllers;

[ApiController]
[Route("api/import")]
[RequestSizeLimit(MaxRequestSize)]
[RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSize)]
[RejectLargeRequest(MaxRequestSize)]
public class ImportController(ICapacityImportService capacity, IBomImportService bom) : ControllerBase
{
    private const long MaxFileSize = 5 * 1024 * 1024;
    private const long MaxRequestSize = MaxFileSize + 64 * 1024; // + phần overhead của multipart

    /// <summary>Import item + wo_config từ file capacity CSV.</summary>
    [HttpPost("capacity")]
    [ProducesResponseType<CapacityImportResult>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [Consumes("multipart/form-data")]
    public Task<ActionResult> Capacity([FromForm] ImportFileForm form, [FromQuery] bool dryRun = false)
        => RunAsync(form.File, s => capacity.ImportAsync(s, dryRun));

    /// <summary>Import material_item từ file BOM CSV (item phải đã có).</summary>
    [HttpPost("bom")]
    [ProducesResponseType<BomImportResult>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [Consumes("multipart/form-data")]
    public Task<ActionResult> Bom([FromForm] ImportFileForm form, [FromQuery] bool dryRun = false)
        => RunAsync(form.File, s => bom.ImportAsync(s, dryRun));

    private async Task<ActionResult> RunAsync<T>(IFormFile? file, Func<Stream, Task<T>> import) where T : IImportResult
    {
        if (file is null || file.Length == 0)
            return Problem(statusCode: 400, title: "Bad Request", detail: "Chưa chọn file hoặc file rỗng.");
        if (file.Length > MaxFileSize)
            return Problem(statusCode: 413, title: "Payload Too Large", detail: "File vượt quá 5 MB.");
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return Problem(statusCode: 400, title: "Bad Request", detail: "Chỉ chấp nhận file .csv.");

        await using var stream = file.OpenReadStream();
        var result = await import(stream);

        if (result.Errors.Count > 0)
        {
            var problem = new ProblemDetails
            {
                Status = 400,
                Title = "Import thất bại",
                Detail = $"File có {result.Errors.Count} lỗi, không có dữ liệu nào được ghi.",
            };
            problem.Extensions["errors"] = result.Errors;
            problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
            return BadRequest(problem);
        }

        return Ok(result);
    }
}

/// <summary>Chạy trước model binding: request quá lớn → 413 thay vì lỗi đọc form (400).</summary>
public class RejectLargeRequestAttribute(long maxBytes) : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext ctx)
    {
        if (ctx.HttpContext.Request.ContentLength > maxBytes)
        {
            var problem = new ProblemDetails { Status = 413, Title = "Payload Too Large", Detail = "File vượt quá 5 MB." };
            problem.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
            ctx.Result = new ObjectResult(problem) { StatusCode = 413 };
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext ctx) { }
}
