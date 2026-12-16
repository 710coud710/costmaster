using costmaster.DTOs.Common;
using costmaster.DTOs.Items;

namespace costmaster.Services.Interfaces;

public interface IItemService
{
    Task<PagedResult<ItemDto>> GetListAsync(QueryParams q);
    Task<ItemDto> GetByIdAsync(int id);
    Task<ItemDto> CreateAsync(ItemRequest req);
    Task<ItemDto> UpdateAsync(int id, ItemRequest req);
    Task DeleteAsync(int id);
}
