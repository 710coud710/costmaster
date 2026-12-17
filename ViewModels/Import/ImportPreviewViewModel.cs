using costmaster.DTOs.Import;
using costmaster.Services;

namespace costmaster.ViewModels.Import;

/// <summary>Kết quả kiểm tra (dryRun) của file vừa upload.</summary>
public class ImportPreviewViewModel
{
    /// <summary>Số dòng lỗi tối đa hiển thị.</summary>
    public const int MaxErrorsShown = 500;

    /// <summary>Số dòng dữ liệu tối đa hiện trong bảng xem trước (dòng lỗi luôn được hiện thêm).</summary>
    public const int MaxPreviewRows = 500;

    public string Type { get; set; } = ImportTypes.Capacity;
    public string FileName { get; set; } = "";
    /// <summary>Guid (định dạng "N") của file tạm; null khi file có lỗi (đã xóa file tạm).</summary>
    public string? Token { get; set; }

    public CapacityImportResult? Capacity { get; set; }
    public BomImportResult? Bom { get; set; }

    public List<ImportError> Errors => (Capacity as IImportResult ?? Bom)?.Errors ?? new List<ImportError>();
    /// <summary>Số dòng dữ liệu trong file (không tính dòng tiêu đề và dòng trống).</summary>
    public int TotalRows => Capacity?.TotalRows ?? Bom?.TotalRows ?? 0;
    public bool HasErrors => Errors.Count > 0;
    public string TypeLabel => ImportTypes.Label(Type);

    // ---------- Bảng xem trước nội dung file ----------

    /// <summary>Dòng tiêu đề của file (đã trim).</summary>
    public List<string> PreviewHeader { get; private set; } = [];
    /// <summary>Các dòng dữ liệu hiện trong bảng xem trước (bỏ dòng trống).</summary>
    public List<ImportPreviewRow> PreviewRows { get; private set; } = [];
    /// <summary>Tổng số dòng dữ liệu (không trống) trong file.</summary>
    public int PreviewTotalRows { get; private set; }

    /// <summary>
    /// Dòng tiêu đề có lỗi (hoặc file rỗng) → service dừng trước khi kiểm tra dữ liệu,
    /// nên không thể đánh dấu từng dòng là hợp lệ.
    /// </summary>
    public bool RowsValidated => !Errors.Any(e => e.Row <= 1);

    /// <summary>
    /// Nội dung file để xem trước: cùng các dòng (đọc bằng <see cref="ImportFileReader"/>) đã đưa cho service import,
    /// cùng cách đánh số (dòng 1 = tiêu đề) nên số dòng khớp với <see cref="ImportError.Row"/>.
    /// Hiện <see cref="MaxPreviewRows"/> dòng đầu và mọi dòng có lỗi. Gọi sau khi đã có kết quả kiểm tra.
    /// </summary>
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

/// <summary>Một dòng dữ liệu của file: số dòng (như khi mở bằng Excel, dòng 1 = tiêu đề) và các ô.</summary>
public record ImportPreviewRow(int RowNo, List<string> Cells);
