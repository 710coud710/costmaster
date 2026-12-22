using System.Diagnostics;
using costmaster.Helpers;
using costmaster.Models;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Trang lỗi và đổi ngôn ngữ giao diện (dùng chung cho mọi màn hình, không có service riêng).</summary>
public class HomeController : AppController
{
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? code)
    {
        if (code.HasValue) Response.StatusCode = code.Value;
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            StatusCode = code,
        });
    }

    // POST /Home/SetLanguage — nút chọn ngôn ngữ trên thanh đầu trang: lưu vào cookie (1 năm) rồi quay lại trang đang xem.
    // Mã không có trong AppLanguages → bỏ qua, giữ ngôn ngữ cũ. Chỉ đổi UICulture; định dạng số vẫn en-US (Program.cs).
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SetLanguage(string? code, string? returnUrl)
    {
        if (AppLanguages.Find(code) is { } lang)
        {
            Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture("en-US", lang.Code)),
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential = true,
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                });
        }
        return LocalRedirect(LocalOrNull(returnUrl) ?? "/");
    }
}
