using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace costmaster.Services;

/// <summary>File mẫu import (GET /Import/Sample): dòng tiêu đề + 1 dòng mẫu, dạng .xlsx (mặc định) hoặc .csv.</summary>
public static class ImportSampleBuilder
{
    /// <summary>Cột chữ (mã, tên): định dạng Text ("@") cả cột để Excel không đổi mã số thành số / bỏ số 0 đầu.</summary>
    private static readonly HashSet<string> TextColumns = new(
        ["name", "item_no", "dwg_no", "classify", "material_item", "material_name", "material_information"],
        StringComparer.OrdinalIgnoreCase);

    public static byte[] Xlsx(IReadOnlyList<string> header, IReadOnlyList<string> sample, string sheetName)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);

        for (var c = 0; c < header.Count; c++)
        {
            var col = ws.Column(c + 1);
            var isText = TextColumns.Contains(header[c]);
            if (isText) col.Style.NumberFormat.Format = "@";

            ws.Cell(1, c + 1).Value = header[c];
            var raw = c < sample.Count ? sample[c].Trim() : "";
            var cell = ws.Cell(2, c + 1);
            if (!isText && decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) cell.Value = n;
            else cell.Value = raw;
        }

        var head = ws.Range(1, 1, 1, Math.Max(header.Count, 1));
        head.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#F2F2F2"));
        ws.Columns(1, Math.Max(header.Count, 1)).AdjustToContents(1, 2, 8, 60);
        ws.SheetView.FreezeRows(1);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>CSV UTF-8 có BOM (Excel mở đúng tiếng Việt), ô có dấu phẩy / ngoặc kép / xuống dòng được bọc "".</summary>
    public static byte[] Csv(IReadOnlyList<string> header, IReadOnlyList<string> sample)
    {
        static string Line(IEnumerable<string> cells) => string.Join(",", cells.Select(Escape));
        static string Escape(string v) =>
            v.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;

        var text = Line(header) + "\r\n" + Line(sample) + "\r\n";
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];
    }
}
