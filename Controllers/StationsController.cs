using costmaster.DTOs.Common;
using costmaster.DTOs.Stations;
using costmaster.DTOs.WoConfigs;
using costmaster.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

[ApiController]
[Route("api/stations")]
public class StationsController(IStationService service, IWoConfigService woConfigs) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<StationDto>>> GetList([FromQuery] StationQuery q)
        => Ok(await service.GetListAsync(q));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StationDto>> GetById(int id) => Ok(await service.GetByIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<StationDto>> Create(StationRequest req)
    {
        var dto = await service.CreateAsync(req);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<StationDto>> Update(int id, StationRequest req)
        => Ok(await service.UpdateAsync(id, req));

    [HttpPatch("{id:int}/active")]
    public async Task<ActionResult<StationDto>> SetActive(int id, StationActiveRequest req)
        => Ok(await service.SetActiveAsync(id, req.IsActive!.Value));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.DeleteAsync(id);
        return NoContent();
    }

    [HttpGet("{id:int}/wo-configs")]
    public async Task<ActionResult<List<WoConfigDto>>> GetWoConfigs(int id)
        => Ok(await woConfigs.GetByStationAsync(id));
}
