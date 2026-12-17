using costmaster.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace costmaster.Controllers;

/// <summary>Controller cơ sở: thông báo qua TempData (hiển thị bởi Views/Shared/_Alerts.cshtml), bản dịch <see cref="L"/>.</summary>
public abstract class AppController : Controller
{
    public const string SuccessKey = "Success";
    public const string ErrorKey = "Error";
    public const string InfoKey = "Info";

    /// <summary>Bản dịch theo ngôn ngữ đang chọn: <c>Success(L["Station.Created", code])</c>.</summary>
    protected IStringLocalizer L => HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();

    protected void Success(string message) => TempData[SuccessKey] = message;
    protected void Error(string message) => TempData[ErrorKey] = message;
    protected void Info(string message) => TempData[InfoKey] = message;

    /// <summary>Chỉ nhận URL nội bộ (chống open redirect / link javascript:), còn lại → null.</summary>
    protected string? LocalOrNull(string? url) => !string.IsNullOrEmpty(url) && Url.IsLocalUrl(url) ? url : null;
}
