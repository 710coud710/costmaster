using QES.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace QES.Controllers;

/// Controller cơ sở: thông báo qua TempData (hiển thị bởi Views/Shared/_Alerts.cshtml), bản dịch <see cref="L"/>.
public abstract class AppController : Controller
{
    public const string SuccessKey = "Success";
    public const string ErrorKey = "Error";
    public const string InfoKey = "Info";

    /// Bản dịch theo ngôn ngữ đang chọn: <c>Success(L["Product.Updated", itemNo])</c>.
    protected IStringLocalizer L => HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();

    protected void Success(string message) => TempData[SuccessKey] = message;
    protected void Error(string message) => TempData[ErrorKey] = message;
    protected void Info(string message) => TempData[InfoKey] = message;

    /// Chỉ nhận URL nội bộ (chống open redirect / link javascript:), còn lại → null.
    protected string? LocalOrNull(string? url) => !string.IsNullOrEmpty(url) && Url.IsLocalUrl(url) ? url : null;
}
