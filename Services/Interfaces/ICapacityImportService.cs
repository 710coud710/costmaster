using costmaster.DTOs.Import;

namespace costmaster.Services.Interfaces;

public interface ICapacityImportService
{
    Task<CapacityImportResult> ImportAsync(Stream csv, bool dryRun);
}
