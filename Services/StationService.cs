using costmaster.Data;
using costmaster.DTOs.Common;
using costmaster.DTOs.Stations;
using costmaster.Entities;
using costmaster.Exceptions;
using costmaster.Localization;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

public class StationService(AppDbContext db, IStringLocalizer<SharedResource> L) : IStationService
{
    private IQueryable<StationDto> Query() => db.Stations.AsNoTracking().Select(x => new StationDto
    {
        Id = x.Id, StationCode = x.StationCode, StationName = x.StationName, Description = x.Description,
        IsActive = x.IsActive, StationCost = x.StationCost, CreateAt = x.CreateAt, UpdateAt = x.UpdateAt,
        ItemCount = db.WoConfigs.Count(w => w.StationId == x.Id),
    });

    public Task<PagedResult<StationDto>> GetListAsync(StationQuery q)
    {
        var query = Query();
        if (q.IsActive.HasValue) query = query.Where(x => x.IsActive == q.IsActive);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => x.StationCode.Contains(s) || x.StationName.Contains(s)
                || (x.Description != null && x.Description.Contains(s)));
        }

        query = q.SortKey switch
        {
            "stationcode" => query.OrderByDir(x => x.StationCode, q.Desc),
            "stationname" => query.OrderByDir(x => x.StationName, q.Desc),
            "itemcount" => query.OrderByDir(x => x.ItemCount, q.Desc),
            "stationcost" => query.OrderByDir(x => x.StationCost, q.Desc),
            "createat" => query.OrderByDir(x => x.CreateAt, q.Desc),
            "updateat" => query.OrderByDir(x => x.UpdateAt, q.Desc),
            _ => query.OrderByDir(x => x.Id, q.Desc),
        };
        return query.ToPagedAsync(q);
    }

    public async Task<StationDto> GetByIdAsync(int id)
        => await Query().FirstOrDefaultAsync(x => x.Id == id)
           ?? throw new NotFoundException(L["Station.NotFoundById", id]);

    public async Task<StationDto> CreateAsync(StationRequest req)
    {
        var entity = new Station();
        Apply(entity, req);
        await EnsureUniqueAsync(entity.StationCode, null);
        db.Stations.Add(entity);
        await db.SaveChangesAsync();
        return await GetByIdAsync(entity.Id);
    }

    public async Task<StationDto> UpdateAsync(int id, StationRequest req)
    {
        var entity = await FindAsync(id);
        Apply(entity, req);
        await EnsureUniqueAsync(entity.StationCode, id);
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task<StationDto> SetActiveAsync(int id, bool isActive)
    {
        var entity = await FindAsync(id);
        entity.IsActive = isActive;
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task<StationDto> SetCostAsync(int id, decimal? cost)
    {
        var entity = await FindAsync(id);
        entity.StationCost = cost;
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var entity = await FindAsync(id);
        var used = await db.WoConfigs.CountAsync(w => w.StationId == id);
        if (used > 0)
            throw new ConflictException(L["Station.DeleteInUse", entity.StationCode, used]);
        db.Stations.Remove(entity);
        await db.SaveChangesAsync();
    }

    private async Task<Station> FindAsync(int id)
        => await db.Stations.FindAsync(id) ?? throw new NotFoundException(L["Station.NotFoundById", id]);

    private static void Apply(Station e, StationRequest r)
    {
        e.StationCode = r.StationCode.Trim();
        e.StationName = r.StationName.Trim();
        e.Description = r.Description?.Trim();
        e.IsActive = r.IsActive;
        e.StationCost = r.StationCost;
    }

    private async Task EnsureUniqueAsync(string code, int? excludeId)
    {
        if (await db.Stations.AnyAsync(x => x.StationCode == code && x.Id != excludeId))
            throw new ConflictException(L["Station.CodeExists", code]);
    }
}
