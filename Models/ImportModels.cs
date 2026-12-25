namespace QES.Models;

// Màn hình Upload File (/Import): import capacity / BOM theo 2 bước Preview (dryRun) → Confirm.

/// Loại file import: chỉ nhận "capacity" hoặc "bom".
public static class ImportTypes
{
    public const string Capacity = "capacity";
    public const string Bom = "bom";

    /// Chuẩn hóa về "capacity" | "bom"; giá trị khác → null.
    public static string? Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        Capacity => Capacity,
        Bom => Bom,
        _ => null,
    };

    public static string Label(string type) => type == Bom ? "BOM" : "Capacity";
}

/// Một cột của file mẫu tải về (appsettings.json "Import:Samples:{type}", theo thứ tự cột):
/// tên cột ở dòng tiêu đề và giá trị ở dòng mẫu.
public class ImportSampleColumn
{
    public string Column { get; set; } = "";
    public string? Sample { get; set; }
}

public record ImportError(int Row, string? Column, string Message);

/// Kết quả import capacity / BOM (kiểm tra hoặc ghi thật).
public class ImportResult
{
    public bool DryRun { get; set; }
    /// Số dòng dữ liệu trong file (không tính dòng tiêu đề và dòng trống).
    public int TotalRows { get; set; }
    public List<ImportError> Errors { get; set; } = [];
    /// Cách xử lý từng item có trong file, theo thứ tự trong file. Chỉ có khi file không lỗi.
    public List<ItemImportLine> ItemLines { get; set; } = [];
    /// Dấu của ItemLines (mã, cách xử lý, phiên bản): trang kiểm tra gửi kèm khi Xác nhận để so lại.
    public string? Plan { get; set; }
    /// Lúc Xác nhận, cách xử lý khác lúc kiểm tra (dữ liệu đã đổi) → không ghi gì.
    public bool PlanChanged { get; set; }
}

/// Cách xử lý một mã item, so với phiên bản mới nhất của mã đó.
public enum ItemImportAction
{
    /// Mã chưa có → tạo phiên bản 1.
    Created,
    /// Phiên bản mới nhất chưa tính, file khác dữ liệu đang có → sửa tại chỗ.
    Updated,
    /// Phiên bản mới nhất chưa tính, file giống dữ liệu đang có → không ghi.
    Unchanged,
    /// Phiên bản mới nhất đã tính (có results_cost) → luôn tạo phiên bản mới, kể cả khi file không đổi gì.
    NewRevision,
}

///
/// Một item trong file: mã, cách xử lý, phiên bản đang có (null khi tạo mới) → phiên bản sau khi import,
/// các chỗ khác (đã dịch, vd. "Metal005: 1.5 → 2 phút") so với phiên bản đang có.
///
public record ItemImportLine(string ItemNo, ItemImportAction Action, int? FromRevision, int Revision, List<string> Changes);

public class ImportIndexViewModel
{
    /// Tab đang mở: "capacity" | "bom".
    public string ActiveType { get; set; } = ImportTypes.Capacity;
    public int MaxFileSizeMB { get; set; }
}

/// Kết quả kiểm tra (dryRun) của file vừa upload.
public class ImportPreviewViewModel
{
    /// Số dòng lỗi tối đa hiển thị.
    public const int MaxErrorsShown = 500;

    /// Số dòng dữ liệu tối đa hiện trong bảng xem trước (dòng lỗi luôn được hiện thêm).
    public const int MaxPreviewRows = 500;

    public string Type { get; set; } = ImportTypes.Capacity;
    public string FileName { get; set; } = "";
    /// Guid (định dạng "N") của file tạm; null khi file có lỗi (đã xóa file tạm).
    public string? Token { get; set; }

    public ImportResult Result { get; set; } = new();

    public List<ImportError> Errors => Result.Errors;
    /// Số dòng dữ liệu trong file (không tính dòng tiêu đề và dòng trống).
    public int TotalRows => Result.TotalRows;
    public bool HasErrors => Errors.Count > 0;
    public string TypeLabel => ImportTypes.Label(Type);

    // ---------- Bảng xem trước nội dung file ----------

    /// Dòng tiêu đề của file (đã trim).
    public List<string> PreviewHeader { get; private set; } = [];
    /// Các dòng dữ liệu hiện trong bảng xem trước (bỏ dòng trống).
    public List<ImportPreviewRow> PreviewRows { get; private set; } = [];
    /// Tổng số dòng dữ liệu (không trống) trong file.
    public int PreviewTotalRows { get; private set; }

    /// 
    /// Dòng tiêu đề có lỗi (hoặc file rỗng) → service dừng trước khi kiểm tra dữ liệu,
    /// nên không thể đánh dấu từng dòng là hợp lệ.
    /// 
    public bool RowsValidated => !Errors.Any(e => e.Row <= 1);

    /// 
    /// Nội dung file để xem trước: cùng các dòng (đọc bằng <c>ImportService.ReadFileAsync</c>) đã đưa cho bước kiểm tra,
    /// cùng cách đánh số (dòng 1 = tiêu đề) nên số dòng khớp với <see cref="ImportError.Row"/>.
    /// Hiện <see cref="MaxPreviewRows"/> dòng đầu và mọi dòng có lỗi. Gọi sau khi đã có kết quả kiểm tra.
    /// 
    public void LoadPreview(List<List<string>> rows)
    {
        if (rows.Count == 0) return;

        PreviewHeader = rows[0].Select(h => h.Trim()).ToList();
        var errorRows = Errors.Select(e => e.Row).ToHashSet();
        var shown = 0;
        for (var r = 1; r < rows.Count; r++)
        {
            var cells = rows[r];
            if (cells.All(string.IsNullOrWhiteSpace)) continue;
            PreviewTotalRows++;

            var rowNo = r + 1;
            var inFirst = shown < MaxPreviewRows;
            if (inFirst) shown++;
            if (inFirst || errorRows.Contains(rowNo))
                PreviewRows.Add(new ImportPreviewRow(rowNo, cells.Select(c => c.Trim()).ToList()));
        }
    }
}

/// Một dòng dữ liệu của file: số dòng (như khi mở bằng Excel, dòng 1 = tiêu đề) và các ô.
public record ImportPreviewRow(int RowNo, List<string> Cells);
