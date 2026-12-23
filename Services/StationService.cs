using QES.Data;
using QES.Helpers;
using QES.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace QES.Services;

///
/// Màn hình Danh sách công đoạn: danh sách trạm (station), thêm, sửa giá, tạm dừng / kích hoạt lại, lịch sử giá (modal).
/// Giá công đoạn ở bảng station_cost_history: dòng is_activate = 1 là giá hiện hành; đổi giá = thêm dòng mới, dòng cũ về 0.
/// Dùng chung: <see cref="LoadCostsAsync"/> (BomService: giá hiện hành khi Tính; giá lúc tính cho kết quả cũ chưa có calc_data).
///
public class StationService(AppDbContext db, IStringLocalizer<SharedResource> L)
{
    private IQueryable<StationDto> Query() => db.Stations.AsNoTracking().Select(x => new StationDto
    {
        Id = x.Id, StationCode = x.StationCode, StationName = x.StationName, Description = x.Description,
        IsActive = x.IsActive, CreateAt = x.CreateAt, UpdateAt = x.UpdateAt,
        // Giá hiện hành = dòng is_activate = 1 của trạm (tối đa 1 dòng, index lọc UQ_station_cost_history_active).
        StationCost = db.StationCostHistories.Where(h => h.StationId == x.Id && h.IsActivate)
            .Select(h => (decimal?)h.StationCost).FirstOrDefault(),
        CostFrom = db.StationCostHistories.Where(h => h.StationId == x.Id && h.IsActivate)
            .Select(h => (DateTime?)h.CreateAt).FirstOrDefault(),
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
            "costfrom" => query.OrderByDir(x => x.CostFrom, q.Desc),
            "createat" => query.OrderByDir(x => x.CreateAt, q.Desc),
            "updateat" => query.OrderByDir(x => x.UpdateAt, q.Desc),
            _ => query.OrderByDir(x => x.Id, q.Desc),
        };
        return query.ToPagedAsync(q);
    }

