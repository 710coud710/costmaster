using costmaster.Data;
using costmaster.DTOs.Common;
using costmaster.DTOs.WoConfigs;
using costmaster.Entities;
using costmaster.Exceptions;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Services;

public class WoConfigService(AppDbContext db) : IWoConfigService
{
    private IQueryable<WoConfigDto> Query() =>
        from w in db.WoConfigs.AsNoTracking()
        join i in db.Items on w.ItemId equals i.Id into gi
        from i in gi.DefaultIfEmpty()
        join s in db.Stations on w.StationId equals s.Id into gs
        from s in gs.DefaultIfEmpty()
        select new WoConfigDto
        {
            Id = w.Id, ItemId = w.ItemId, ItemNo = i != null ? i.ItemNo : null,
            StationId = w.StationId, StationCode = s != null ? s.StationCode : null,
            StationName = s != null ? s.StationName : null,
            Time = w.Time, CreateAt = w.CreateAt, UpdateAt = w.UpdateAt,
        };

    public Task<PagedResult<WoConfigDto>> GetListAsync(WoConfigQuery q)
    {
        var query = Query();
        if (q.ItemId.HasValue) query = query.Where(x => x.ItemId == q.ItemId);
        if (q.StationId.HasValue) query = query.Where(x => x.StationId == q.StationId);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => (x.ItemNo != null && x.ItemNo.Contains(s))
                || (x.StationCode != null && x.StationCode.Contains(s))
                || (x.StationName != null && x.StationName.Contains(s)));
        }

        query = q.SortKey switch
        {
            "itemno" => query.OrderByDir(x => x.ItemNo, q.Desc),
            "stationcode" => query.OrderByDir(x => x.StationCode, q.Desc),
            "time" => query.OrderByDir(x => x.Time, q.Desc),
            "createat" => query.OrderByDir(x => x.CreateAt, q.Desc),
            "updateat" => query.OrderByDir(x => x.UpdateAt, q.Desc),
            _ => query.OrderByDir(x => x.Id, q.Desc),
        };
        return query.ToPagedAsync(q);
    }

    public async Task<List<WoConfigDto>> GetByItemAsync(int itemId)
    {
        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException($"Item với id = {itemId} không tồn tại.");
        return await Query().Where(x => x.ItemId == itemId).OrderBy(x => x.Id).ToListAsync();
    }

    public async Task<List<WoConfigDto>> GetByStationAsync(int stationId)
    {
        if (!await db.Stations.AnyAsync(s => s.Id == stationId))
            throw new NotFoundException($"Station với id = {stationId} không tồn tại.");
        return await Query().Where(x => x.StationId == stationId).OrderBy(x => x.Id).ToListAsync();
    }

    public async Task<WoConfigDto> GetByIdAsync(int id)
        => await Query().FirstOrDefaultAsync(x => x.Id == id)
           ?? throw new NotFoundException($"WO config với id = {id} không tồn tại.");

    public async Task<WoConfigDto> CreateAsync(WoConfigRequest req)
    {
        await ValidateAsync(req, null);
        var entity = new WoConfig { ItemId = req.ItemId!.Value, StationId = req.StationId!.Value, Time = req.Time!.Value };
        db.WoConfigs.Add(entity);
        await db.SaveChangesAsync();
        return await GetByIdAsync(entity.Id);
    }

    public async Task<WoConfigDto> UpdateAsync(int id, WoConfigRequest req)
    {
        var entity = await db.WoConfigs.FindAsync(id)
                     ?? throw new NotFoundException($"WO config với id = {id} không tồn tại.");
        await ValidateAsync(req, id);
        entity.ItemId = req.ItemId!.Value;
        entity.StationId = req.StationId!.Value;
        entity.Time = req.Time!.Value;
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var entity = await db.WoConfigs.FindAsync(id)
                     ?? throw new NotFoundException($"WO config với id = {id} không tồn tại.");
        db.WoConfigs.Remove(entity);
        await db.SaveChangesAsync();
    }

    private async Task ValidateAsync(WoConfigRequest req, int? excludeId)
    {
        int itemId = req.ItemId!.Value, stationId = req.StationId!.Value;

        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException($"Item với id = {itemId} không tồn tại.");

        var station = await db.Stations.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stationId)
                      ?? throw new NotFoundException($"Station với id = {stationId} không tồn tại.");
        if (!station.IsActive)
            throw new BadRequestException($"Station '{station.StationCode}' đang ngưng hoạt động.");

        if (await db.WoConfigs.AnyAsync(w => w.ItemId == itemId && w.StationId == stationId && w.Id != excludeId))
            throw new ConflictException("Đã có cấu hình cho cặp item + station này.");
    }
}
