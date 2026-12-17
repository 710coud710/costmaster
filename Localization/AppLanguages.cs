namespace costmaster.Localization;

/// <summary>
/// Ngôn ngữ giao diện: tiếng Việt (mặc định) và tiếng Nhật.
/// Mỗi ngôn ngữ một file bản dịch <c>Resources/Lang/{Code}.json</c>, cùng bộ key tiếng Anh (xem <see cref="JsonStringLocalizer"/>).
/// </summary>
public static class AppLanguages
{
    /// <summary>Ngôn ngữ khi người dùng chưa chọn (chưa có cookie), đồng thời là ngôn ngữ dự phòng khi thiếu bản dịch.</summary>
    public const string Default = "vi";

    /// <summary>Thư mục chứa file bản dịch, tính từ thư mục gốc của app.</summary>
    public const string ResourcesPath = "Resources/Lang";

    /// <summary>Các ngôn ngữ trong nút đổi ngôn ngữ, theo thứ tự; tên viết bằng chính ngôn ngữ đó.</summary>
    public static readonly IReadOnlyList<LanguageOption> All =
    [
        new("vi", "Tiếng Việt"),
        new("ja", "日本語"),
    ];

    /// <summary>Ngôn ngữ theo mã (không phân biệt hoa thường; "ja-JP" → "ja"), không có → null.</summary>
    public static LanguageOption? Find(string? code) =>
        All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase))
        ?? All.FirstOrDefault(l => code is not null && code.StartsWith(l.Code + "-", StringComparison.OrdinalIgnoreCase));
}

/// <summary>Một ngôn ngữ: mã văn hóa (vi, ja) và tên hiển thị.</summary>
public record LanguageOption(string Code, string Name);
