using costmaster.DTOs.Common;
using costmaster.DTOs.WoConfigs;
using costmaster.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

[ApiController]
[Route("api/wo-configs")]
public class WoConfigsController(IWoConfigService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<WoConfigDto>>> GetList([FromQuery] WoConfigQuery q)
        => Ok(await service.GetListAsync(q));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<WoConfigDto>> GetById(int id) => Ok(await service.GetByIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<WoConfigDto>> Create(WoConfigRequest req)
    {
        var dto = await service.CreateAsync(req);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<WoConfigDto>> Update(int id, WoConfigRequest req)
        => Ok(await service.UpdateAsync(id, req));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.DeleteAsync(id);
        return NoContent();
    }
}
