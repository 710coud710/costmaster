using costmaster.DTOs.MaterialItems;

namespace costmaster.Services.Interfaces;

public interface IMaterialItemService
{
    Task<List<MaterialItemDto>> GetByItemAsync(int itemId);
    Task<MaterialItemDto> GetByIdAsync(int id);
    Task<MaterialItemDto> CreateAsync(MaterialItemRequest req);
    Task<MaterialItemDto> UpdateAsync(int id, MaterialItemRequest req);
    Task DeleteAsync(int id);
}
