using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ClosedXML.Excel;
using QES.Data;
using QES.Helpers;
using QES.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace QES.Services;

/// File import không đọc được (vd. .xlsx hỏng). Message hiển thị thẳng cho người dùng.
public class ImportFileFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// 
/// Màn hình Upload File: file tạm giữa 2 bước Preview → Confirm, đọc file .csv / .xlsx, file mẫu,
/// import capacity (item + wo_config) và import BOM (material_item).
/// 
public class ImportService(AppDbContext db, IStringLocalizer<SharedResource> L, IWebHostEnvironment env, IConfiguration config)
{
    /// Dung lượng file tối đa (MB), cấu hình Import:MaxFileSizeMB, mặc định 5.
    public int MaxFileSizeMB { get; } = MaxFileSizeMBOf(config);

    /// Thư mục gốc của app (chứa docs/ có file mẫu).
    private readonly string _contentRoot = env.ContentRootPath;

    public static int MaxFileSizeMBOf(IConfiguration config)
    {
        var mb = config.GetValue<int?>("Import:MaxFileSizeMB") ?? 5;
        return mb > 0 ? mb : 5;
    }

    // ==================== File tạm (giữa Preview và Confirm) ====================
    // {folder}/{guid:N}.csv hoặc .xlsx (giữ phần mở rộng để biết cách đọc). Token luôn là Guid và phần mở rộng chỉ lấy
    // từ danh sách cố định nên không thể trỏ ra ngoài thư mục tạm (chống path traversal).

    /// File tạm quá thời gian này bị coi là hết hạn và bị dọn.
    public static readonly TimeSpan TempMaxAge = TimeSpan.FromHours(1);

    private readonly string _tempFolder = Path.Combine(env.ContentRootPath,
        string.IsNullOrWhiteSpace(config["Import:TempFolder"]) ? "App_Data/uploads" : config["Import:TempFolder"]!);

    /// Lưu file upload, trả về token (Guid dạng "N"). <paramref name="extension"/> phải nằm trong <see cref="Extensions"/>.
    public async Task<string> SaveTempAsync(IFormFile file, string extension)
    {
        var ext = Extensions.FirstOrDefault(e => e.Equals(extension, StringComparison.OrdinalIgnoreCase))
                  ?? throw new ArgumentException($"Phần mở rộng không hỗ trợ: {extension}", nameof(extension));
        Directory.CreateDirectory(_tempFolder);
        var token = Guid.NewGuid().ToString("N");
        await using var fs = new FileStream(TempPath(token, ext), FileMode.CreateNew, FileAccess.Write);
        await file.CopyToAsync(fs);
        return token;
    }

