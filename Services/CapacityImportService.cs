using System.Globalization;
using System.Text;
using costmaster.Data;
using costmaster.DTOs.Import;
using costmaster.Entities;
using costmaster.Localization;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

public class CapacityImportService(AppDbContext db, IStringLocalizer<SharedResource> L) : ICapacityImportService
{
    // Các cột cố định; mọi cột khác trong header là station_code.
    private static readonly HashSet<string> FixedColumns =
        new(["no", "name", "item_no", "dwg_no", "total_h", "classify"], StringComparer.OrdinalIgnoreCase);

    private const decimal MaxTime = 999999.9999m; // DECIMAL(10,4)

    // Thông báo lỗi: không lặp lại tên cột (trang kiểm tra đã ghi "cột: ..."), giá trị đặt trong ngoặc kép.
    private string EmptyMessage => L["Import.CannotBeEmpty"];

    private record StationColumn(int Index, string Code, Station Station);
    private record ParsedRow(int RowNo, string ItemNo, string DwgNo, Dictionary<int, decimal> Times);

    public async Task<CapacityImportResult> ImportAsync(List<List<string>> rows, bool dryRun)
    {
        var result = new CapacityImportResult { DryRun = dryRun };
        var errors = result.Errors;

        if (rows.Count == 0)
        {
            errors.Add(new ImportError(1, null, L["Import.FileEmpty"]));
            return result;
        }

        // ---------- Header ----------
        var header = rows[0].Select(h => h.Trim()).ToList();
        int itemNoIdx = header.FindIndex(h => h.Equals("item_no", StringComparison.OrdinalIgnoreCase));
        int dwgNoIdx = header.FindIndex(h => h.Equals("dwg_no", StringComparison.OrdinalIgnoreCase));
        if (itemNoIdx < 0) errors.Add(new ImportError(1, null, L["Import.MissingColumn", "item_no"]));
        if (dwgNoIdx < 0) errors.Add(new ImportError(1, null, L["Import.MissingColumn", "dwg_no"]));

        var stationHeaders = header
            .Select((code, idx) => (code, idx))
            .Where(h => h.code.Length > 0 && !FixedColumns.Contains(h.code))
            .ToList();

        foreach (var dup in stationHeaders.GroupBy(h => h.code, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            errors.Add(new ImportError(1, dup.Key, L["Import.DuplicateColumn"]));

        // Danh sách trạm ít dòng → lấy hết: vừa tra cột trạm trong file, vừa kiểm tra file có đủ cột các trạm đang hoạt động.
        var allStations = await db.Stations.AsNoTracking().ToListAsync();
        var stationsByCode = allStations.ToDictionary(s => s.StationCode, StringComparer.OrdinalIgnoreCase);

        var stationCols = new List<StationColumn>();
        foreach (var (code, idx) in stationHeaders)
        {
            if (stationsByCode.TryGetValue(code, out var st)) stationCols.Add(new StationColumn(idx, st.StationCode, st));
            else errors.Add(new ImportError(1, code, L["Import.UnknownStation"]));
        }
        result.Stations = stationCols.Select(c => c.Code).Distinct().ToList();

        // File phải đủ cột của mọi trạm đang hoạt động (Metal002 ... Metal024); cột trạm ngưng hoạt động không bắt buộc.
        var present = stationHeaders.Select(h => h.code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = allStations.Where(s => s.IsActive && !present.Contains(s.StationCode))
            .Select(s => s.StationCode).Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (missing.Count > 0)
            errors.Add(new ImportError(1, null, L["Import.MissingStationColumns", string.Join(", ", missing.Select(c => $"\"{c}\""))]));

        if (errors.Count > 0) return result;

        // ---------- Dữ liệu ----------
        var parsed = new List<ParsedRow>();
        var seenItemNo = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var r = 1; r < rows.Count; r++)
        {
            var cells = rows[r];
            var rowNo = r + 1;
            string Cell(int i) => i < cells.Count ? cells[i].Trim() : "";

            if (cells.All(c => string.IsNullOrWhiteSpace(c))) continue;
            result.TotalRows++;

            var itemNo = Cell(itemNoIdx);
            var dwgNo = Cell(dwgNoIdx);
            var rowOk = true;

            if (itemNo.Length == 0) { errors.Add(new ImportError(rowNo, "item_no", EmptyMessage)); rowOk = false; }
            else if (itemNo.Length > 50) { errors.Add(new ImportError(rowNo, "item_no", L["Import.TooLong", 50])); rowOk = false; }
            else if (seenItemNo.TryGetValue(itemNo, out var firstRow))
            { errors.Add(new ImportError(rowNo, "item_no", L["Import.DuplicateOfRow", itemNo, firstRow])); rowOk = false; }
            else seenItemNo[itemNo] = rowNo;

            if (dwgNo.Length == 0) { errors.Add(new ImportError(rowNo, "dwg_no", EmptyMessage)); rowOk = false; }
            else if (dwgNo.Length > 50) { errors.Add(new ImportError(rowNo, "dwg_no", L["Import.TooLong", 50])); rowOk = false; }

            var times = new Dictionary<int, decimal>();
            foreach (var col in stationCols)
            {
                var raw = Cell(col.Index);
                if (raw.Length == 0)
                {
                    // Trạm đang hoạt động phải có giá trị (0 = item không đi qua trạm); trạm ngưng hoạt động được để trống.
                    if (col.Station.IsActive)
                    { errors.Add(new ImportError(rowNo, col.Code, EmptyMessage)); rowOk = false; }
                    continue;
                }

                if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                { errors.Add(new ImportError(rowNo, col.Code, L["Import.NotNumber", raw])); rowOk = false; continue; }
                if (v < 0)
                { errors.Add(new ImportError(rowNo, col.Code, L["Import.Negative", raw])); rowOk = false; continue; }
                if (v == 0) continue;
                if (v > MaxTime || decimal.Round(v, 4) != v)
                { errors.Add(new ImportError(rowNo, col.Code, L["Import.TimeOutOfRange", raw, MaxTime, 4])); rowOk = false; continue; }
                if (!col.Station.IsActive)
                { errors.Add(new ImportError(rowNo, col.Code, L["Import.StationInactive"])); rowOk = false; continue; }

                times[col.Station.Id] = v;
            }

            if (rowOk) parsed.Add(new ParsedRow(rowNo, itemNo, dwgNo, times));
        }

        // File chỉ có header: không có gì để import → báo lỗi thay vì "thành công 0 dòng".
        if (result.TotalRows == 0) errors.Add(new ImportError(1, null, L["Import.NoDataRows"]));
        if (errors.Count > 0) return result;

        // ---------- So sánh với database ----------
        var itemNos = parsed.Select(p => p.ItemNo).ToList();
        var existingItems = (await db.Items.Where(i => itemNos.Contains(i.ItemNo)).ToListAsync())
            .ToDictionary(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);

        var itemIds = existingItems.Values.Select(i => i.Id).ToList();
        var stationIds = stationCols.Select(c => c.Station.Id).Distinct().ToList();
        var existingConfigs = await db.WoConfigs
            .Where(w => itemIds.Contains(w.ItemId) && stationIds.Contains(w.StationId))
            .ToListAsync();
        var configsByItem = existingConfigs.ToLookup(w => w.ItemId);

        await using var tx = dryRun ? null : await db.Database.BeginTransactionAsync();

        // Item: tạo mới / cập nhật dwg_no
        var itemOfRow = new Dictionary<ParsedRow, Item>();
        foreach (var p in parsed)
        {
            if (existingItems.TryGetValue(p.ItemNo, out var item))
            {
                if (item.DwgNo != p.DwgNo) { item.DwgNo = p.DwgNo; result.Items.Updated++; }
                else result.Items.Unchanged++;
            }
            else
            {
                item = new Item { ItemNo = p.ItemNo, DwgNo = p.DwgNo };
                if (!dryRun) db.Items.Add(item);
                result.Items.Created++;
            }
            itemOfRow[p] = item;
        }

        if (!dryRun) await db.SaveChangesAsync(); // để có Id cho item mới

        // WO config: đồng bộ theo các trạm có trong header
        foreach (var p in parsed)
        {
            var item = itemOfRow[p];
            var current = item.Id == 0 ? [] : configsByItem[item.Id].ToDictionary(w => w.StationId);

            foreach (var stationId in stationIds)
            {
                var has = current.TryGetValue(stationId, out var cfg);
                var want = p.Times.TryGetValue(stationId, out var time);

                if (want && !has)
                {
                    if (!dryRun) db.WoConfigs.Add(new WoConfig { ItemId = item.Id, StationId = stationId, Time = time });
                    result.WoConfigs.Created++;
                }
                else if (want && has)
                {
                    if (cfg!.Time != time) { cfg.Time = time; result.WoConfigs.Updated++; }
                    else result.WoConfigs.Unchanged++;
                }
                else if (!want && has)
                {
                    if (!dryRun) db.WoConfigs.Remove(cfg!);
                    result.WoConfigs.Deleted++;
                }
            }
        }

        if (!dryRun)
        {
            await db.SaveChangesAsync();
            await tx!.CommitAsync();
        }
        return result;
    }
}
