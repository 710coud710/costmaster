using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Localization;

namespace costmaster.Helpers;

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

/// <summary>
/// Lớp đánh dấu cho <c>IStringLocalizer&lt;SharedResource&gt;</c>: cả app dùng chung một bộ bản dịch
/// (file <c>Resources/Lang/{ngôn ngữ}.json</c>, xem <see cref="JsonStringLocalizer"/>).
/// </summary>
public sealed class SharedResource;

/// <summary>
/// Bản dịch đọc từ file JSON, một file mỗi ngôn ngữ (<c>Resources/Lang/vi.json</c>, <c>ja.json</c>).
/// - Key tiếng Anh, gom nhóm bằng object lồng nhau: <c>{ "Common": { "Save": "Lưu" } }</c> → key <c>Common.Save</c>.
///   Trong code / view: <c>L["Common.Save"]</c>, có tham số: <c>L["Bom.Calculated", n]</c> với value "Đã tính {0} item.".
/// - Chọn file theo <see cref="CultureInfo.CurrentUICulture"/>. Thiếu key ở ngôn ngữ đang dùng → lấy tiếng Việt
///   (<see cref="AppLanguages.Default"/>); cả hai đều thiếu → hiện chính key (dễ thấy để bổ sung).
/// - Môi trường Development: ghi log cảnh báo key thiếu (mỗi key một lần) và, lúc khởi động, các key có trong file này mà
///   file kia không có.
/// - Tham số <c>{0}</c>, <c>{1}</c>... giống string.Format, định dạng số theo CurrentCulture (en-US).
/// File chỉ đọc lúc khởi động: sửa bản dịch xong phải khởi động lại app.
/// </summary>
public sealed class JsonStringLocalizer(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> tables,
    ILogger logger, bool logMissing) : IStringLocalizer
{
    private readonly ConcurrentDictionary<string, byte> _reported = new();

    public LocalizedString this[string name]
    {
        get
        {
            var (value, found) = Find(name);
            return new LocalizedString(name, value, resourceNotFound: !found);
        }
    }

    public LocalizedString this[string name, params object[] arguments]
    {
        get
        {
            var (value, found) = Find(name);
            return new LocalizedString(name, string.Format(CultureInfo.CurrentCulture, value, arguments), resourceNotFound: !found);
        }
    }

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        TableOf(CultureInfo.CurrentUICulture) is { } table
            ? table.Select(kv => new LocalizedString(kv.Key, kv.Value))
            : [];

    private (string Value, bool Found) Find(string name)
    {
        var culture = CultureInfo.CurrentUICulture;
        if (TableOf(culture) is { } table && table.TryGetValue(name, out var value))
            return (value, true);

        if (logMissing && _reported.TryAdd(culture.Name + "\n" + name, 0))
            logger.LogWarning("Thiếu bản dịch [{Language}]: {Key}", culture.Name, name);
        return tables.TryGetValue(AppLanguages.Default, out var fallback) && fallback.TryGetValue(name, out var vi)
            ? (vi, false)
            : (name, false);
    }

    private IReadOnlyDictionary<string, string>? TableOf(CultureInfo culture)
    {
        for (var c = culture; !Equals(c, CultureInfo.InvariantCulture); c = c.Parent)
            if (tables.TryGetValue(c.Name, out var table)) return table;
        return null;
    }
}

/// <summary>Trả về cùng một <see cref="JsonStringLocalizer"/> cho mọi lớp / view / DataAnnotations (một bộ bản dịch dùng chung).</summary>
public sealed class JsonStringLocalizerFactory : IStringLocalizerFactory
{
    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly JsonStringLocalizer _localizer;

    public JsonStringLocalizerFactory(IWebHostEnvironment env, ILogger<JsonStringLocalizer> logger)
    {
        var dir = Path.Combine(env.ContentRootPath, AppLanguages.ResourcesPath);
        var tables = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var lang in AppLanguages.All)
        {
            var file = Path.Combine(dir, lang.Code + ".json");
            if (!File.Exists(file))
            {
                logger.LogWarning("Không có file bản dịch {File}", file);
                continue;
            }
            tables[lang.Code] = Load(file);
        }

        if (env.IsDevelopment()) ReportKeyDifferences(tables, logger);
        _localizer = new JsonStringLocalizer(tables, logger, env.IsDevelopment());
    }

    public IStringLocalizer Create(Type resourceSource) => _localizer;
    public IStringLocalizer Create(string baseName, string location) => _localizer;

    /// <summary>Đọc một file bản dịch, nối các object lồng nhau thành key "Nhóm.Key". Sai cú pháp → dừng app lúc khởi động.</summary>
    private static Dictionary<string, string> Load(string file)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), ReadOptions);
            Flatten(doc.RootElement, "", result, file);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"File bản dịch {file} không đúng định dạng JSON: {ex.Message}", ex);
        }
        return result;
    }

    private static void Flatten(JsonElement e, string prefix, Dictionary<string, string> result, string file)
    {
        if (e.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException($"File bản dịch {file}: \"{prefix}\" phải là chuỗi hoặc nhóm {{ ... }}.");
        foreach (var p in e.EnumerateObject())
        {
            var key = prefix == "" ? p.Name : prefix + "." + p.Name;
            if (p.Value.ValueKind == JsonValueKind.String)
            {
                if (!result.TryAdd(key, p.Value.GetString()!))
                    throw new InvalidOperationException($"File bản dịch {file}: key \"{key}\" bị lặp.");
            }
            else Flatten(p.Value, key, result, file);
        }
    }

    /// <summary>Development: key có ở ngôn ngữ này mà thiếu ở ngôn ngữ kia (so với tiếng Việt).</summary>
    private static void ReportKeyDifferences(Dictionary<string, IReadOnlyDictionary<string, string>> tables, ILogger logger)
    {
        if (!tables.TryGetValue(AppLanguages.Default, out var main)) return;
        foreach (var (code, table) in tables.Where(t => !t.Key.Equals(AppLanguages.Default, StringComparison.OrdinalIgnoreCase)))
        {
            var missing = main.Keys.Except(table.Keys).ToList();
            var extra = table.Keys.Except(main.Keys).ToList();
            if (missing.Count > 0)
                logger.LogWarning("{Lang}.json thiếu {Count} key so với {Main}.json: {Keys}", code, missing.Count, AppLanguages.Default, string.Join(", ", missing));
            if (extra.Count > 0)
                logger.LogWarning("{Lang}.json có {Count} key không có trong {Main}.json: {Keys}", code, extra.Count, AppLanguages.Default, string.Join(", ", extra));
        }
    }
}
