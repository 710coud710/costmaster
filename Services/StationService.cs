using costmaster.Data;
using costmaster.Helpers;
using costmaster.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

/// <summary>Màn hình Danh sách công đoạn: danh sách trạm (station) và sửa giá công đoạn.</summary>
public class StationService(AppDbContext db, IStringLocalizer<SharedResource> L)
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

    /// <summary>Đổi giá công đoạn (VND / phút) của trạm; null = chưa có giá.</summary>
    public async Task<StationDto> SetCostAsync(int id, decimal? cost)
    {
        var entity = await db.Stations.FindAsync(id) ?? throw new NotFoundException(L["Station.NotFoundById", id]);
        entity.StationCost = cost;
        await db.SaveChangesAsync();
        return await Query().FirstAsync(x => x.Id == id);
    }
}
