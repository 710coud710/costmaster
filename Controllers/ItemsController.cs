using costmaster.DTOs.Common;
using costmaster.DTOs.Items;
using costmaster.DTOs.MaterialItems;
using costmaster.DTOs.WoConfigs;
using costmaster.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

[ApiController]
[Route("api/items")]
public class ItemsController(IItemService items, IMaterialItemService materials, IWoConfigService woConfigs) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ItemDto>>> GetList([FromQuery] QueryParams q)
        => Ok(await items.GetListAsync(q));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ItemDto>> GetById(int id) => Ok(await items.GetByIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<ItemDto>> Create(ItemRequest req)
    {
        var dto = await items.CreateAsync(req);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ItemDto>> Update(int id, ItemRequest req) => Ok(await items.UpdateAsync(id, req));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await items.DeleteAsync(id);
        return NoContent();
    }

    [HttpGet("{id:int}/material-items")]
    public async Task<ActionResult<List<MaterialItemDto>>> GetMaterialItems(int id)
        => Ok(await materials.GetByItemAsync(id));

    [HttpGet("{id:int}/wo-configs")]
    public async Task<ActionResult<List<WoConfigDto>>> GetWoConfigs(int id)
        => Ok(await woConfigs.GetByItemAsync(id));
}
