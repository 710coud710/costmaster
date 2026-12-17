using costmaster.Data;
using costmaster.DTOs.Common;
using costmaster.DTOs.Items;
using costmaster.Entities;
using costmaster.Exceptions;
using costmaster.Localization;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

public class ItemService(AppDbContext db, IStringLocalizer<SharedResource> L) : IItemService
{
    private IQueryable<ItemDto> Query() => db.Items.AsNoTracking().Select(x => new ItemDto
    {
        Id = x.Id, ItemNo = x.ItemNo, DwgNo = x.DwgNo, Description = x.Description,
        CreateAt = x.CreateAt, UpdateAt = x.UpdateAt,
        // Subquery trong cùng câu SQL (không N+1).
        StationCount = db.WoConfigs.Count(w => w.ItemId == x.Id),
        TotalTime = db.WoConfigs.Where(w => w.ItemId == x.Id).Sum(w => (decimal?)w.Time) ?? 0,
        MaterialCount = db.MaterialItems.Count(m => m.ItemId == x.Id),
    });

    public Task<PagedResult<ItemDto>> GetListAsync(QueryParams q)
    {
        var query = Query();
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => x.ItemNo.Contains(s)
                || (x.DwgNo != null && x.DwgNo.Contains(s))
                || (x.Description != null && x.Description.Contains(s)));
        }

        query = q.SortKey switch
        {
            "itemno" => query.OrderByDir(x => x.ItemNo, q.Desc),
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
        => await Query().FirstOrDefaultAsync(x => x.Id == id)
           ?? throw new NotFoundException(L["Product.NotFoundById", id]);

    public async Task<ItemDto> CreateAsync(ItemRequest req)
    {
        var itemNo = req.ItemNo.Trim();
        await EnsureUniqueAsync(itemNo, null);

        var entity = new Item { ItemNo = itemNo, DwgNo = req.DwgNo?.Trim(), Description = req.Description?.Trim() };
        db.Items.Add(entity);
        await db.SaveChangesAsync();
        return await GetByIdAsync(entity.Id);
    }

    public async Task<ItemDto> UpdateAsync(int id, ItemRequest req)
    {
        var entity = await db.Items.FindAsync(id) ?? throw new NotFoundException(L["Product.NotFoundById", id]);
        var itemNo = req.ItemNo.Trim();
        await EnsureUniqueAsync(itemNo, id);

        entity.ItemNo = itemNo;
        entity.DwgNo = req.DwgNo?.Trim();
        entity.Description = req.Description?.Trim();
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var entity = await db.Items.FindAsync(id) ?? throw new NotFoundException(L["Product.NotFoundById", id]);
        if (await db.WoConfigs.AnyAsync(w => w.ItemId == id))
            throw new ConflictException(L["Product.DeleteHasWoConfig", entity.ItemNo]);

        // Không có FK cascade nên tự xóa vật tư của item.
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.MaterialItems.Where(m => m.ItemId == id).ExecuteDeleteAsync();
        db.Items.Remove(entity);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task EnsureUniqueAsync(string itemNo, int? excludeId)
    {
        if (await db.Items.AnyAsync(x => x.ItemNo == itemNo && x.Id != excludeId))
            throw new ConflictException(L["Product.ItemNoExists", itemNo]);
    }
}
