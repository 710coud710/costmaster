using costmaster.DTOs.Import;

namespace costmaster.Services.Interfaces;

public interface ICapacityImportService
{
    /// <param name="rows">Các dòng của file (dòng 0 = tiêu đề), đọc bằng <see cref="ImportFileReader"/>.</param>
    Task<CapacityImportResult> ImportAsync(List<List<string>> rows, bool dryRun);
}