    /// Đường dẫn file tạm còn hạn theo token; token sai định dạng / file không có / hết hạn → null.
    public string? FindTemp(string? token)
    {
        if (!Guid.TryParseExact(token, "N", out var guid)) return null;
        foreach (var ext in Extensions)
        {
            var path = TempPath(guid.ToString("N"), ext);
            if (!File.Exists(path)) continue;
            if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > TempMaxAge)
            {
                TryDelete(path);
                return null;
            }
            return path;
        }
        return null;
    }

    /// 
    /// Nhận file tạm để import thật: mở độc quyền (FileShare.None) và tự xóa khi đóng (DeleteOnClose),
    /// nên khi nhiều request Confirm cùng token chạy song song chỉ một request đọc được file.
    /// (File.Move không dùng được: trên Windows nhiều luồng cùng move một file vẫn có thể cùng "thành công".)
    /// Phần mở rộng của file: Path.GetExtension(stream.Name).
    /// Trả về null nếu token sai / file không còn / hết hạn / đang được request khác xử lý.
    /// 
    public FileStream? ClaimTemp(string? token)
    {
        var path = FindTemp(token);
        if (path is null) return null;
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 4096,
                FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        }
        catch (IOException) { return null; }                // đang được mở / vừa bị xóa
        catch (UnauthorizedAccessException) { return null; } // đang chờ xóa
    }

    /// Xóa file tạm theo token (bỏ qua token không hợp lệ).
    public void DeleteTemp(string? token)
    {
        if (!Guid.TryParseExact(token, "N", out var guid)) return;
        foreach (var ext in Extensions) TryDelete(TempPath(guid.ToString("N"), ext));
    }

    /// Xóa các file tạm cũ hơn <see cref="TempMaxAge"/>.
    public void CleanupExpiredTemp()
    {
        if (!Directory.Exists(_tempFolder)) return;
        var limit = DateTime.UtcNow - TempMaxAge;
        foreach (var ext in Extensions)
        foreach (var path in Directory.EnumerateFiles(_tempFolder, "*" + ext))
        {
            if (File.GetLastWriteTimeUtc(path) < limit) TryDelete(path);
        }
    }

    private string TempPath(string token, string ext) => Path.Combine(_tempFolder, token + ext);

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { /* đang bị khóa: lần dọn sau sẽ xóa */ }
        catch (UnauthorizedAccessException) { }
    }

    // ==================== Đọc file .csv / .xlsx ====================
    // Thành các dòng ô chữ, dòng 0 = tiêu đề. Chỉ số dòng + 1 = số dòng khi mở file bằng Excel (dòng trống vẫn giữ chỗ),
    // nên số dòng trong thông báo lỗi khớp với file.

    public const string Csv = ".csv";
    public const string Xlsx = ".xlsx";

    /// Phần mở rộng được chấp nhận (chữ thường).
    public static readonly IReadOnlyList<string> Extensions = [Csv, Xlsx];

    public static bool IsSupported(string? extension) =>
        extension is not null && Extensions.Contains(extension.ToLowerInvariant());

    public async Task<List<List<string>>> ReadFileAsync(Stream stream, string extension)
    {
        switch (extension.ToLowerInvariant())
        {
            case Csv:
                // UTF-8, nhận BOM (file CSV lưu từ Excel "CSV UTF-8").
                using (var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, leaveOpen: true))
                    return ParseCsv(await reader.ReadToEndAsync());
            case Xlsx:
                return ReadXlsx(stream);
            default:
                throw new ImportFileFormatException(L["Import.UnsupportedFormat"]);
        }
    }

    /// Parser CSV tối giản (RFC 4180): dấu phẩy, ngoặc kép, "" để escape, xuống dòng \n hoặc \r\n.
    public static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
                continue;
            }

            switch (c)
            {
                case '"': inQuotes = true; break;
                case ',': row.Add(field.ToString()); field.Clear(); break;
                case '\r': break;
                case '\n':
                    row.Add(field.ToString()); field.Clear();
                    rows.Add(row); row = [];
                    break;
                default: field.Append(c); break;
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }

    /// 
    /// Sheet đầu tiên, từ ô A1 đến dòng / cột cuối có dữ liệu.
    /// Số lấy theo giá trị thật trong ô (không theo định dạng hiển thị), dấu chấm thập phân: 1.5, 0.02438.
    /// Ô công thức lấy giá trị đã tính.
    /// 
    private List<List<string>> ReadXlsx(Stream stream)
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

    /// 
    /// Số Excel (double) → chữ, qua decimal (làm tròn 15 chữ số có nghĩa như Excel hiển thị) để bỏ sai số nhị phân:
    /// 0.1 + 0.2 → "0.3", 36729401 → "36729401".
    /// 
    private static string NumberText(double d)
    {
        try { return ((decimal)d).ToString(CultureInfo.InvariantCulture); }
        catch (OverflowException) { return d.ToString(CultureInfo.InvariantCulture); }
    }

    // ==================== File mẫu (GET /Import/Sample) ====================

    /// Cột chữ (mã, tên): định dạng Text ("@") cả cột để Excel không đổi mã số thành số / bỏ số 0 đầu.
    private static readonly HashSet<string> TextColumns = new(
        ["name", "item_no", "dwg_no", "classify", "material_item", "material_name", "material_information"],
        StringComparer.OrdinalIgnoreCase);

    /// 
    /// File mẫu: dòng tiêu đề + 1 dòng mẫu, lấy từ file cố định docs/{type}.csv. Mặc định .xlsx, <paramref name="format"/> = "csv" → .csv.
    /// Không có file mẫu → null.
    /// 
    public (byte[] Content, string ContentType, string FileName)? BuildSample(string type, string? format)
    {
        var path = Path.Combine(_contentRoot, "docs", $"{type}.csv");
        if (!File.Exists(path)) return null;

        var rows = ParseCsv(File.ReadAllText(path));
        if (rows.Count == 0) return null;
        var header = rows[0].Select(h => h.Trim()).ToList();
        var sample = rows.Skip(1).FirstOrDefault(r => !r.All(string.IsNullOrWhiteSpace)) ?? [];

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
            return (SampleCsv(header, sample), "text/csv", $"{type}.csv");
        return (SampleXlsx(header, sample, ImportTypes.Label(type)),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{type}.xlsx");
    }

    private static byte[] SampleXlsx(IReadOnlyList<string> header, IReadOnlyList<string> sample, string sheetName)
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

    /// CSV UTF-8 có BOM (Excel mở đúng tiếng Việt), ô có dấu phẩy / ngoặc kép / xuống dòng được bọc "".
    private static byte[] SampleCsv(IReadOnlyList<string> header, IReadOnlyList<string> sample)
    {
        static string Line(IEnumerable<string> cells) => string.Join(",", cells.Select(Escape));
        static string Escape(string v) =>
            v.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;

        var text = Line(header) + "\r\n" + Line(sample) + "\r\n";
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];
    }

    // ==================== Import chung ====================

    // Thông báo lỗi: không lặp lại tên cột (trang kiểm tra đã ghi "cột: ..."), giá trị đặt trong ngoặc kép.
    private string EmptyMessage => L["Import.CannotBeEmpty"];

    // Item nhiều phiên bản: mỗi mã item trong file so với phiên bản MỚI NHẤT của mã đó (upload luôn ghi vào phiên bản này):
    // - chưa có mã → tạo phiên bản 1;
    // - chưa tính → sửa tại chỗ nếu file khác dữ liệu đang có, giống thì không ghi;
    // - đã tính (có results_cost, kết quả cố định) → luôn tạo phiên bản mới, kể cả khi file không đổi gì (để tính lại).
    // Nên mỗi mã có tối đa 1 phiên bản chưa tính, và đó là phiên bản mới nhất.

    /// Phiên bản mới nhất của từng mã item (khóa không phân biệt hoa thường).
    private async Task<Dictionary<string, Item>> LatestItemsAsync(IEnumerable<string> itemNos)
    {
        var nos = itemNos.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return (await db.Items
                .Where(i => nos.Contains(i.ItemNo) && !db.Items.Any(n => n.ItemNo == i.ItemNo && n.Revision > i.Revision))
                .ToListAsync())
            .ToDictionary(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);
    }

    /// Id các item đã tính (có results_cost) trong <paramref name="itemIds"/>.
    private async Task<HashSet<int>> CalculatedAsync(List<int> itemIds) =>
        (await db.ResultCosts.Where(r => itemIds.Contains(r.ItemId)).Select(r => r.ItemId).ToListAsync()).ToHashSet();

    /// Cách xử lý một mã item so với phiên bản mới nhất <paramref name="current"/> (null = chưa có mã này).
    private static ItemImportLine Classify(string itemNo, Item? current, HashSet<int> calculated, List<string> changes) =>
        current is null ? new(itemNo, ItemImportAction.Created, null, 1, changes)
        : calculated.Contains(current.Id)
            ? new(current.ItemNo, ItemImportAction.NewRevision, current.Revision, current.Revision + 1, changes)
            : new(current.ItemNo, changes.Count > 0 ? ItemImportAction.Updated : ItemImportAction.Unchanged,
                current.Revision, current.Revision, changes);

    ///
    /// Ghi cách xử lý từng item và dấu của nó (mã, cách xử lý, phiên bản) vào kết quả. Trả về true nếu được ghi DB:
    /// không phải dryRun và cách xử lý giống lúc kiểm tra (<paramref name="expectedPlan"/>, trang kiểm tra gửi lên).
    /// Khác (vd. item vừa được tính, vừa có phiên bản mới từ lần upload khác) → PlanChanged, không ghi gì.
    ///
    private static bool SetPlan(ImportResult result, IEnumerable<ItemImportLine> lines, bool dryRun, string? expectedPlan)
    {
        result.ItemLines = lines.ToList();
        var text = string.Join("\n", result.ItemLines.Select(l => $"{l.ItemNo.ToUpperInvariant()}|{l.Action}|{l.FromRevision}|{l.Revision}"));
        result.Plan = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        if (dryRun) return false;
        result.PlanChanged = result.Plan != expectedPlan;
        return !result.PlanChanged;
    }

    // ==================== Import capacity → item, wo_config ====================

    // Các cột cố định; mọi cột khác trong header là station_code.
    private static readonly HashSet<string> CapacityFixedColumns =
        new(["no", "name", "item_no", "dwg_no", "total_h", "classify"], StringComparer.OrdinalIgnoreCase);

    private const decimal MaxTime = 999999.9999m; // DECIMAL(10,4)

    private record StationColumn(int Index, string Code, Station Station);
    private record CapacityRow(int RowNo, string ItemNo, string DwgNo, Dictionary<int, decimal> Times);

    /// <param name="rows">Các dòng của file (dòng 0 = tiêu đề), đọc bằng <see cref="ReadFileAsync"/>.</param>
    /// <param name="dryRun">true = chỉ kiểm tra và xếp cách xử lý từng item, không ghi gì.</param>
    /// <param name="expectedPlan">Ghi thật: <see cref="ImportResult.Plan"/> lúc kiểm tra; cách xử lý khác đi → không ghi gì.</param>
    public async Task<ImportResult> ImportCapacityAsync(List<List<string>> rows, bool dryRun, string? expectedPlan = null)
    {
        var result = new ImportResult { DryRun = dryRun };
        var errors = result.Errors;

        if (rows.Count == 0)
        {
            errors.Add(new ImportError(1, null, L["Import.FileEmpty"]));
            return result;
        }

        // ---------- Header ----------
        var header = rows[0].Select(h => h.Trim()).ToList();
        int itemNoIdx = header.FindIndex(h => h.Equals("item_no", StringComparison.OrdinalIgnoreCase));
        int dwgNoIdx = header.FindIndex(h => h.Equals("dwg_no", StringComparison.OrdinalIgnoreCase));
        if (itemNoIdx < 0) errors.Add(new ImportError(1, null, L["Import.MissingColumn", "item_no"]));
        if (dwgNoIdx < 0) errors.Add(new ImportError(1, null, L["Import.MissingColumn", "dwg_no"]));

        var stationHeaders = header
            .Select((code, idx) => (code, idx))
            .Where(h => h.code.Length > 0 && !CapacityFixedColumns.Contains(h.code))
            .ToList();

        foreach (var dup in stationHeaders.GroupBy(h => h.code, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            errors.Add(new ImportError(1, dup.Key, L["Import.DuplicateColumn"]));

        // Danh sách trạm ít dòng → lấy hết: vừa tra cột trạm trong file, vừa kiểm tra file có đủ cột các trạm đang hoạt động.
        var allStations = await db.Stations.AsNoTracking().ToListAsync();
        var stationsByCode = allStations.ToDictionary(s => s.StationCode, StringComparer.OrdinalIgnoreCase);

        var stationCols = new List<StationColumn>();
        foreach (var (code, idx) in stationHeaders)
        {
            if (stationsByCode.TryGetValue(code, out var st)) stationCols.Add(new StationColumn(idx, st.StationCode, st));
            else errors.Add(new ImportError(1, code, L["Import.UnknownStation"]));
        }

        // File phải đủ cột của mọi trạm đang hoạt động (Metal002 ... Metal024); cột trạm ngưng hoạt động không bắt buộc.
        var present = stationHeaders.Select(h => h.code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = allStations.Where(s => s.IsActive && !present.Contains(s.StationCode))
            .Select(s => s.StationCode).Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (missing.Count > 0)
            errors.Add(new ImportError(1, null, L["Import.MissingStationColumns", string.Join(", ", missing.Select(c => $"\"{c}\""))]));

        if (errors.Count > 0) return result;

        // ---------- Dữ liệu ----------
        var parsed = new List<CapacityRow>();
        var seenItemNo = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var r = 1; r < rows.Count; r++)
        {
            var cells = rows[r];
            var rowNo = r + 1;
            string Cell(int i) => i < cells.Count ? cells[i].Trim() : "";

            if (cells.All(c => string.IsNullOrWhiteSpace(c))) continue;
            result.TotalRows++;

            var itemNo = Cell(itemNoIdx);
            var dwgNo = Cell(dwgNoIdx);
            var rowOk = true;

            if (itemNo.Length == 0) { errors.Add(new ImportError(rowNo, "item_no", EmptyMessage)); rowOk = false; }
            else if (itemNo.Length > 50) { errors.Add(new ImportError(rowNo, "item_no", L["Import.TooLong", 50])); rowOk = false; }
            else if (seenItemNo.TryGetValue(itemNo, out var firstRow))
            { errors.Add(new ImportError(rowNo, "item_no", L["Import.DuplicateOfRow", itemNo, firstRow])); rowOk = false; }
            else seenItemNo[itemNo] = rowNo;

            if (dwgNo.Length == 0) { errors.Add(new ImportError(rowNo, "dwg_no", EmptyMessage)); rowOk = false; }
            else if (dwgNo.Length > 50) { errors.Add(new ImportError(rowNo, "dwg_no", L["Import.TooLong", 50])); rowOk = false; }

            var times = new Dictionary<int, decimal>();
            foreach (var col in stationCols)
            {
                var raw = Cell(col.Index);
                if (raw.Length == 0)
                {
                    // Trạm đang hoạt động phải có giá trị (0 = item không đi qua trạm); trạm ngưng hoạt động được để trống.
                    if (col.Station.IsActive)
                    { errors.Add(new ImportError(rowNo, col.Code, EmptyMessage)); rowOk = false; }
                    continue;
                }

                if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                { errors.Add(new ImportError(rowNo, col.Code, L["Import.NotNumber", raw])); rowOk = false; continue; }
                if (v < 0)
                { errors.Add(new ImportError(rowNo, col.Code, L["Import.Negative", raw])); rowOk = false; continue; }
                if (v == 0) continue;
                if (v > MaxTime || decimal.Round(v, 4) != v)
                { errors.Add(new ImportError(rowNo, col.Code, L["Import.TimeOutOfRange", raw, MaxTime, 4])); rowOk = false; continue; }
                if (!col.Station.IsActive)
                { errors.Add(new ImportError(rowNo, col.Code, L["Import.StationInactive"])); rowOk = false; continue; }

                times[col.Station.Id] = v;
            }

            if (rowOk) parsed.Add(new CapacityRow(rowNo, itemNo, dwgNo, times));
        }

        // File chỉ có header: không có gì để import → báo lỗi thay vì "thành công 0 dòng".
        if (result.TotalRows == 0) errors.Add(new ImportError(1, null, L["Import.NoDataRows"]));
        if (errors.Count > 0) return result;

        // ---------- So sánh với phiên bản mới nhất của từng mã item ----------
        var latest = await LatestItemsAsync(parsed.Select(p => p.ItemNo));
        var latestIds = latest.Values.Select(i => i.Id).ToList();
        var calculated = await CalculatedAsync(latestIds);
        // Mọi công đoạn của phiên bản đang có: so / đồng bộ ở các trạm có cột trong file, chép các trạm còn lại sang phiên bản mới.
        var configsByItem = (await db.WoConfigs.Where(w => latestIds.Contains(w.ItemId)).ToListAsync()).ToLookup(w => w.ItemId);
        var inFile = stationCols.Select(c => c.Station.Id).ToHashSet();

        var plan = new List<(CapacityRow Row, Item? Current, ItemImportLine Line)>();
        foreach (var p in parsed)
        {
            var changes = new List<string>();
            if (latest.TryGetValue(p.ItemNo, out var cur))
            {
                if (cur.DwgNo != p.DwgNo) changes.Add(L["Import.ChangeDwgNo", cur.DwgNo ?? "", p.DwgNo]);
                var had = configsByItem[cur.Id].Where(w => inFile.Contains(w.StationId)).ToDictionary(w => w.StationId, w => w.Time);
                foreach (var c in stationCols)
                {
                    var has = had.TryGetValue(c.Station.Id, out var a);
                    var want = p.Times.TryGetValue(c.Station.Id, out var b);
                    if (has && want && a != b) changes.Add(L["Import.ChangeTime", c.Code, Fmt.Num(a), Fmt.Num(b)]);
                    else if (want && !has) changes.Add(L["Import.ChangeStationAdded", c.Code, Fmt.Num(b)]);
                    else if (has && !want) changes.Add(L["Import.ChangeStationRemoved", c.Code, Fmt.Num(a)]);
                }
            }
            plan.Add((p, cur, Classify(p.ItemNo, cur, calculated, changes)));
        }

        if (!SetPlan(result, plan.Select(x => x.Line), dryRun, expectedPlan)) return result;

        // ---------- Ghi, một transaction ----------
        await using var tx = await db.Database.BeginTransactionAsync();

        // Item: tạo phiên bản 1 / phiên bản mới, hoặc sửa dwg_no tại chỗ. Không đổi → không ghi.
        var target = new Dictionary<CapacityRow, Item>();
        foreach (var (p, cur, line) in plan)
        {
            switch (line.Action)
            {
                case ItemImportAction.Created:
                    target[p] = db.Items.Add(new Item { ItemNo = p.ItemNo, DwgNo = p.DwgNo }).Entity;
                    break;
                case ItemImportAction.NewRevision:
                    target[p] = db.Items.Add(new Item
                    {
                        ItemNo = cur!.ItemNo, Revision = line.Revision, DwgNo = p.DwgNo, Description = cur.Description,
                    }).Entity;
                    break;
                case ItemImportAction.Updated:
                    cur!.DwgNo = p.DwgNo;
                    target[p] = cur;
                    break;
            }
        }
        await db.SaveChangesAsync(); // để có Id cho item mới

        var sourceIds = plan.Where(x => x.Line.Action == ItemImportAction.NewRevision).Select(x => x.Current!.Id).ToList();
        var materialsBySource = (await db.MaterialItems.AsNoTracking().Where(m => sourceIds.Contains(m.ItemId)).ToListAsync())
            .ToLookup(m => m.ItemId);

        foreach (var (p, cur, line) in plan)
        {
            if (!target.TryGetValue(p, out var item)) continue;

            if (line.Action == ItemImportAction.Updated)
            {
                // Đồng bộ công đoạn tại các trạm có cột trong file; công đoạn ở trạm không có cột (đang ngưng) giữ nguyên.
                var current = configsByItem[item.Id].Where(w => inFile.Contains(w.StationId)).ToDictionary(w => w.StationId);
                foreach (var stationId in inFile)
                {
                    var has = current.TryGetValue(stationId, out var cfg);
                    var want = p.Times.TryGetValue(stationId, out var time);
                    if (want && !has) db.WoConfigs.Add(new WoConfig { ItemId = item.Id, StationId = stationId, Time = time });
                    else if (want) cfg!.Time = time;
                    else if (has) db.WoConfigs.Remove(cfg!);
                }
                continue;
            }

            // Phiên bản 1 / phiên bản mới: công đoạn theo file. Phiên bản mới chép thêm từ phiên bản trước
            // công đoạn ở trạm không có cột trong file và toàn bộ vật tư.
            foreach (var (stationId, time) in p.Times)
                db.WoConfigs.Add(new WoConfig { ItemId = item.Id, StationId = stationId, Time = time });
            if (line.Action == ItemImportAction.NewRevision)
            {
                foreach (var w in configsByItem[cur!.Id].Where(w => !inFile.Contains(w.StationId)))
                    db.WoConfigs.Add(new WoConfig { ItemId = item.Id, StationId = w.StationId, Time = w.Time });
                foreach (var m in materialsBySource[cur.Id])
                    db.MaterialItems.Add(new MaterialItem { ItemId = item.Id, MaterialNo = m.MaterialNo, Weight = m.Weight, Bom = m.Bom });
            }
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    }

    // ==================== Import BOM → material_item ====================
    // Mỗi dòng là một vật tư của item. Item phải đã có (tạo từ file capacity), tra phiên bản mới nhất theo item_no + dwg_no.

    // Header phải đủ các cột này. Riêng giá trị weight được để trống (vd. vật tư phụ như tán, ốc không có khối lượng phôi).
    private static readonly string[] BomRequiredColumns = ["item_no", "dwg_no", "material_item", "weight", "bom"];
    private const decimal MaxBomValue = 999999999999.999999m; // DECIMAL(18,6)
    private const int MaxBomScale = 6;

    private record BomRow(int RowNo, Item Item, string MaterialNo, decimal? Weight, decimal Bom);

    /// <param name="rows">Các dòng của file (dòng 0 = tiêu đề), đọc bằng <see cref="ReadFileAsync"/>.</param>
    /// <param name="dryRun">true = chỉ kiểm tra và xếp cách xử lý từng item, không ghi gì.</param>
    /// <param name="expectedPlan">Ghi thật: <see cref="ImportResult.Plan"/> lúc kiểm tra; cách xử lý khác đi → không ghi gì.</param>
    public async Task<ImportResult> ImportBomAsync(List<List<string>> rows, bool dryRun, string? expectedPlan = null)
    {
        var result = new ImportResult { DryRun = dryRun };
        var errors = result.Errors;

        if (rows.Count == 0)
        {
            errors.Add(new ImportError(1, null, L["Import.FileEmpty"]));
            return result;
        }

        // ---------- Header ----------
        var header = rows[0].Select(h => h.Trim()).ToList();
        var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in BomRequiredColumns)
        {
            var idx = header.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) errors.Add(new ImportError(1, null, L["Import.MissingColumn", name]));
            else col[name] = idx;
        }
        if (errors.Count > 0) return result;

        // ---------- Tra item ----------
        var dataRows = rows.Skip(1)
            .Select((cells, i) => (cells, rowNo: i + 2))
            .Where(r => !r.cells.All(string.IsNullOrWhiteSpace))
            .ToList();
        result.TotalRows = dataRows.Count;

        // File chỉ có header: không có gì để import → báo lỗi thay vì "thành công 0 dòng".
        if (dataRows.Count == 0)
        {
            errors.Add(new ImportError(1, null, L["Import.NoDataRows"]));
            return result;
        }

        string Cell(List<string> cells, string name) => col[name] < cells.Count ? cells[col[name]].Trim() : "";

        var items = await LatestItemsAsync(dataRows.Select(r => Cell(r.cells, "item_no")).Where(x => x.Length > 0));

        // ---------- Dữ liệu ----------
        var parsed = new List<BomRow>();
        var seen = new Dictionary<(int, string), int>();

        foreach (var (cells, rowNo) in dataRows)
        {
            var itemNo = Cell(cells, "item_no");
            var dwgNo = Cell(cells, "dwg_no");
            var materialNo = Cell(cells, "material_item");
            var ok = true;

            Item? item = null;
            if (itemNo.Length == 0)
            { errors.Add(new ImportError(rowNo, "item_no", EmptyMessage)); ok = false; }
            else if (!items.TryGetValue(itemNo, out item))
            { errors.Add(new ImportError(rowNo, "item_no", L["Import.ItemNotFound", itemNo])); ok = false; }

            if (dwgNo.Length == 0)
            { errors.Add(new ImportError(rowNo, "dwg_no", EmptyMessage)); ok = false; }
            else if (item != null && !string.Equals(dwgNo, item.DwgNo, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(new ImportError(rowNo, "dwg_no", string.IsNullOrEmpty(item.DwgNo)
                    ? L["Import.DwgNoMissingOnItem", dwgNo, itemNo]
                    : L["Import.DwgNoMismatch", dwgNo, itemNo, item.DwgNo]));
                ok = false;
            }

            if (materialNo.Length == 0)
            { errors.Add(new ImportError(rowNo, "material_item", EmptyMessage)); ok = false; }
            else if (materialNo.Length > 50)
            { errors.Add(new ImportError(rowNo, "material_item", L["Import.TooLong", 50])); ok = false; }
            else if (item != null)
            {
                if (seen.TryGetValue((item.Id, materialNo.ToUpperInvariant()), out var first))
                { errors.Add(new ImportError(rowNo, "material_item", L["Import.DuplicateMaterial", materialNo, first, itemNo])); ok = false; }
                else seen[(item.Id, materialNo.ToUpperInvariant())] = rowNo;
            }

            var weight = ParseNumber(Cell(cells, "weight"), "weight", rowNo, errors, ref ok, required: false);
            var bom = ParseNumber(Cell(cells, "bom"), "bom", rowNo, errors, ref ok);

            if (ok) parsed.Add(new BomRow(rowNo, item!, materialNo, weight, bom!.Value));
        }

        if (errors.Count > 0) return result;

        // ---------- So sánh với phiên bản mới nhất của từng item ----------
        var groups = parsed.GroupBy(p => p.Item.Id).ToList(); // theo thứ tự xuất hiện trong file
        var itemIds = groups.Select(g => g.Key).ToList();
        var calculated = await CalculatedAsync(itemIds);
        var existingByItem = (await db.MaterialItems.Where(m => itemIds.Contains(m.ItemId)).ToListAsync()).ToLookup(m => m.ItemId);
        string Value(decimal? v) => v is null ? L["Common.Empty"].Value : Fmt.Num(v);

        var plan = new List<(Item Current, List<BomRow> Rows, ItemImportLine Line)>();
        foreach (var g in groups)
        {
            var cur = g.First().Item;
            var had = existingByItem[cur.Id].ToDictionary(m => m.MaterialNo.ToUpperInvariant());
            var changes = new List<string>();
            foreach (var p in g)
            {
                if (!had.TryGetValue(p.MaterialNo.ToUpperInvariant(), out var m))
                { changes.Add(L["Import.ChangeMaterialAdded", p.MaterialNo]); continue; }
                // Chỉ khác hoa / thường vẫn là cùng vật tư, material_no đổi theo file.
                if (m.MaterialNo != p.MaterialNo) changes.Add(L["Import.ChangeMaterialNo", m.MaterialNo, p.MaterialNo]);
                if (m.Weight != p.Weight) changes.Add(L["Import.ChangeWeight", p.MaterialNo, Value(m.Weight), Value(p.Weight)]);
                if (m.Bom != p.Bom) changes.Add(L["Import.ChangeBom", p.MaterialNo, Value(m.Bom), Value(p.Bom)]);
            }
            var inFile = g.Select(p => p.MaterialNo.ToUpperInvariant()).ToHashSet();
            foreach (var m in existingByItem[cur.Id].Where(m => !inFile.Contains(m.MaterialNo.ToUpperInvariant())))
                changes.Add(L["Import.ChangeMaterialRemoved", m.MaterialNo]);
            plan.Add((cur, g.ToList(), Classify(cur.ItemNo, cur, calculated, changes)));
        }

        if (!SetPlan(result, plan.Select(x => x.Line), dryRun, expectedPlan)) return result;

        // ---------- Ghi, một transaction ----------
        await using var tx = await db.Database.BeginTransactionAsync();

        var newRevisions = new List<(Item Item, Item Source, List<BomRow> Rows)>();
        foreach (var (cur, fileRows, line) in plan)
        {
            if (line.Action == ItemImportAction.Updated)
            {
                // Sửa tại chỗ: vật tư mới → thêm, đã có → cập nhật, không còn trong file → xóa.
                var had = existingByItem[cur.Id].ToDictionary(m => m.MaterialNo.ToUpperInvariant());
                foreach (var p in fileRows)
                {
                    if (had.Remove(p.MaterialNo.ToUpperInvariant(), out var m))
                    {
                        m.MaterialNo = p.MaterialNo;
                        m.Weight = p.Weight;
                        m.Bom = p.Bom;
                    }
                    else db.MaterialItems.Add(new MaterialItem { ItemId = cur.Id, MaterialNo = p.MaterialNo, Weight = p.Weight, Bom = p.Bom });
                }
                db.MaterialItems.RemoveRange(had.Values);
            }
            else if (line.Action == ItemImportAction.NewRevision)
            {
                // Phiên bản mới: vật tư theo file; dwg_no, description và mọi công đoạn chép từ phiên bản trước.
                var item = db.Items.Add(new Item
                {
                    ItemNo = cur.ItemNo, Revision = line.Revision, DwgNo = cur.DwgNo, Description = cur.Description,
                }).Entity;
                newRevisions.Add((item, cur, fileRows));
            }
        }
        await db.SaveChangesAsync(); // để có Id cho phiên bản mới

        var sourceIds = newRevisions.Select(x => x.Source.Id).ToList();
        var configsBySource = (await db.WoConfigs.AsNoTracking().Where(w => sourceIds.Contains(w.ItemId)).ToListAsync())
            .ToLookup(w => w.ItemId);
        foreach (var (item, source, fileRows) in newRevisions)
        {
            foreach (var w in configsBySource[source.Id])
                db.WoConfigs.Add(new WoConfig { ItemId = item.Id, StationId = w.StationId, Time = w.Time });
            foreach (var p in fileRows)
                db.MaterialItems.Add(new MaterialItem { ItemId = item.Id, MaterialNo = p.MaterialNo, Weight = p.Weight, Bom = p.Bom });
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    }

    /// 
    /// Số ≥ 0, tối đa 6 chữ số thập phân. Ô trống: <paramref name="required"/> (bom) → lỗi; không bắt buộc (weight) → null.
    /// Không phải số / âm / quá giới hạn → lỗi, trả về null.
    /// 
    private decimal? ParseNumber(string raw, string column, int rowNo, List<ImportError> errors, ref bool ok, bool required = true)
    {
        if (raw.Length == 0)
        {
            if (required) { errors.Add(new ImportError(rowNo, column, EmptyMessage)); ok = false; }
            return null;
        }
        if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
        { errors.Add(new ImportError(rowNo, column, L["Import.NotNumber", raw])); ok = false; return null; }
        if (v < 0)
        { errors.Add(new ImportError(rowNo, column, L["Import.Negative", raw])); ok = false; return null; }
        if (v > MaxBomValue || decimal.Round(v, MaxBomScale) != v)
        { errors.Add(new ImportError(rowNo, column, L["Import.NumberOutOfRange", raw, MaxBomScale])); ok = false; return null; }
        return v;
    }
}
