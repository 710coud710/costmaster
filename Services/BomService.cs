using costmaster.Data;
using costmaster.DTOs.Bom;
using costmaster.DTOs.Common;
using costmaster.Entities;
using costmaster.Exceptions;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Services;

/// <summary>Trang Chi tiết BOM (material_item JOIN item) và tính / lưu kết quả vào results_cost.</summary>
public class BomService(AppDbContext db) : IBomService
{
    public Task<PagedResult<BomRowDto>> GetListAsync(BomQuery q)
    {
        // Nguồn chính là material_item; item chỉ JOIN vào để hiện ItemNo / DWGNo.
        var query =
            from m in db.MaterialItems.AsNoTracking()
            join i in db.Items.AsNoTracking() on m.ItemId equals i.Id
            select new BomRowDto
            {
                ItemId = i.Id, ItemNo = i.ItemNo, DwgNo = i.DwgNo,
                MaterialItemId = m.Id, MaterialNo = m.MaterialNo, Weight = m.Weight, Bom = m.Bom,
            };

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => x.ItemNo.Contains(s)
                || (x.DwgNo != null && x.DwgNo.Contains(s))
                || x.MaterialNo.Contains(s));
        }

        var sorted = q.SortKey switch
        {
            "itemno" => query.OrderByDir(x => x.ItemNo, q.Desc),
            "dwgno" => query.OrderByDir(x => x.DwgNo, q.Desc),
            "materialno" => query.OrderByDir(x => x.MaterialNo, q.Desc),
            "weight" => query.OrderByDir(x => x.Weight, q.Desc),
            "bom" => query.OrderByDir(x => x.Bom, q.Desc),
            _ => query.OrderByDir(x => x.ItemId, q.Desc),
        };
        // Thứ tự phụ cố định: phân trang ổn định, vật tư của cùng item nằm liền nhau theo thứ tự thêm.
        return sorted.ThenBy(x => x.ItemId).ThenBy(x => x.MaterialItemId).ToPagedAsync(q);
    }

    public async Task<List<int>> CalculateAsync(IReadOnlyCollection<int> itemIds)
    {
        var ids = itemIds.Distinct().ToList();
        if (ids.Count == 0)
            throw new BadRequestException("Vui lòng chọn ít nhất 1 dòng.");

        var items = await db.Items.AsNoTracking()
            .Where(i => ids.Contains(i.Id))
            .Select(i => new { i.Id, i.ItemNo })
            .ToListAsync();
        var missing = ids.Except(items.Select(i => i.Id)).ToList();
        if (missing.Count > 0)
            throw new BadRequestException($"Item không còn tồn tại (id: {string.Join(", ", missing)}). Không có dữ liệu nào được tính.");

        // Mỗi item tính từ TOÀN BỘ vật tư của nó (kể cả dòng không hiện trên trang đang xem).
        var materials = (await db.MaterialItems.AsNoTracking()
                .Where(m => ids.Contains(m.ItemId))
                .ToListAsync())
            .ToLookup(m => m.ItemId);
        var noMaterial = items.Where(i => !materials[i.Id].Any()).Select(i => i.ItemNo).ToList();
        if (noMaterial.Count > 0)
            throw new BadRequestException($"Item chưa có vật tư: {string.Join(", ", noMaterial)}. Không có dữ liệu nào được tính.");

        await using var tx = await db.Database.BeginTransactionAsync();
        var existing = await db.ResultCosts.Where(r => ids.Contains(r.ItemId)).ToDictionaryAsync(r => r.ItemId);
        foreach (var id in ids)
        {
            var cost = Compute(materials[id].ToList());
            if (existing.TryGetValue(id, out var row))
            {
                row.MaterialCost = cost.Material;
                row.LaborCost = cost.Labor;
                row.ProcessCost = cost.Process;
                // Giá trị không đổi thì EF coi là Unchanged → đánh dấu Modified để update_at ghi nhận lần tính lại.
                db.Entry(row).State = EntityState.Modified;
            }
            else
            {
                db.ResultCosts.Add(new ResultCost
                {
                    ItemId = id, MaterialCost = cost.Material, LaborCost = cost.Labor, ProcessCost = cost.Process,
                });
            }
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return ids;
    }

    /// <summary>
    /// Chi phí của một item từ toàn bộ vật tư của nó.
    /// TODO: công thức chưa có (bổ sung sau) → tạm để trống (NULL) cả 3 chi phí.
    /// </summary>
    private static (decimal? Material, decimal? Labor, decimal? Process) Compute(List<MaterialItem> materials)
        => (null, null, null);

    public async Task<BomResultDto> GetResultAsync(IReadOnlyCollection<int> itemIds)
    {
        var ids = itemIds.Distinct().ToList();

        var stations = await db.Stations.AsNoTracking()
            .OrderBy(s => s.StationCode)
            .Select(s => new StationColumnDto(s.Id, s.StationCode, s.StationName))
            .ToListAsync();

        var results = await (
            from r in db.ResultCosts.AsNoTracking()
            join i in db.Items.AsNoTracking() on r.ItemId equals i.Id
            where ids.Contains(r.ItemId)
            select new { r.ItemId, i.ItemNo, i.DwgNo, r.MaterialCost, r.LaborCost, r.ProcessCost, r.CreateAt, r.UpdateAt })
            .ToListAsync();

        var times = (await db.WoConfigs.AsNoTracking()
                .Where(w => ids.Contains(w.ItemId))
                .Select(w => new { w.ItemId, w.StationId, w.Time })
                .ToListAsync())
            .ToLookup(w => w.ItemId);

        var byItem = results.ToDictionary(r => r.ItemId);
        var rows = ids.Where(byItem.ContainsKey).Select(id =>
        {
            var r = byItem[id];
            return new BomResultRowDto
            {
                ItemId = r.ItemId, ItemNo = r.ItemNo, DwgNo = r.DwgNo,
                MaterialCost = r.MaterialCost, LaborCost = r.LaborCost, ProcessCost = r.ProcessCost,
                CalculatedAt = r.UpdateAt ?? r.CreateAt,
                Times = times[id].ToDictionary(w => w.StationId, w => w.Time),
            };
        }).ToList();

        return new BomResultDto { Stations = stations, Rows = rows };
    }
}
