using costmaster.Data;
using costmaster.DTOs.Bom;
using costmaster.DTOs.Common;
using costmaster.DTOs.PriceProducts;
using costmaster.Entities;
using costmaster.Exceptions;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Services;

/// <summary>Trang Chi tiết BOM (material_item JOIN item) và tính / lưu kết quả vào results_cost.</summary>
public class BomService(AppDbContext db, IPriceProductService priceProducts, ICurrentUser currentUser,
    ISystemConfigService configs) : IBomService
{
    public Task<PagedResult<BomRowDto>> GetListAsync(BomQuery q)
    {
        // Nguồn chính là material_item; item chỉ JOIN vào để hiện ItemNo / DWGNo.
        // Item đã tính (có results_cost) không hiện nữa: NOT EXISTS, dùng unique index UQ_results_cost_item.
        var query =
            from m in db.MaterialItems.AsNoTracking()
            join i in db.Items.AsNoTracking() on m.ItemId equals i.Id
            where !db.ResultCosts.Any(r => r.ItemId == m.ItemId)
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

    public async Task<string?> FillMaterialNamesAsync(IReadOnlyList<BomRowDto> rows)
    {
        if (rows.Count == 0) return null;
        List<PriceProductDto> quotes;
        try { quotes = await priceProducts.GetAllAsync(); }
        catch (BadRequestException ex) { return ex.Message; }

        // Cùng cách khớp với lúc Tính: bỏ khoảng trắng hai đầu, không phân biệt hoa thường.
        // Một SKU có nhiều tên khác nhau (hiện chưa có) → ghi cả, ngăn bằng " / "; SKU có mà tên trống → "".
        var names = quotes.Where(r => !string.IsNullOrWhiteSpace(r.SKU))
            .GroupBy(r => r.SKU!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key,
                g => string.Join(" / ", g.Select(r => r.ProductName?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Distinct()),
                StringComparer.OrdinalIgnoreCase);
        foreach (var r in rows)
            r.MaterialName = names.GetValueOrDefault(r.MaterialNo.Trim());
        return null;
    }

    public async Task<BomCalcOutcome> CalculateAsync(IReadOnlyCollection<int> itemIds)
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

        // Mỗi item chỉ tính 1 lần (vd. tab cũ còn mở trang BOM trước khi item được tính).
        var done = await db.ResultCosts.AsNoTracking().Where(r => ids.Contains(r.ItemId)).Select(r => r.ItemId).ToListAsync();
        if (done.Count > 0)
        {
            var names = items.Where(i => done.Contains(i.Id)).Select(i => i.ItemNo);
            throw new BadRequestException($"Item đã được tính trước đó: {string.Join(", ", names)} (xem ở Lịch sử tính). Không có dữ liệu nào được tính.");
        }

        // Thời gian (phút) của item tại từng trạm (wo_config) + giá công đoạn từng trạm.
        var times = (await db.WoConfigs.AsNoTracking()
                .Where(w => ids.Contains(w.ItemId))
                .Select(w => new StationTime(w.ItemId, w.StationId, w.Time))
                .ToListAsync())
            .ToLookup(w => w.ItemId);
        var stations = await db.Stations.AsNoTracking()
            .ToDictionaryAsync(s => s.Id, s => (s.StationCode, s.StationCost));

        // Cùng một thời điểm / người tính cho cả lượt bấm Tính.
        var now = DateTime.UtcNow;
        var user = currentUser.Name;
        // Cấu hình (giá nhân công...) có hiệu lực tại thời điểm tính; trang kết quả tra lại đúng bộ giá trị này theo create_at.
        var config = (await configs.LoadAsync()).At(now);

        // Bảng giá đọc một lần cho cả lượt tính, ngoài transaction.
        var prices = await LoadPricesAsync();
        var itemNo = items.ToDictionary(i => i.Id, i => i.ItemNo);
        var warnings = new List<string>();
        var saved = new List<int>();

        foreach (var id in ids)
        {
            var cost = Compute(materials[id].ToList(), prices, times[id].ToList(), stations, config.LaborRate, out var problems);
            // Thiếu chi phí → không lưu, item vẫn ở trang BOM để tính sau khi bổ sung giá / thời gian.
            if (problems.Count > 0)
            {
                warnings.Add($"{itemNo[id]}: {string.Join("; ", problems)}");
                continue;
            }
            db.ResultCosts.Add(new ResultCost
            {
                ItemId = id, MaterialCost = cost.Material, LaborCost = cost.Labor, ProcessCost = cost.Process,
                CreateAt = now, CreateBy = user,
            });
            saved.Add(id);
        }

        if (saved.Count == 0)
            throw new BadRequestException("Không item nào đủ chi phí để lưu, các item vẫn ở trang BOM: " + string.Join(" | ", warnings));

        // Một lần SaveChanges = một transaction; trùng item_id (2 lần Tính cùng lúc) → UNIQUE chặn, không ghi gì.
        await db.SaveChangesAsync();
        return new BomCalcOutcome(saved, warnings);
    }

    /// <summary>
    /// Bảng giá từ store QES.dbo.getPriceProduct (không tham số, trả về toàn bộ báo giá đã duyệt), gom theo SKU.
    /// Không gọi được store → BadRequestException (không ghi gì).
    /// </summary>
    private async Task<ILookup<string, PriceProductDto>> LoadPricesAsync()
    {
        try
        {
            var rows = await priceProducts.GetAllAsync();
            return rows.Where(r => !string.IsNullOrWhiteSpace(r.SKU))
                .ToLookup(r => r.SKU!.Trim(), StringComparer.OrdinalIgnoreCase);
        }
        catch (BadRequestException ex)
        {
            throw new BadRequestException($"{ex.Message} Không có dữ liệu nào được tính.");
        }
    }

    /// <summary>
    /// Chi phí của một item.
    /// - Chi phí NVL = Σ Price(SKU = material_no) × bom. Chỉ cần một vật tư thiếu BOM, chưa có giá,
    ///   giá không phải VND hoặc có nhiều giá khác nhau → để trống (không hiện con số sai).
    /// - Chi phí nhân công = tổng thời gian công đoạn (Σ wo_config.time, phút) × <paramref name="laborRate"/>
    ///   (giá nhân công VND / phút, system_config.labor_rate lúc tính).
    /// - Chi phí công đoạn = Σ (thời gian tại trạm × station.station_cost). Trạm có thời gian &gt; 0 mà chưa có giá → để trống.
    /// - Item chưa có thời gian công đoạn → nhân công và công đoạn để trống.
    /// Mỗi tổng làm tròn đến hàng đơn vị (<see cref="RoundVnd"/>); lý do để trống trả về qua <paramref name="problems"/>.
    /// </summary>
    private static (decimal? Material, decimal? Labor, decimal? Process) Compute(
        List<MaterialItem> materials, ILookup<string, PriceProductDto> prices,
        List<StationTime> times, Dictionary<int, (string Code, decimal? Cost)> stations, decimal laborRate,
        out List<string> problems)
    {
        var materialProblems = new List<string>();
        decimal total = 0;
        foreach (var m in materials)
        {
            var sku = m.MaterialNo.Trim();
            var quotes = prices[sku].ToList();
            if (m.Bom is null) { materialProblems.Add($"{sku} chưa có BOM"); continue; }
            if (quotes.Count == 0) { materialProblems.Add($"{sku} chưa có giá"); continue; }

            var other = quotes.Select(q => q.Currency?.Trim() ?? "")
                .FirstOrDefault(c => !c.Equals("VND", StringComparison.OrdinalIgnoreCase));
            if (other is not null)
            { materialProblems.Add($"{sku} có giá bằng {(other == "" ? "(trống)" : other)}, chưa quy đổi VND"); continue; }

            var distinct = quotes.Where(q => q.Price is not null).Select(q => q.Price!.Value).Distinct().ToList();
            if (distinct.Count == 0) { materialProblems.Add($"{sku} chưa có giá"); continue; }
            if (distinct.Count > 1) { materialProblems.Add($"{sku} có {distinct.Count} giá khác nhau"); continue; }

            total += distinct[0] * m.Bom.Value;
        }

        problems = [];
        decimal? material = null, labor = null;
        if (materialProblems.Count == 0) material = RoundVnd(total);
        else problems.Add("Chi phí NVL — " + string.Join(", ", materialProblems));

        decimal? process = null;
        var totalMinutes = times.Sum(t => t.Time);
        if (totalMinutes <= 0)
        {
            problems.Add("Chi phí nhân công, công đoạn — chưa có thời gian công đoạn");
        }
        else
        {
            labor = RoundVnd(totalMinutes * laborRate);

            var noCost = times.Where(t => t.Time > 0 && stations.GetValueOrDefault(t.StationId).Cost is null)
                .Select(t => stations.TryGetValue(t.StationId, out var s) ? s.Code : $"trạm id {t.StationId}")
                .ToList();
            if (noCost.Count == 0)
                process = RoundVnd(times.Sum(t => t.Time * (stations.GetValueOrDefault(t.StationId).Cost ?? 0)));
            else
                problems.Add($"Chi phí công đoạn — trạm chưa có giá công đoạn: {string.Join(", ", noCost)}");
        }

        return (material, labor, process);
    }

    /// <summary>
    /// Làm tròn tổng chi phí đến hàng đơn vị VND như ROUND(x, 0) của Excel:
    /// .5 làm tròn ra xa số 0 (74,920.62 → 74,921; 74,920.5 → 74,921).
    /// </summary>
    private static decimal RoundVnd(decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero);

    private record StationTime(int ItemId, int StationId, decimal Time);

    public async Task<BomResultDto> GetResultAsync(IReadOnlyCollection<int> itemIds)
    {
        var ids = itemIds.Distinct().ToList();

        var stations = await db.Stations.AsNoTracking()
            .OrderBy(s => s.StationCode)
            .Select(s => new StationColumnDto(s.Id, s.StationCode, s.StationName, s.StationCost))
            .ToListAsync();

        var results = await (
            from r in db.ResultCosts.AsNoTracking()
            join i in db.Items.AsNoTracking() on r.ItemId equals i.Id
            where ids.Contains(r.ItemId)
            select new { r.ItemId, i.ItemNo, i.DwgNo, r.MaterialCost, r.LaborCost, r.ProcessCost, r.CreateAt, r.CreateBy })
            .ToListAsync();

        var times = (await db.WoConfigs.AsNoTracking()
                .Where(w => ids.Contains(w.ItemId))
                .Select(w => new { w.ItemId, w.StationId, w.Time })
                .ToListAsync())
            .ToLookup(w => w.ItemId);

        // Mỗi item hiện theo cấu hình (giá nhân công, tỉ giá, % USD) có hiệu lực lúc tính.
        var configHistory = await configs.LoadAsync();

        var byItem = results.ToDictionary(r => r.ItemId);
        var rows = ids.Where(byItem.ContainsKey).Select(id =>
        {
            var r = byItem[id];
            return new BomResultRowDto
            {
                ItemId = r.ItemId, ItemNo = r.ItemNo, DwgNo = r.DwgNo,
                MaterialCost = r.MaterialCost, LaborCost = r.LaborCost, ProcessCost = r.ProcessCost,
                CalculatedAt = r.CreateAt,
                CalculatedBy = r.CreateBy,
                Config = configHistory.At(r.CreateAt),
                Times = times[id].ToDictionary(w => w.StationId, w => w.Time),
            };
        }).ToList();

        return new BomResultDto { Stations = stations, Rows = rows };
    }
}
