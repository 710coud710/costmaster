namespace costmaster.DTOs.Import;

public class ImportFileForm
{
    /// <summary>File .csv (UTF-8).</summary>
    public IFormFile? File { get; set; }
}

public interface IImportResult
{
    List<ImportError> Errors { get; }
}

public class CapacityImportResult : IImportResult
{
    public bool DryRun { get; set; }
    public int TotalRows { get; set; }
    public List<string> Stations { get; set; } = [];
    public ItemImportCounts Items { get; set; } = new();
    public WoConfigImportCounts WoConfigs { get; set; } = new();
    public List<ImportError> Errors { get; set; } = [];
}

public class ItemImportCounts
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Unchanged { get; set; }
}

public class WoConfigImportCounts
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Deleted { get; set; }
    public int Unchanged { get; set; }
}

public record ImportError(int Row, string? Column, string Message);
