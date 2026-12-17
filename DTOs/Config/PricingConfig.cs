namespace costmaster.DTOs.Config;

/// <summary>
/// Bộ giá trị cấu hình tính giá (bảng system_config) có hiệu lực tại một thời điểm.
/// - LaborRate: giá nhân công (VND / phút) → Chi phí nhân công = Σ thời gian công đoạn × LaborRate.
/// - UsdRate: tỉ giá (VND / 1 USD), UsdMarkupPercent: % cộng thêm khi quy đổi USD → <see cref="UsdOf"/>.
/// </summary>
public record PricingConfig(decimal LaborRate, decimal UsdRate, decimal UsdMarkupPercent)
{
    public const string LaborRateKey = "labor_rate";
    public const string UsdRateKey = "usd_rate";
    public const string UsdMarkupKey = "usd_markup";
    public static readonly IReadOnlyList<string> Keys = [LaborRateKey, UsdRateKey, UsdMarkupKey];

    /// <summary>
    /// Key bản dịch của tên hiển thị (trang Cấu hình, lịch sử thay đổi), dùng: <c>L[PricingConfig.NameOf(key)]</c>.
    /// Key cấu hình khác → trả về chính key đó (L[...] không tìm thấy bản dịch thì hiện nguyên key).
    /// </summary>
    public static string NameOf(string key) => key switch
    {
        LaborRateKey => "Field.LaborRate",
        UsdRateKey => "Field.UsdRate",
        UsdMarkupKey => "Field.UsdMarkup",
        _ => key,
    };

    public decimal ValueOf(string key) => key switch
    {
        LaborRateKey => LaborRate,
        UsdRateKey => UsdRate,
        UsdMarkupKey => UsdMarkupPercent,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
    };

    /// <summary>
    /// Quy đổi đơn giá sang USD (tab / sheet "Tỉ giá"): ROUND(VND / UsdRate × (1 + UsdMarkupPercent / 100), 2),
    /// như Excel =ROUND(E/$H$1*1.05,2) với tỉ giá 26,266 và +5%. VND trống → trống.
    /// </summary>
    public decimal? UsdOf(decimal? vnd) =>
        vnd is { } v
            ? Math.Round(v / UsdRate * (1m + UsdMarkupPercent / 100m), 2, MidpointRounding.AwayFromZero)
            : null;
}

/// <summary>Một dòng system_config dùng để tra giá trị theo thời điểm.</summary>
public record PricingConfigEntry(int Id, string Key, decimal Value, DateTime CreateAt);

/// <summary>
/// Toàn bộ các lần đặt giá trị cấu hình (system_config), tra bộ giá trị có hiệu lực tại một thời điểm.
/// Mỗi key: dòng mới nhất có CreateAt &lt;= thời điểm; thời điểm sớm hơn dòng đầu tiên (kết quả tính trước khi có bảng)
/// → dùng dòng đầu tiên (giá trị ban đầu). Các key phải có ít nhất 1 dòng (service kiểm tra trước).
/// </summary>
public class PricingConfigHistory
{
    private readonly Dictionary<string, List<PricingConfigEntry>> byKey;

    public PricingConfigHistory(IEnumerable<PricingConfigEntry> entries)
    {
        byKey = entries.GroupBy(e => e.Key)
            .ToDictionary(g => g.Key, g => g.OrderBy(e => e.CreateAt).ThenBy(e => e.Id).ToList());
    }

    /// <summary>Giá trị hiện hành (dòng mới nhất của mỗi key).</summary>
    public PricingConfig Current => At(DateTime.MaxValue);

    public PricingConfig At(DateTime utc) =>
        new(ValueAt(PricingConfig.LaborRateKey, utc), ValueAt(PricingConfig.UsdRateKey, utc), ValueAt(PricingConfig.UsdMarkupKey, utc));

    private decimal ValueAt(string key, DateTime utc)
    {
        var list = byKey[key];
        return (list.LastOrDefault(e => e.CreateAt <= utc) ?? list[0]).Value;
    }
}

/// <summary>Một lần đặt giá trị (bảng "Lịch sử thay đổi" trên trang Cấu hình).</summary>
public record SystemConfigChangeDto(string Key, decimal Value, DateTime CreateAt, string CreateBy);
