using QES.Data;
using QES.Helpers;
using QES.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace QES.Services;

/// Màn hình Products: item (item), công đoạn của item (wo_config), vật tư của item (material_item).
public class ItemService(AppDbContext db, IStringLocalizer<SharedResource> L)
{
    // ==================== Item ====================

    private IQueryable<ItemDto> ItemQuery() => db.Items.AsNoTracking().Select(x => new ItemDto
    {
        Id = x.Id, ItemNo = x.ItemNo, Revision = x.Revision, DwgNo = x.DwgNo, Description = x.Description,
        CreateAt = x.CreateAt, UpdateAt = x.UpdateAt,
        // Subquery trong cùng câu SQL (không N+1).
        Calculated = db.ResultCosts.Any(r => r.ItemId == x.Id),
        StationCount = db.WoConfigs.Count(w => w.ItemId == x.Id),
        TotalTime = db.WoConfigs.Where(w => w.ItemId == x.Id).Sum(w => (decimal?)w.Time) ?? 0,
        MaterialCount = db.MaterialItems.Count(m => m.ItemId == x.Id),
    });

    public Task<PagedResult<ItemDto>> GetListAsync(QueryParams q)
    {
        var query = ItemQuery();
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => x.ItemNo.Contains(s)
                || (x.DwgNo != null && x.DwgNo.Contains(s))
                || (x.Description != null && x.Description.Contains(s)));
        }

        query = q.SortKey switch
        {
            // Các phiên bản của cùng mã item nằm liền nhau, theo số phiên bản.
            "itemno" => q.Desc
                ? query.OrderByDescending(x => x.ItemNo).ThenByDescending(x => x.Revision)
                : query.OrderBy(x => x.ItemNo).ThenBy(x => x.Revision),
            "dwgno" => query.OrderByDir(x => x.DwgNo, q.Desc),
            "stationcount" => query.OrderByDir(x => x.StationCount, q.Desc),
            "totaltime" => query.OrderByDir(x => x.TotalTime, q.Desc),
            "materialcount" => query.OrderByDir(x => x.MaterialCount, q.Desc),
            "createat" => query.OrderByDir(x => x.CreateAt, q.Desc),
            "updateat" => query.OrderByDir(x => x.UpdateAt, q.Desc),
            _ => query.OrderByDir(x => x.Id, q.Desc),
        };
        return query.ToPagedAsync(q);
    }

    public async Task<ItemDto> GetByIdAsync(int id)
        => await ItemQuery().FirstOrDefaultAsync(x => x.Id == id)
           ?? throw new NotFoundException(L["Product.NotFoundById", id]);

    /// Item đã tính → ConflictException. Item No chỉ đổi được ở phiên bản 1 (phiên bản sau giữ mã của phiên bản trước).
    public async Task<ItemDto> UpdateAsync(int id, ItemFormModel form)
    {
        var entity = await db.Items.FindAsync(id) ?? throw new NotFoundException(L["Product.NotFoundById", id]);
        await EnsureEditableAsync(id);
        if (entity.Revision == 1)
        {
            // Phiên bản 1 chưa tính là phiên bản duy nhất của mã này, nên chỉ cần không trùng mã item khác.
            var itemNo = form.ItemNo.Trim();
            if (await db.Items.AnyAsync(x => x.ItemNo == itemNo && x.Id != id))
                throw new ConflictException(L["Product.ItemNoExists", itemNo]);
            entity.ItemNo = itemNo;
        }

        entity.DwgNo = form.DwgNo?.Trim();
        entity.Description = form.Description?.Trim();
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    /// Item đã tính → ConflictException. Xóa phiên bản mới nhất (chưa tính) → phiên bản trước lại là mới nhất.
    public async Task DeleteAsync(int id)
    {
        var entity = await db.Items.FindAsync(id) ?? throw new NotFoundException(L["Product.NotFoundById", id]);
        await EnsureEditableAsync(id);
        if (await db.WoConfigs.AnyAsync(w => w.ItemId == id))
            throw new ConflictException(L["Product.DeleteHasWoConfig", entity.ItemNo]);

        // Không có FK cascade nên tự xóa vật tư của item.
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.MaterialItems.Where(m => m.ItemId == id).ExecuteDeleteAsync();
        db.Items.Remove(entity);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task EnsureItemExistsAsync(int itemId)
    {
        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException(L["Product.NotFoundById", itemId]);
    }

    ///
    /// Item phải còn và chưa tính. Item đã tính (có results_cost) giữ nguyên như lúc tính: không sửa / xóa item,
    /// công đoạn, vật tư; muốn đổi thì upload file mới → phiên bản mới (ImportService).
    ///
    private async Task EnsureEditableAsync(int itemId)
    {
        var item = await db.Items.AsNoTracking().Where(i => i.Id == itemId)
                       .Select(i => new { i.ItemNo, i.Revision, Calculated = db.ResultCosts.Any(r => r.ItemId == i.Id) })
                       .FirstOrDefaultAsync()
                   ?? throw new NotFoundException(L["Product.NotFoundById", itemId]);
        if (item.Calculated)
            throw new ConflictException(L["Product.Locked", Fmt.ItemNo(item.ItemNo, item.Revision)]);
    }

    // ==================== Công đoạn (wo_config) ====================

    private const decimal MaxTime = 999999.9999m; // DECIMAL(10,4)

    private IQueryable<WoConfigDto> WoConfigQuery() =>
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

    public async Task<List<WoConfigDto>> GetWoConfigsAsync(int itemId)
    {
        await EnsureItemExistsAsync(itemId);
        return await WoConfigQuery().Where(x => x.ItemId == itemId)
            .OrderBy(x => x.StationCode).ThenBy(x => x.Id).ToListAsync();
    }

    /// Trạm đang hoạt động mà item chưa có công đoạn (để chọn khi thêm).
    public async Task<List<StationOptionDto>> GetAvailableStationsAsync(int itemId)
        => await db.Stations.AsNoTracking()
            .Where(s => s.IsActive && !db.WoConfigs.Any(w => w.ItemId == itemId && w.StationId == s.Id))
            .OrderBy(s => s.StationCode)
            .Select(s => new StationOptionDto { Id = s.Id, StationCode = s.StationCode, StationName = s.StationName })
            .ToListAsync();

    public async Task<WoConfigDto> GetWoConfigAsync(int id)
        => await WoConfigQuery().FirstOrDefaultAsync(x => x.Id == id)
           ?? throw new NotFoundException(L["WoConfig.NotFoundById", id]);

    public async Task<WoConfigDto> CreateWoConfigAsync(WoConfigAddModel form)
    {
        await ValidateWoConfigAsync(form.ItemId, form.StationId!.Value, form.Time, null);
        var entity = new WoConfig { ItemId = form.ItemId, StationId = form.StationId.Value, Time = form.Time!.Value };
        db.WoConfigs.Add(entity);
        await db.SaveChangesAsync();
        return await GetWoConfigAsync(entity.Id);
    }

    /// Chỉ sửa time; item và trạm giữ nguyên như bản ghi hiện có.
    public async Task<WoConfigDto> UpdateWoConfigTimeAsync(int id, decimal? time)
    {
        var entity = await db.WoConfigs.FindAsync(id)
                     ?? throw new NotFoundException(L["WoConfig.NotFoundById", id]);
        await ValidateWoConfigAsync(entity.ItemId, entity.StationId, time, entity);
        entity.Time = time!.Value;
        await db.SaveChangesAsync();
        return await GetWoConfigAsync(id);
    }

    public async Task DeleteWoConfigAsync(int id)
    {
        var entity = await db.WoConfigs.FindAsync(id)
                     ?? throw new NotFoundException(L["WoConfig.NotFoundById", id]);
        await EnsureEditableAsync(entity.ItemId);
        db.WoConfigs.Remove(entity);
        await db.SaveChangesAsync();
    }

    /// <param name="current">Bản ghi đang sửa (null khi tạo mới).</param>
    private async Task ValidateWoConfigAsync(int itemId, int stationId, decimal? time, WoConfig? current)
    {
        var t = time ?? throw new BadRequestException(L["WoConfig.TimeRequired"]);
        if (t <= 0)
            throw new BadRequestException(L["WoConfig.TimeGreaterThanZero"]);
        if (t > MaxTime)
            throw new BadRequestException(L["WoConfig.TimeMax", MaxTime]);
        if (decimal.Round(t, 4) != t)
            throw new BadRequestException(L["WoConfig.TimeMaxDecimals", 4]);

        await EnsureEditableAsync(itemId);

        var station = await db.Stations.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stationId)
                      ?? throw new NotFoundException(L["Station.NotFoundById", stationId]);
        // Không thêm / chuyển công đoạn sang trạm đang ngưng; vẫn cho sửa time của công đoạn sẵn có.
        if (!station.IsActive && (current is null || current.StationId != stationId))
            throw new BadRequestException(L["WoConfig.StationInactive", station.StationCode]);

        var excludeId = current?.Id ?? 0;
        if (await db.WoConfigs.AnyAsync(w => w.ItemId == itemId && w.StationId == stationId && w.Id != excludeId))
            throw new ConflictException(L["WoConfig.AlreadyExists", station.StationCode]);
    }

    // ==================== Vật tư (material_item) ====================

    private const decimal MaxMaterialValue = 999999999999.999999m; // DECIMAL(18,6)

    private IQueryable<MaterialItemDto> MaterialQuery() =>
        from m in db.MaterialItems.AsNoTracking()
        join i in db.Items on m.ItemId equals i.Id into gi
        from i in gi.DefaultIfEmpty()
        select new MaterialItemDto
        {
            Id = m.Id, ItemId = m.ItemId, ItemNo = i != null ? i.ItemNo : null,
            MaterialNo = m.MaterialNo, Weight = m.Weight, Bom = m.Bom,
            CreateAt = m.CreateAt, UpdateAt = m.UpdateAt,
        };

    public async Task<List<MaterialItemDto>> GetMaterialsAsync(int itemId)
    {
        await EnsureItemExistsAsync(itemId);
        return await MaterialQuery().Where(x => x.ItemId == itemId).OrderBy(x => x.Id).ToListAsync();
    }

    public async Task<MaterialItemDto> GetMaterialAsync(int id)
        => await MaterialQuery().FirstOrDefaultAsync(x => x.Id == id)
           ?? throw new NotFoundException(L["Material.NotFoundById", id]);

    public async Task<MaterialItemDto> CreateMaterialAsync(MaterialFormModel form)
    {
        await ValidateMaterialAsync(form, null);
        var entity = new MaterialItem();
        ApplyMaterial(entity, form);
        db.MaterialItems.Add(entity);
        await db.SaveChangesAsync();
        return await GetMaterialAsync(entity.Id);
    }

    /// Sửa vật tư <c>form.Id</c> của item <c>form.ItemId</c>.
    public async Task<MaterialItemDto> UpdateMaterialAsync(MaterialFormModel form)
    {
        var entity = await db.MaterialItems.FindAsync(form.Id)
                     ?? throw new NotFoundException(L["Material.NotFoundById", form.Id]);
        await ValidateMaterialAsync(form, form.Id);
        ApplyMaterial(entity, form);
        await db.SaveChangesAsync();
        return await GetMaterialAsync(form.Id);
    }

    public async Task DeleteMaterialAsync(int id)
    {
        var entity = await db.MaterialItems.FindAsync(id)
                     ?? throw new NotFoundException(L["Material.NotFoundById", id]);
        await EnsureEditableAsync(entity.ItemId);
        db.MaterialItems.Remove(entity);
        await db.SaveChangesAsync();
    }

    private static void ApplyMaterial(MaterialItem e, MaterialFormModel f)
    {
        e.ItemId = f.ItemId;
        e.MaterialNo = f.MaterialNo.Trim();
        e.Weight = f.Weight;
        e.Bom = f.Bom;
    }

    /// weight, bom: số ≥ 0, tối đa 6 chữ số thập phân (không tự làm tròn); item phải còn; không trùng mã vật tư.
    private async Task ValidateMaterialAsync(MaterialFormModel f, int? excludeId)
    {
        Check(f.Weight, L["Field.Weight"].Value);
        Check(f.Bom, L["Field.Bom"].Value);

        await EnsureEditableAsync(f.ItemId);

        var materialNo = f.MaterialNo.Trim();
        if (await db.MaterialItems.AnyAsync(m => m.ItemId == f.ItemId && m.MaterialNo == materialNo && m.Id != excludeId))
            throw new ConflictException(L["Material.AlreadyExists", materialNo]);

        void Check(decimal? v, string name)
        {
            if (v is null) return;
            if (v < 0) throw new BadRequestException(L["Validation.NonNegative", name]);
            if (v > MaxMaterialValue) throw new BadRequestException(L["Material.ValueTooLarge", name]);
            if (decimal.Round(v.Value, 6) != v.Value)
                throw new BadRequestException(L["Material.MaxDecimals", name, 6]);
        }
    }
}
