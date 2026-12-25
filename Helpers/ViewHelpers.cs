using System.Globalization;
using System.Text.Encodings.Web;
using QES.Models;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;

namespace QES.Helpers;

/// Định dạng hiển thị dùng chung cho View (và file Excel).
public static class Fmt
{
    // Việt Nam UTC+7, không có giờ mùa hè.
    private static readonly TimeZoneInfo Vn =
        TimeZoneInfo.CreateCustomTimeZone("VN", TimeSpan.FromHours(7), "UTC+07", "UTC+07");

    /// Thời gian UTC (DB) → giờ Việt Nam "dd/MM/yyyy HH:mm". Null → "".
    public static string Time(DateTime? utc) => utc is null
        ? ""
        : TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc), Vn)
            .ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    /// Số thập phân đủ mọi chữ số lẻ (không làm tròn), dấu chấm, bỏ số 0 thừa:
    /// 17.200000 → "17.2", 6598.5787992414100000 → "6598.57879924141". Null → "".
    /// Dùng cả để điền sẵn ô nhập trong modal Sửa, nên không được cắt bớt số lẻ.
    public static string Num(decimal? v) => v?.ToString("0.############################", CultureInfo.InvariantCulture) ?? "";

    /// Tiền (VND): phân cách hàng nghìn bằng dấu phẩy, tối đa 2 số lẻ: 1234567.5 → "1,234,567.5". Null → "".
    public static string Money(decimal? v) => v?.ToString("#,##0.##", CultureInfo.InvariantCulture) ?? "";

    /// Tiền (VND) luôn 2 số lẻ như Excel: 30484.1 → "30,484.10". Null → "".
    public static string Money2(decimal? v) => v?.ToString("#,##0.00", CultureInfo.InvariantCulture) ?? "";

    /// Mã item kèm phiên bản: phiên bản 1 → "ABC-001", từ phiên bản 2 → "ABC-001 (R2)".
    public static string ItemNo(string? itemNo, int revision) => revision > 1 ? $"{itemNo} (R{revision})" : itemNo ?? "";

    /// Phút → giờ (÷ 60), làm tròn 4 chữ số để hiển thị.
    public static string Hours(decimal minutes) => Num(Math.Round(minutes / 60m, 4));
}

public static class HtmlHelpers
{
    /// 
    /// Tiêu đề cột có thể bấm để sắp xếp. Bấm lần 1: tăng dần, lần 2: giảm dần. Luôn quay về trang 1.
    /// Dùng trong &lt;th&gt;: @Html.SortHeader(Model.State, "Item No", "itemNo")
    /// 
    public static IHtmlContent SortHeader(this IHtmlHelper html, ListState state, string label, string sortKey)
    {
        var active = string.Equals(state.SortBy, sortKey, StringComparison.OrdinalIgnoreCase);
        var nextDir = active && !state.Desc ? "desc" : "asc";
        var url = html.ViewContext.HttpContext.RequestServices
            .GetRequiredService<IUrlHelperFactory>().GetUrlHelper(html.ViewContext)
            .Action(null, state.With(("sortBy", sortKey), ("sortDir", nextDir), ("page", null)));

        var icon = !active ? "bi-arrow-down-up text-muted opacity-50"
            : state.Desc ? "bi-caret-down-fill" : "bi-caret-up-fill";
        var enc = HtmlEncoder.Default;
        return new HtmlString(
            $"<a class=\"sort-link\" href=\"{enc.Encode(url ?? "#")}\">{enc.Encode(label)} <i class=\"bi {icon} small\"></i></a>");
    }

    /// 
    /// "active" nếu menu hiện tại trùng tên (dùng cho menu sidebar). Menu hiện tại = ViewData["ActiveMenu"] nếu trang
    /// chỉ định (vd. /Bom/Result mở từ Lịch sử → "History"), không thì là controller hiện tại.
    /// 
    public static string ActiveIf(this IHtmlHelper html, string controller) =>
        string.Equals(html.ViewData["ActiveMenu"] as string ?? html.ViewContext.RouteData.Values["controller"]?.ToString(),
                controller, StringComparison.OrdinalIgnoreCase)
            ? "active" : "";
}
