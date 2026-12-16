using costmaster.Services.Interfaces;

namespace costmaster.Services;

/// <summary>
/// Chưa có đăng nhập → mọi thao tác ghi là "admin".
/// Khi có auth: đọc từ IHttpContextAccessor.HttpContext.User.Identity.Name tại đây, nơi khác không cần sửa.
/// </summary>
public class CurrentUser : ICurrentUser
{
    public const string DefaultName = "admin";
    public string Name => DefaultName;
}
