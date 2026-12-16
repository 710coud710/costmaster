using costmaster.DTOs.Import;

namespace costmaster.ViewModels.Import;

/// <summary>Kết quả kiểm tra (dryRun) của file vừa upload.</summary>
public class ImportPreviewViewModel
{
    /// <summary>Số dòng lỗi tối đa hiển thị.</summary>
    public const int MaxErrorsShown = 500;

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
}
