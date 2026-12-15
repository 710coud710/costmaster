namespace costmaster.DTOs.Import;

public class BomImportResult : IImportResult
{
    public bool DryRun { get; set; }
    public int TotalRows { get; set; }
    /// <summary>Số item (khác nhau) có trong file.</summary>
    public int Items { get; set; }
    public MaterialItemImportCounts MaterialItems { get; set; } = new();
    public List<ImportError> Errors { get; set; } = [];
}

public class MaterialItemImportCounts
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Deleted { get; set; }
    public int Unchanged { get; set; }
}
