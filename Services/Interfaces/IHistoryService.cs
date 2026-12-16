using costmaster.DTOs.Common;
using costmaster.DTOs.History;

namespace costmaster.Services.Interfaces;

public interface IHistoryService
{
    /// <summary>Kết quả đã tính (results_cost JOIN item): tìm kiếm, lọc theo ngày tính, sắp xếp, phân trang.</summary>
    Task<PagedResult<HistoryRowDto>> GetListAsync(HistoryQuery q);
}
