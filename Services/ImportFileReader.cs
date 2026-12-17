using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

/// <summary>File import không đọc được (vd. .xlsx hỏng). Message hiển thị thẳng cho người dùng.</summary>
public class ImportFileFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Đọc file import (.csv hoặc .xlsx) thành các dòng ô chữ, dòng 0 = tiêu đề.
/// Chỉ số dòng + 1 = số dòng khi mở file bằng Excel (dòng trống vẫn giữ chỗ), nên số dòng trong thông báo lỗi khớp với file.
/// </summary>
public static class ImportFileReader
{
    public const string Csv = ".csv";
    public const string Xlsx = ".xlsx";

    /// <summary>Phần mở rộng được chấp nhận (chữ thường).</summary>
    public static readonly IReadOnlyList<string> Extensions = [Csv, Xlsx];

    public static bool IsSupported(string? extension) =>
        extension is not null && Extensions.Contains(extension.ToLowerInvariant());

    /// <param name="L">Bản dịch cho thông báo lỗi của <see cref="ImportFileFormatException"/>.</param>
    public static async Task<List<List<string>>> ReadAsync(Stream stream, string extension, IStringLocalizer L)
    {
        switch (extension.ToLowerInvariant())
        {
            case Csv:
                // UTF-8, nhận BOM (file CSV lưu từ Excel "CSV UTF-8").
                using (var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, leaveOpen: true))
                    return CsvParser.Parse(await reader.ReadToEndAsync());
            case Xlsx:
                return ReadXlsx(stream, L);
            default:
                throw new ImportFileFormatException(L["Import.UnsupportedFormat"]);
        }
    }

    /// <summary>
    /// Sheet đầu tiên, từ ô A1 đến dòng / cột cuối có dữ liệu.
    /// Số lấy theo giá trị thật trong ô (không theo định dạng hiển thị), dấu chấm thập phân: 1.5, 0.02438.
    /// Ô công thức lấy giá trị đã tính.
    /// </summary>
    private static List<List<string>> ReadXlsx(Stream stream, IStringLocalizer L)
    {
        XLWorkbook wb;
        try { wb = new XLWorkbook(stream); }
        catch (Exception ex)
        {
            throw new ImportFileFormatException(L["Import.ExcelUnreadable"], ex);
        }

        using (wb)
        {
            var ws = wb.Worksheets.FirstOrDefault();
            var lastRow = ws?.LastRowUsed()?.RowNumber() ?? 0;
            var lastCol = ws?.LastColumnUsed()?.ColumnNumber() ?? 0;
            var rows = new List<List<string>>(lastRow);
            for (var r = 1; r <= lastRow; r++)
            {
                var cells = new List<string>(lastCol);
                for (var c = 1; c <= lastCol; c++) cells.Add(CellText(ws!.Cell(r, c)));
                rows.Add(cells);
            }
            return rows;
        }
    }

    private static string CellText(IXLCell cell)
    {
        XLCellValue v;
        try { v = cell.Value; }
        catch { return cell.CachedValue.ToString(CultureInfo.InvariantCulture); } // công thức không tính lại được → giá trị lưu sẵn

        // Ô công thức chưa có giá trị lưu sẵn (file tạo bằng công cụ khác Excel) → tự tính;
        // không tính được thì trả về chính công thức để bị báo lỗi "không phải số" thay vì im lặng thành ô trống.
        if (v.IsBlank && cell.HasFormula)
        {
            try { v = cell.Worksheet.Evaluate(cell.FormulaA1, cell.Address.ToString()); }
            catch { return "=" + cell.FormulaA1; }
        }

        return v.Type switch
        {
            XLDataType.Blank => "",
            XLDataType.Text => v.GetText(),
            XLDataType.Number => NumberText(v.GetNumber()),
            XLDataType.Boolean => v.GetBoolean() ? "TRUE" : "FALSE",
            XLDataType.DateTime => v.GetDateTime().ToString(
                v.GetDateTime().TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            XLDataType.TimeSpan => v.GetTimeSpan().ToString("c", CultureInfo.InvariantCulture),
            _ => v.ToString(CultureInfo.InvariantCulture), // lỗi công thức: #DIV/0!, #N/A ...
        };
    }

    /// <summary>
    /// Số Excel (double) → chữ, qua decimal (làm tròn 15 chữ số có nghĩa như Excel hiển thị) để bỏ sai số nhị phân:
    /// 0.1 + 0.2 → "0.3", 36729401 → "36729401".
    /// </summary>
    private static string NumberText(double d)
    {
        try { return ((decimal)d).ToString(CultureInfo.InvariantCulture); }
        catch (OverflowException) { return d.ToString(CultureInfo.InvariantCulture); }
    }
}
