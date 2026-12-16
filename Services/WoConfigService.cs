using costmaster.Data;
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
            StationActive = s != null && s.IsActive,
            Time = w.Time, CreateAt = w.CreateAt, UpdateAt = w.UpdateAt,
        };

    public async Task<List<WoConfigDto>> GetByItemAsync(int itemId)
    {
        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException($"Item với id = {itemId} không tồn tại.");
        return await Query().Where(x => x.ItemId == itemId)
            .OrderBy(x => x.StationCode).ThenBy(x => x.Id).ToListAsync();
    }

    public async Task<List<StationOptionDto>> GetAvailableStationsAsync(int itemId)
        => await db.Stations.AsNoTracking()
            .Where(s => s.IsActive && !db.WoConfigs.Any(w => w.ItemId == itemId && w.StationId == s.Id))
            .OrderBy(s => s.StationCode)
            .Select(s => new StationOptionDto { Id = s.Id, StationCode = s.StationCode, StationName = s.StationName })
            .ToListAsync();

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
        await ValidateAsync(req, entity);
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

    private const decimal MaxTime = 999999.9999m; // DECIMAL(10,4)

    /// <param name="current">Bản ghi đang sửa (null khi tạo mới).</param>
    private async Task ValidateAsync(WoConfigRequest req, WoConfig? current)
    {
        int itemId = req.ItemId!.Value, stationId = req.StationId!.Value;
        var time = req.Time ?? throw new BadRequestException("Time là bắt buộc.");
        if (time <= 0)
            throw new BadRequestException("Time phải lớn hơn 0.");
        if (time > MaxTime)
            throw new BadRequestException($"Time tối đa {MaxTime} phút.");
        if (decimal.Round(time, 4) != time)
            throw new BadRequestException("Time tối đa 4 chữ số thập phân.");

        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException($"Item với id = {itemId} không tồn tại.");

        var station = await db.Stations.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stationId)
                      ?? throw new NotFoundException($"Station với id = {stationId} không tồn tại.");
        // Không thêm / chuyển công đoạn sang trạm đang ngưng; vẫn cho sửa time của công đoạn sẵn có.
        if (!station.IsActive && (current is null || current.StationId != stationId))
            throw new BadRequestException($"Trạm '{station.StationCode}' đang ngưng hoạt động, không thể thêm công đoạn.");

        var excludeId = current?.Id ?? 0;
        if (await db.WoConfigs.AnyAsync(w => w.ItemId == itemId && w.StationId == stationId && w.Id != excludeId))
            throw new ConflictException($"Item đã có công đoạn tại trạm '{station.StationCode}'.");
    }
}
