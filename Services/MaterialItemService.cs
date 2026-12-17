using costmaster.Data;
using costmaster.DTOs.MaterialItems;
using costmaster.Entities;
using costmaster.Exceptions;
using costmaster.Localization;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

public class MaterialItemService(AppDbContext db, IStringLocalizer<SharedResource> L) : IMaterialItemService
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

    public async Task<List<MaterialItemDto>> GetByItemAsync(int itemId)
    {
        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException(L["Product.NotFoundById", itemId]);
        return await Query().Where(x => x.ItemId == itemId).OrderBy(x => x.Id).ToListAsync();
    }

    public async Task<MaterialItemDto> GetByIdAsync(int id)
        => await Query().FirstOrDefaultAsync(x => x.Id == id)
           ?? throw new NotFoundException(L["Material.NotFoundById", id]);

    public async Task<MaterialItemDto> CreateAsync(MaterialItemRequest req)
    {
        ValidateNumbers(req);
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
                     ?? throw new NotFoundException(L["Material.NotFoundById", id]);
        ValidateNumbers(req);
        await EnsureItemExistsAsync(req.ItemId!.Value);
        await EnsureUniqueAsync(req.ItemId!.Value, req.MaterialNo.Trim(), id);
        Apply(entity, req);
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var entity = await db.MaterialItems.FindAsync(id)
                     ?? throw new NotFoundException(L["Material.NotFoundById", id]);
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

    private const decimal MaxValue = 999999999999.999999m; // DECIMAL(18,6)

    /// <summary>weight, bom: số ≥ 0, tối đa 6 chữ số thập phân (không tự làm tròn).</summary>
    private void ValidateNumbers(MaterialItemRequest r)
    {
        Check(r.Weight, L["Field.Weight"].Value);
        Check(r.Bom, L["Field.Bom"].Value);

        void Check(decimal? v, string name)
        {
            if (v is null) return;
            if (v < 0) throw new BadRequestException(L["Validation.NonNegative", name]);
            if (v > MaxValue) throw new BadRequestException(L["Material.ValueTooLarge", name]);
            if (decimal.Round(v.Value, 6) != v.Value)
                throw new BadRequestException(L["Material.MaxDecimals", name, 6]);
        }
    }

    private async Task EnsureUniqueAsync(int itemId, string materialNo, int? excludeId)
    {
        if (await db.MaterialItems.AnyAsync(m => m.ItemId == itemId && m.MaterialNo == materialNo && m.Id != excludeId))
            throw new ConflictException(L["Material.AlreadyExists", materialNo]);
    }

    private async Task EnsureItemExistsAsync(int itemId)
    {
        if (!await db.Items.AnyAsync(i => i.Id == itemId))
            throw new NotFoundException(L["Product.NotFoundById", itemId]);
    }
}
