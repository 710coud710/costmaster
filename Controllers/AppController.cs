using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Controller cơ sở: thông báo qua TempData (hiển thị bởi Views/Shared/_Alerts.cshtml).</summary>
public abstract class AppController : Controller
{
    public const string SuccessKey = "Success";
    public const string ErrorKey = "Error";
    public const string InfoKey = "Info";

    protected void Success(string message) => TempData[SuccessKey] = message;
    protected void Error(string message) => TempData[ErrorKey] = message;
    protected void Info(string message) => TempData[InfoKey] = message;

    /// <summary>Chỉ nhận URL nội bộ (chống open redirect / link javascript:), còn lại → null.</summary>
    protected string? LocalOrNull(string? url) => !string.IsNullOrEmpty(url) && Url.IsLocalUrl(url) ? url : null;
}
