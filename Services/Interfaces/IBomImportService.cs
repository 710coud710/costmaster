using costmaster.DTOs.Import;

namespace costmaster.Services.Interfaces;

public interface IBomImportService
{
    Task<BomImportResult> ImportAsync(Stream csv, bool dryRun);
}
