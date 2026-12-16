using costmaster.DTOs.WoConfigs;

namespace costmaster.Services.Interfaces;

public interface IWoConfigService
{
    Task<List<WoConfigDto>> GetByItemAsync(int itemId);
    /// <summary>Trạm đang hoạt động mà item chưa có công đoạn (để chọn khi thêm).</summary>
    Task<List<StationOptionDto>> GetAvailableStationsAsync(int itemId);
    Task<WoConfigDto> GetByIdAsync(int id);
    Task<WoConfigDto> CreateAsync(WoConfigRequest req);
    Task<WoConfigDto> UpdateAsync(int id, WoConfigRequest req);
    Task DeleteAsync(int id);
}
