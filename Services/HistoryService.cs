using QES.Data;
using QES.Models;
using Microsoft.EntityFrameworkCore;

namespace QES.Services;

/// Màn hình Lịch sử tính: đọc lại các kết quả đã lưu trong results_cost.
public class HistoryService(AppDbContext db)
{
    /// Giờ Việt Nam = UTC+7 (không có giờ mùa hè); DB lưu UTC.
    private static readonly TimeSpan VnOffset = TimeSpan.FromHours(7);

    /// Kết quả đã tính (results_cost JOIN item): tìm kiếm, lọc theo ngày tính, sắp xếp, phân trang.
    public Task<PagedResult<HistoryRowDto>> GetListAsync(HistoryQuery q)
    {
        var query =
            from r in db.ResultCosts.AsNoTracking()
            join i in db.Items.AsNoTracking() on r.ItemId equals i.Id
            select new { r, i };

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => x.i.ItemNo.Contains(s) || (x.i.DwgNo != null && x.i.DwgNo.Contains(s)));
        }
        // Ngày theo giờ Việt Nam: [from 00:00, to + 1 ngày 00:00) đổi sang UTC → dùng index IX_results_cost_create_at.
        if (q.From is { } from)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue) - VnOffset;
            query = query.Where(x => x.r.CreateAt >= fromUtc);
        }
        if (q.To is { } to)
        {
            var toUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue) - VnOffset;
            query = query.Where(x => x.r.CreateAt < toUtc);
        }

        var rows = query.Select(x => new HistoryRowDto
        {
            ItemId = x.i.Id, ItemNo = x.i.ItemNo, Revision = x.i.Revision, DwgNo = x.i.DwgNo,
            MaterialCost = x.r.MaterialCost, LaborCost = x.r.LaborCost, ProcessCost = x.r.ProcessCost,
            CreateAt = x.r.CreateAt, CreateBy = x.r.CreateBy,
        });

        var sorted = q.SortKey switch
        {
            // Các phiên bản của cùng mã item nằm liền nhau, theo số phiên bản.
            "itemno" => q.Desc
                ? rows.OrderByDescending(x => x.ItemNo).ThenByDescending(x => x.Revision)
                : rows.OrderBy(x => x.ItemNo).ThenBy(x => x.Revision),
            "dwgno" => rows.OrderByDir(x => x.DwgNo, q.Desc),
            "baseprice" => rows.OrderByDir(x => x.MaterialCost + x.LaborCost + x.ProcessCost, q.Desc),
            "materialcost" => rows.OrderByDir(x => x.MaterialCost, q.Desc),
            "laborcost" => rows.OrderByDir(x => x.LaborCost, q.Desc),
            "processcost" => rows.OrderByDir(x => x.ProcessCost, q.Desc),
            "createby" => rows.OrderByDir(x => x.CreateBy, q.Desc),
            "createat" => rows.OrderByDir(x => x.CreateAt, q.Desc),
            // Mặc định: mới tính nằm trên.
            _ => rows.OrderByDescending(x => x.CreateAt),
        };
        // Thứ tự phụ cố định để phân trang ổn định.
        return sorted.ThenByDescending(x => x.CreateAt).ThenBy(x => x.ItemNo).ToPagedAsync(q);
    }
}
