using costmaster.DTOs.Common;
using costmaster.DTOs.Stations;

namespace costmaster.Services.Interfaces;

public interface IStationService
{
    Task<PagedResult<StationDto>> GetListAsync(StationQuery q);
    Task<StationDto> GetByIdAsync(int id);
    Task<StationDto> CreateAsync(StationRequest req);
    Task<StationDto> UpdateAsync(int id, StationRequest req);
    Task<StationDto> SetActiveAsync(int id, bool isActive);
    Task<StationDto> SetCostAsync(int id, decimal? cost);
    Task DeleteAsync(int id);
}
