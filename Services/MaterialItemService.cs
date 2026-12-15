using costmaster.Data;
using costmaster.DTOs.Common;
using costmaster.DTOs.MaterialItems;
using costmaster.Entities;
using costmaster.Exceptions;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Services;

public class MaterialItemService(AppDbContext db) : IMaterialItemService
{
    private IQueryable<MaterialItemDto> Query() =>
        from m in db.MaterialItems.AsNoTracking()
        join i in db.Items on m.ItemId equals i.Id into gi
        from i in gi.DefaultIfEmpty()
        select new MaterialItemDto
        {
            Id = m.Id, ItemId = m.ItemId, ItemNo = i != null ? i.ItemNo : null,
            MaterialNo = m.MaterialNo, Weight = m.Weight, Bom = m.Bom,
            CreateAt = m.CreateAt, UpdateAt = m.UpdateAt,
        };

    public Task<PagedResult<MaterialItemDto>> GetListAsync(MaterialItemQuery q)
    {
        var query = Query();
        if (q.ItemId.HasValue) query = query.Where(x => x.ItemId == q.ItemId);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => x.MaterialNo.Contains(s) || (x.ItemNo != null && x.ItemNo.Contains(s)));
        }

        query = q.SortKey switch
        {
            "materialno" => query.OrderByDir(x => x.MaterialNo, q.Desc),
            "weight" => query.OrderByDir(x => x.Weight, q.Desc),
            "bom" => query.OrderByDir(x => x.Bom, q.Desc),
            "itemno" => query.OrderByDir(x => x.ItemNo, q.Desc),
            "createat" => query.OrderByDir(x => x.CreateAt, q.Desc),
            "updateat" => query.OrderByDir(x => x.UpdateAt, q.Desc),
            _ => query.OrderByDir(x => x.Id, q.Desc),
        };
        return query.ToPagedAsync(q);
    }

    public async Task<List<MaterialItemDto>> GetByItemAsync(int itemId)
    {
        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException($"Item với id = {itemId} không tồn tại.");
        return await Query().Where(x => x.ItemId == itemId).OrderBy(x => x.Id).ToListAsync();
    }

    public async Task<MaterialItemDto> GetByIdAsync(int id)
        => await Query().FirstOrDefaultAsync(x => x.Id == id)
           ?? throw new NotFoundException($"Material item với id = {id} không tồn tại.");

    public async Task<MaterialItemDto> CreateAsync(MaterialItemRequest req)
    {
        await EnsureItemExistsAsync(req.ItemId!.Value);
        await EnsureUniqueAsync(req.ItemId!.Value, req.MaterialNo.Trim(), null);
        var entity = new MaterialItem();
        Apply(entity, req);
        db.MaterialItems.Add(entity);
        await db.SaveChangesAsync();
        return await GetByIdAsync(entity.Id);
    }

    public async Task<MaterialItemDto> UpdateAsync(int id, MaterialItemRequest req)
    {
        var entity = await db.MaterialItems.FindAsync(id)
                     ?? throw new NotFoundException($"Material item với id = {id} không tồn tại.");
        await EnsureItemExistsAsync(req.ItemId!.Value);
        await EnsureUniqueAsync(req.ItemId!.Value, req.MaterialNo.Trim(), id);
        Apply(entity, req);
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var entity = await db.MaterialItems.FindAsync(id)
                     ?? throw new NotFoundException($"Material item với id = {id} không tồn tại.");
        db.MaterialItems.Remove(entity);
        await db.SaveChangesAsync();
    }

    private static void Apply(MaterialItem e, MaterialItemRequest r)
    {
        e.ItemId = r.ItemId!.Value;
        e.MaterialNo = r.MaterialNo.Trim();
        e.Weight = r.Weight;
        e.Bom = r.Bom;
    }

    private async Task EnsureUniqueAsync(int itemId, string materialNo, int? excludeId)
    {
        if (await db.MaterialItems.AnyAsync(m => m.ItemId == itemId && m.MaterialNo == materialNo && m.Id != excludeId))
            throw new ConflictException($"Item đã có vật tư '{materialNo}'.");
    }

    private async Task EnsureItemExistsAsync(int itemId)
    {
        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException($"Item với id = {itemId} không tồn tại.");
    }
}
