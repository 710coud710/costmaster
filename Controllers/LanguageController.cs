using costmaster.Localization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Đổi ngôn ngữ giao diện (nút chọn ngôn ngữ trên thanh đầu trang).</summary>
public class LanguageController : AppController
{
    // POST /Language/Set — lưu ngôn ngữ vào cookie (1 năm) rồi quay lại trang đang xem.
    // Mã không có trong AppLanguages → bỏ qua, giữ ngôn ngữ cũ. Chỉ đổi UICulture; định dạng số vẫn en-US (Program.cs).
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Set(string? code, string? returnUrl)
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