    ///
    /// Thêm công đoạn mới (đang hoạt động). Mã bắt buộc, không trùng (không phân biệt hoa / thường); mã và tên không đổi
    /// được sau khi thêm. Có giá → cùng transaction thêm dòng lịch sử giá đầu tiên, áp dụng từ lúc thêm.
    ///
    public async Task<StationDto> CreateAsync(StationFormModel f)
    {
        var code = f.StationCode?.Trim();
        if (string.IsNullOrEmpty(code))
            throw new BadRequestException(L["Validation.Required", L["Station.Code"].Value]);
        var name = f.StationName?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new BadRequestException(L["Validation.Required", L["Station.Name"].Value]);
        CheckCost(f.StationCost);
        if (await db.Stations.AnyAsync(x => x.StationCode == code))
            throw new ConflictException(L["Station.CodeExists", code]);

        var entity = new Station { StationCode = code, StationName = name };
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            try
            {
                db.Stations.Add(entity);
                await db.SaveChangesAsync();
                if (f.StationCost is { } cost)
                {
                    db.StationCostHistories.Add(new StationCostHistory
                    {
                        StationId = entity.Id, StationCost = cost, IsActivate = true,
                        CreateAt = entity.CreateAt, CreateBy = CurrentUser.Name,
                    });
                    await db.SaveChangesAsync();
                }
                await tx.CommitAsync();
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                // Cùng mã vừa được thêm ở thao tác khác → UQ_station_station_code chặn, không ghi gì.
                throw new ConflictException(L["Station.CodeExists", code]);
            }
        }
        return await Query().FirstAsync(x => x.Id == entity.Id);
    }

    ///
    /// Sửa giá công đoạn (mã, tên giữ nguyên). Giá khác giá hiện hành → trong một transaction: dòng đang áp dụng về
    /// is_activate = 0, thêm dòng mới is_activate = 1 áp dụng từ bây giờ. Giá không đổi → không ghi gì.
    /// Trạm đã có giá mà ô giá trống → BadRequestException. Giá vừa được đổi ở thao tác khác cùng lúc → ConflictException.
    ///
    public async Task<StationCostChange> UpdateCostAsync(StationCostFormModel f)
    {
        CheckCost(f.StationCost);
        var station = await FindAsync(f.Id);
        var current = await db.StationCostHistories.AsNoTracking()
            .Where(h => h.StationId == f.Id && h.IsActivate)
            .Select(h => (decimal?)h.StationCost)
            .FirstOrDefaultAsync();

        if (f.StationCost is not { } cost)
        {
            if (current is not null)
                throw new BadRequestException(L["Station.CostRequired", station.StationCode]);
            return new StationCostChange(station.StationCode, false, null);
        }
        if (current == cost)
            return new StationCostChange(station.StationCode, false, null);

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            // Đưa giá đang áp dụng về giá cũ trước rồi mới thêm giá mới: index lọc chỉ cho 1 dòng is_activate = 1 mỗi trạm.
            await db.StationCostHistories
                .Where(h => h.StationId == f.Id && h.IsActivate)
                .ExecuteUpdateAsync(s => s.SetProperty(h => h.IsActivate, false));
            var now = DateTime.UtcNow;
            db.StationCostHistories.Add(new StationCostHistory
            {
                StationId = f.Id, StationCost = cost, IsActivate = true, CreateAt = now, CreateBy = CurrentUser.Name,
            });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return new StationCostChange(station.StationCode, true, now);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new ConflictException(L["Station.CostConflict", station.StationCode]);
        }
    }

    /// Tạm dừng (isactive = 0) hoặc kích hoạt lại (isactive = 1) công đoạn. Không ảnh hưởng giá / lịch sử giá.
    public async Task<StationDto> SetActiveAsync(int id, bool isActive)
    {
        var entity = await FindAsync(id);
        entity.IsActive = isActive;
        await db.SaveChangesAsync();
        return await Query().FirstAsync(x => x.Id == id);
    }

    // ==================== Giá công đoạn (dùng chung với BomService) ====================

    ///
    /// Toàn bộ lịch sử giá công đoạn (mỗi lần đổi giá 1 dòng, số dòng nhỏ) để tra giá hiện hành (<see cref="StationCosts.Current"/>)
    /// và giá có hiệu lực lúc tính (<see cref="StationCosts.At"/>). BomService gọi khi Tính và khi hiện kết quả / xuất Excel.
    ///
    public async Task<StationCosts> LoadCostsAsync() =>
        new(await db.StationCostHistories.AsNoTracking()
            .Select(h => new StationCostEntry(h.Id, h.StationId, h.StationCost, h.IsActivate, h.CreateAt))
            .ToListAsync());

    // ==================== Lịch sử giá (modal) ====================

    ///
    /// Lịch sử giá của mọi trạm (kể cả đang ngưng), trạm theo mã, mỗi trạm dòng mới nhất trước; kèm giá trước và
    /// "áp dụng đến" (= Áp dụng từ của dòng kế tiếp cùng trạm, theo Id = thứ tự thêm). Mỗi năm chỉ đổi giá 1–2 lần
    /// nên đọc hết một lần, không phân trang.
    ///
    public async Task<List<StationPriceHistoryDto>> GetPriceHistoryAsync()
    {
        var stations = await db.Stations.AsNoTracking().OrderBy(s => s.StationCode)
            .Select(s => new { s.Id, s.StationCode, s.StationName, s.IsActive })
            .ToListAsync();
        var byStation = (await db.StationCostHistories.AsNoTracking().OrderBy(h => h.Id).ToListAsync())
            .ToLookup(h => h.StationId);

        return stations.Select(s =>
        {
            var list = byStation[s.Id].ToList();
            var rows = list.Select((h, i) => new StationCostHistoryRowDto
            {
                Id = h.Id, Cost = h.StationCost, IsActivate = h.IsActivate, CreateAt = h.CreateAt, CreateBy = h.CreateBy,
                PreviousCost = i > 0 ? list[i - 1].StationCost : null,
                AppliedTo = i < list.Count - 1 ? list[i + 1].CreateAt : null,
            }).Reverse().ToList();
            return new StationPriceHistoryDto
            {
                Id = s.Id, StationCode = s.StationCode, StationName = s.StationName, IsActive = s.IsActive, Rows = rows,
            };
        }).ToList();
    }

    private async Task<Station> FindAsync(int id)
        => await db.Stations.FindAsync(id) ?? throw new NotFoundException(L["Station.NotFoundById", id]);

    /// Giá công đoạn là DECIMAL(28,16): lưu và tính đúng từng số lẻ (vd. 6598.57879924141).
    /// Quá 16 chữ số thập phân thì từ chối, không tự làm tròn.
    private const int CostDecimals = 16;

    private void CheckCost(decimal? cost)
    {
        if (cost is { } v && decimal.Round(v, CostDecimals) != v)
            throw new BadRequestException(L["Validation.MaxDecimals", L["Field.StationCost"].Value, CostDecimals]);
    }

    /// Vi phạm UNIQUE: 2601 (unique index, vd. UQ_station_cost_history_active), 2627 (ràng buộc UNIQUE).
    private static bool IsUniqueViolation(DbUpdateException ex) => ex.InnerException is SqlException { Number: 2601 or 2627 };
}
