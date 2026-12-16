using System.Globalization;

namespace costmaster.Helpers;

/// <summary>Định dạng hiển thị dùng chung cho View.</summary>
public static class Fmt
{
    // Việt Nam UTC+7, không có giờ mùa hè.
    private static readonly TimeZoneInfo Vn =
        TimeZoneInfo.CreateCustomTimeZone("VN", TimeSpan.FromHours(7), "UTC+07", "UTC+07");

    /// <summary>Thời gian UTC (DB) → giờ Việt Nam "dd/MM/yyyy HH:mm". Null → "".</summary>
    public static string Time(DateTime? utc) => utc is null
        ? ""
        : TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc), Vn)
            .ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Số thập phân, dấu chấm, bỏ số 0 thừa: 17.200000 → "17.2". Null → "".</summary>
    public static string Num(decimal? v) => v?.ToString("0.##########", CultureInfo.InvariantCulture) ?? "";

    /// <summary>Tiền (VND): phân cách hàng nghìn bằng dấu phẩy, tối đa 2 số lẻ: 1234567.5 → "1,234,567.5". Null → "".</summary>
    public static string Money(decimal? v) => v?.ToString("#,##0.##", CultureInfo.InvariantCulture) ?? "";

    /// <summary>Tiền (VND) luôn 2 số lẻ như Excel: 30484.1 → "30,484.10". Null → "".</summary>
    public static string Money2(decimal? v) => v?.ToString("#,##0.00", CultureInfo.InvariantCulture) ?? "";

    /// <summary>Phút → giờ (÷ 60), làm tròn 4 chữ số để hiển thị.</summary>
    public static string Hours(decimal minutes) => Num(Math.Round(minutes / 60m, 4));
}
