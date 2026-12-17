using costmaster.ViewModels.Shared;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using System.Text.Encodings.Web;

namespace costmaster.Helpers;

public static class HtmlHelpers
{
    /// <summary>
    /// Tiêu đề cột có thể bấm để sắp xếp. Bấm lần 1: tăng dần, lần 2: giảm dần. Luôn quay về trang 1.
    /// Dùng trong &lt;th&gt;: @Html.SortHeader(Model.State, "Item No", "itemNo")
    /// </summary>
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

    /// <summary>
    /// "active" nếu menu hiện tại trùng tên (dùng cho menu sidebar). Menu hiện tại = ViewData["ActiveMenu"] nếu trang
    /// chỉ định (vd. /Bom/Result mở từ Lịch sử → "History"), không thì là controller hiện tại.
    /// </summary>
    public static string ActiveIf(this IHtmlHelper html, string controller) =>
        string.Equals(html.ViewData["ActiveMenu"] as string ?? html.ViewContext.RouteData.Values["controller"]?.ToString(),
                controller, StringComparison.OrdinalIgnoreCase)
            ? "active" : "";
}
