using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Controller cơ sở: thông báo qua TempData (hiển thị bởi Views/Shared/_Alerts.cshtml).</summary>
public abstract class AppController : Controller
{
    public const string SuccessKey = "Success";
    public const string ErrorKey = "Error";

    protected void Success(string message) => TempData[SuccessKey] = message;
    protected void Error(string message) => TempData[ErrorKey] = message;
}
