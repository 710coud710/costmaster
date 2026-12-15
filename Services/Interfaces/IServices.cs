using costmaster.DTOs.Common;
using costmaster.DTOs.Import;
using costmaster.DTOs.Items;
using costmaster.DTOs.MaterialItems;
using costmaster.DTOs.Stations;
using costmaster.DTOs.WoConfigs;

namespace costmaster.Services.Interfaces;

public interface IItemService
{
    Task<PagedResult<ItemDto>> GetListAsync(QueryParams q);
    Task<ItemDto> GetByIdAsync(int id);
    Task<ItemDto> CreateAsync(ItemRequest req);
    Task<ItemDto> UpdateAsync(int id, ItemRequest req);
    Task DeleteAsync(int id);
}

public interface IMaterialItemService
{
    Task<PagedResult<MaterialItemDto>> GetListAsync(MaterialItemQuery q);
    Task<List<MaterialItemDto>> GetByItemAsync(int itemId);
    Task<MaterialItemDto> GetByIdAsync(int id);
    Task<MaterialItemDto> CreateAsync(MaterialItemRequest req);
    Task<MaterialItemDto> UpdateAsync(int id, MaterialItemRequest req);
    Task DeleteAsync(int id);
}

public interface IStationService
{
    Task<PagedResult<StationDto>> GetListAsync(StationQuery q);
    Task<StationDto> GetByIdAsync(int id);
    Task<StationDto> CreateAsync(StationRequest req);
    Task<StationDto> UpdateAsync(int id, StationRequest req);
    Task<StationDto> SetActiveAsync(int id, bool isActive);
    Task DeleteAsync(int id);
}

public interface ICapacityImportService
{
    Task<CapacityImportResult> ImportAsync(Stream csv, bool dryRun);
}

public interface IBomImportService
{
    Task<BomImportResult> ImportAsync(Stream csv, bool dryRun);
}

public interface IWoConfigService
{
    Task<PagedResult<WoConfigDto>> GetListAsync(WoConfigQuery q);
    Task<List<WoConfigDto>> GetByItemAsync(int itemId);
    Task<List<WoConfigDto>> GetByStationAsync(int stationId);
    Task<WoConfigDto> GetByIdAsync(int id);
    Task<WoConfigDto> CreateAsync(WoConfigRequest req);
    Task<WoConfigDto> UpdateAsync(int id, WoConfigRequest req);
    Task DeleteAsync(int id);
}
