using costmaster.DTOs.Common;
using costmaster.DTOs.MaterialItems;
using costmaster.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

[ApiController]
[Route("api/material-items")]
public class MaterialItemsController(IMaterialItemService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MaterialItemDto>>> GetList([FromQuery] MaterialItemQuery q)
        => Ok(await service.GetListAsync(q));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MaterialItemDto>> GetById(int id) => Ok(await service.GetByIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<MaterialItemDto>> Create(MaterialItemRequest req)
    {
        var dto = await service.CreateAsync(req);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<MaterialItemDto>> Update(int id, MaterialItemRequest req)
        => Ok(await service.UpdateAsync(id, req));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.DeleteAsync(id);
        return NoContent();
    }
}
