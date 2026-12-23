using System.Globalization;
using ClosedXML.Excel;
using QES.Data;
using QES.Helpers;
using QES.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace QES.Services;

/// 
/// Màn hình BOM: danh sách vật tư (material_item JOIN item), nút Tính (lưu results_cost), trang kết quả và xuất Excel.
/// Dùng chung: <see cref="PriceProductService.GetAllAsync"/> (bảng giá), <see cref="SystemConfigService.LoadAsync"/> (cấu hình),
/// <see cref="StationService.LoadCostsAsync"/> (giá công đoạn hiện hành, bảng station_cost_history).
/// Dữ liệu lúc tính của từng item lưu ở results_cost.calc_data (<see cref="BomCalcSnapshot"/>).
/// </>
public class BomService(AppDbContext db, PriceProductService priceProducts, SystemConfigService configs,
    StationService stationService, IStringLocalizer<SharedResource> L)
{
    // ==================== Danh sách BOM ====================

    /// Danh sách material_item kèm ItemNo / DWGNo (chỉ đọc) của các item CHƯA tính: tìm kiếm, sắp xếp, phân trang.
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

    /// 
    /// Điền Material Name cho các dòng (thường là một trang) từ store getPriceProduct, khớp SKU = material_no.
    /// Store lỗi → trả về thông báo lỗi (danh sách vẫn hiện, cột để trống); bình thường → null.
    /// 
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

    // ==================== Nút Tính ====================

    /// 
    /// Tính riêng từng item (dùng toàn bộ material_item của item) và thêm vào results_cost trong một transaction.
    /// Item thiếu một trong 3 chi phí → không lưu (vẫn ở trang BOM), kèm cảnh báo; không item nào lưu được → BadRequestException.
    /// 
    public async Task<BomCalcOutcome> CalculateAsync(IReadOnlyCollection<int> itemIds)
    {
        var ids = itemIds.Distinct().ToList();
        if (ids.Count == 0)
            throw new BadRequestException(L["Bom.SelectAtLeastOne"]);

        var items = await db.Items.AsNoTracking()
            .Where(i => ids.Contains(i.Id))
            .Select(i => new { i.Id, i.ItemNo })
            .ToListAsync();
        var missing = ids.Except(items.Select(i => i.Id)).ToList();
        if (missing.Count > 0)
            throw new BadRequestException(L["Bom.ItemsNotFound", string.Join(", ", missing)]);

        // Mỗi item tính từ TOÀN BỘ vật tư của nó (kể cả dòng không hiện trên trang đang xem).
        var materials = (await db.MaterialItems.AsNoTracking()
                .Where(m => ids.Contains(m.ItemId))
                .ToListAsync())
            .ToLookup(m => m.ItemId);
        var noMaterial = items.Where(i => !materials[i.Id].Any()).Select(i => i.ItemNo).ToList();
        if (noMaterial.Count > 0)
            throw new BadRequestException(L["Bom.ItemsWithoutMaterial", string.Join(", ", noMaterial)]);

        // Mỗi item chỉ tính 1 lần (vd. tab cũ còn mở trang BOM trước khi item được tính).
        var done = await db.ResultCosts.AsNoTracking().Where(r => ids.Contains(r.ItemId)).Select(r => r.ItemId).ToListAsync();
        if (done.Count > 0)
        {
            var names = items.Where(i => done.Contains(i.Id)).Select(i => i.ItemNo);
            throw new BadRequestException(L["Bom.ItemsAlreadyCalculated", string.Join(", ", names)]);
        }

        // Thời gian (phút) của item tại từng trạm (wo_config) + giá công đoạn hiện hành từng trạm
        // (station_cost_history, dòng is_activate = 1; không có → chưa có giá).
        var times = (await db.WoConfigs.AsNoTracking()
                .Where(w => ids.Contains(w.ItemId))
                .Select(w => new StationTime(w.ItemId, w.StationId, w.Time))
                .ToListAsync())
            .ToLookup(w => w.ItemId);
        var costs = await stationService.LoadCostsAsync();
        // Mọi trạm (kể cả tạm dừng) kèm giá hiện hành; chụp vào calc_data của từng item cùng thời gian của item.
        var stations = (await db.Stations.AsNoTracking()
                .OrderBy(s => s.StationCode)
                .Select(s => new { s.Id, s.StationCode, s.StationName })
                .ToListAsync())
            .Select(s => new BomCalcStation(s.Id, s.StationCode, s.StationName, costs.Current(s.Id), 0))
            .ToList();
        var stationById = stations.ToDictionary(s => s.Id, s => (s.Code, s.Cost));

        // Cùng một thời điểm / người tính cho cả lượt bấm Tính.
        var now = DateTime.UtcNow;
        // Cấu hình (giá nhân công...) có hiệu lực tại thời điểm tính; lưu vào calc_data để trang kết quả hiện lại đúng giá trị này.
        var config = (await configs.LoadAsync()).At(now);

        // Bảng giá đọc một lần cho cả lượt tính, ngoài transaction.
        var prices = await LoadPricesAsync();
        var itemNo = items.ToDictionary(i => i.Id, i => i.ItemNo);
        var warnings = new List<string>();
        var saved = new List<int>();

        foreach (var id in ids)
        {
            var itemTimes = times[id].ToList();
            var cost = Compute(materials[id].ToList(), prices, itemTimes, stationById, config.LaborRate, out var problems);
            // Thiếu chi phí → không lưu, item vẫn ở trang BOM để tính sau khi bổ sung giá / thời gian.
            if (problems.Count > 0)
            {
                warnings.Add($"{itemNo[id]}: {string.Join("; ", problems)}");
                continue;
            }
            var time = itemTimes.ToDictionary(t => t.StationId, t => t.Time);
            var snapshot = new BomCalcSnapshot(config,
                stations.Select(s => s with { Time = time.GetValueOrDefault(s.Id) }).ToList(),
                cost.Materials);
            db.ResultCosts.Add(new ResultCost
            {
                ItemId = id, MaterialCost = cost.Material, LaborCost = cost.Labor, ProcessCost = cost.Process,
                CreateAt = now, CreateBy = CurrentUser.Name, CalcData = snapshot.ToJson(),
            });
            saved.Add(id);
        }

        if (saved.Count == 0)
            throw new BadRequestException(L["Bom.NothingSaved", string.Join(" | ", warnings)]);

        // Một lần SaveChanges = một transaction; trùng item_id (2 lần Tính cùng lúc) → UNIQUE chặn, không ghi gì.
        await db.SaveChangesAsync();
        return new BomCalcOutcome(saved, warnings);
    }

    /// 
    /// Bảng giá từ store QES.dbo.getPriceProduct (không tham số, trả về toàn bộ báo giá đã duyệt), gom theo SKU.
    /// Không gọi được store → BadRequestException (không ghi gì).
    /// 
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
            throw new BadRequestException(L["Bom.NothingCalculatedAfter", ex.Message]);
        }
    }

    /// 
    /// Chi phí của một item.
    /// - Chi phí NVL = Σ Price(SKU = material_no) × bom. Chỉ cần một vật tư thiếu BOM, chưa có giá,
    ///   giá không phải VND hoặc có nhiều giá khác nhau → để trống (không hiện con số sai).
    /// - Chi phí nhân công = tổng thời gian công đoạn (Σ wo_config.time, phút) × <paramref name="laborRate"/>
    ///   (giá nhân công VND / phút, system_config.labor_rate lúc tính).
    /// - Chi phí công đoạn = Σ (thời gian tại trạm × giá công đoạn hiện hành của trạm, station_cost_history is_activate = 1).
    ///   Trạm có thời gian &gt; 0 mà chưa có giá → để trống.
    /// - Item chưa có thời gian công đoạn → nhân công và công đoạn để trống.
    /// Mỗi tổng làm tròn đến hàng đơn vị (<see cref="RoundVnd"/>); lý do để trống trả về qua <paramref name="problems"/>.
    /// Materials: các vật tư đã tính được (SKU, BOM, đơn giá, thành tiền) để lưu vào calc_data.
    ///
    private (decimal? Material, decimal? Labor, decimal? Process, List<BomCalcMaterial> Materials) Compute(
        List<MaterialItem> materials, ILookup<string, PriceProductDto> prices,
        List<StationTime> times, Dictionary<int, (string Code, decimal? Cost)> stations, decimal laborRate,
        out List<string> problems)
    {
        var materialProblems = new List<string>();
        var lines = new List<BomCalcMaterial>();
        decimal total = 0;
        foreach (var m in materials)
        {
            var sku = m.MaterialNo.Trim();
            var quotes = prices[sku].ToList();
            if (m.Bom is null) { materialProblems.Add(L["Bom.ProblemNoBom", sku]); continue; }
            if (quotes.Count == 0) { materialProblems.Add(L["Bom.ProblemNoPrice", sku]); continue; }

            var other = quotes.Select(q => q.Currency?.Trim() ?? "")
                .FirstOrDefault(c => !c.Equals("VND", StringComparison.OrdinalIgnoreCase));
            if (other is not null)
            { materialProblems.Add(L["Bom.ProblemNotVnd", sku, other == "" ? L["Common.Empty"].Value : other]); continue; }

            var distinct = quotes.Where(q => q.Price is not null).Select(q => q.Price!.Value).Distinct().ToList();
            if (distinct.Count == 0) { materialProblems.Add(L["Bom.ProblemNoPrice", sku]); continue; }
            if (distinct.Count > 1) { materialProblems.Add(L["Bom.ProblemMultiplePrices", sku, distinct.Count]); continue; }

            var line = new BomCalcMaterial(sku, m.Bom.Value, distinct[0], distinct[0] * m.Bom.Value);
            lines.Add(line);
            total += line.Cost;
        }

        problems = [];
        decimal? material = null, labor = null;
        if (materialProblems.Count == 0) material = RoundVnd(total);
        else problems.Add(L["Bom.ProblemMaterialCost", string.Join(", ", materialProblems)]);

        decimal? process = null;
        var totalMinutes = times.Sum(t => t.Time);
        if (totalMinutes <= 0)
        {
            problems.Add(L["Bom.ProblemNoTime"]);
        }
        else
        {
            labor = RoundVnd(totalMinutes * laborRate);

            var noCost = times.Where(t => t.Time > 0 && stations.GetValueOrDefault(t.StationId).Cost is null)
                .Select(t => stations.TryGetValue(t.StationId, out var s) ? s.Code : L["Bom.StationId", t.StationId].Value)
                .ToList();
            if (noCost.Count == 0)
                process = RoundVnd(times.Sum(t => t.Time * (stations.GetValueOrDefault(t.StationId).Cost ?? 0)));
            else
                problems.Add(L["Bom.ProblemNoStationCost", string.Join(", ", noCost)]);
        }

        return (material, labor, process, lines);
    }

    /// 
    /// Làm tròn tổng chi phí đến hàng đơn vị VND như ROUND(x, 0) của Excel:
    /// .5 làm tròn ra xa số 0 (74,920.62 → 74,921; 74,920.5 → 74,921).
    /// 
    private static decimal RoundVnd(decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero);

    private record StationTime(int ItemId, int StationId, decimal Time);

    // ==================== Trang kết quả ====================

    ///
    /// Kết quả đã lưu của các item (item chưa có results_cost bị bỏ qua), theo thứ tự itemIds.
    /// Cấu hình, giá công đoạn, thời gian và cột trạm lấy từ calc_data (dữ liệu lúc tính), không theo dữ liệu hiện tại.
    ///
    public async Task<BomResultViewModel> GetResultAsync(IReadOnlyCollection<int> itemIds)
    {
        var ids = itemIds.Distinct().ToList();

        var results = await (
            from r in db.ResultCosts.AsNoTracking()
            join i in db.Items.AsNoTracking() on r.ItemId equals i.Id
            where ids.Contains(r.ItemId)
            select new { r.ItemId, i.ItemNo, i.DwgNo, r.MaterialCost, r.LaborCost, r.ProcessCost, r.CreateAt, r.CreateBy, r.CalcData })
            .ToListAsync();

        var snapshots = results.Where(r => r.CalcData is not null)
            .ToDictionary(r => r.ItemId, r => BomCalcSnapshot.FromJson(r.CalcData!));
        var old = results.Where(r => r.CalcData is null).Select(r => (r.ItemId, r.CreateAt)).ToList();
        if (old.Count > 0)
            foreach (var (id, s) in await RebuildSnapshotsAsync(old))
                snapshots[id] = s;

        // Cột trạm = các trạm có lúc tính của những item đang xem (trạm thêm sau không hiện với item tính trước đó).
        var stations = snapshots.Values.SelectMany(s => s.Stations)
            .DistinctBy(s => s.Id)
            .OrderBy(s => s.Code, StringComparer.OrdinalIgnoreCase)
            .Select(s => new StationColumnDto(s.Id, s.Code, s.Name))
            .ToList();

        var byItem = results.ToDictionary(r => r.ItemId);
        var rows = ids.Where(byItem.ContainsKey).Select(id =>
        {
            var r = byItem[id];
            var s = snapshots[id];
            return new BomResultRowDto
            {
                ItemId = r.ItemId, ItemNo = r.ItemNo, DwgNo = r.DwgNo,
                MaterialCost = r.MaterialCost, LaborCost = r.LaborCost, ProcessCost = r.ProcessCost,
                CalculatedAt = r.CreateAt,
                CalculatedBy = r.CreateBy,
                Config = s.Config,
                StationCosts = s.Stations.ToDictionary(x => x.Id, x => x.Cost),
                Times = s.Stations.Where(x => x.Time != 0).ToDictionary(x => x.Id, x => x.Time),
            };
        }).ToList();

        return new BomResultViewModel { Stations = stations, Rows = rows };
    }

    ///
    /// Item tính trước khi có cột calc_data (NULL): dựng lại dữ liệu lúc tính từ lịch sử giá công đoạn / cấu hình
    /// tại create_at. Thời gian lấy theo wo_config hiện tại (không còn bản cũ); không có danh sách vật tư.
    ///
    private async Task<Dictionary<int, BomCalcSnapshot>> RebuildSnapshotsAsync(List<(int ItemId, DateTime CreateAt)> rows)
    {
        var ids = rows.Select(r => r.ItemId).ToList();
        var stations = await db.Stations.AsNoTracking()
            .Select(s => new { s.Id, s.StationCode, s.StationName })
            .ToListAsync();
        var costs = await stationService.LoadCostsAsync();
        var configHistory = await configs.LoadAsync();
        var times = (await db.WoConfigs.AsNoTracking()
                .Where(w => ids.Contains(w.ItemId))
                .Select(w => new { w.ItemId, w.StationId, w.Time })
                .ToListAsync())
            .ToLookup(w => w.ItemId);

        return rows.ToDictionary(r => r.ItemId, r =>
        {
            var time = times[r.ItemId].ToDictionary(w => w.StationId, w => w.Time);
            return new BomCalcSnapshot(configHistory.At(r.CreateAt),
                stations.Select(s => new BomCalcStation(s.Id, s.StationCode, s.StationName,
                    costs.At(s.Id, r.CreateAt), time.GetValueOrDefault(s.Id))).ToList(),
                []);
        });
    }

    // ==================== Xuất Excel ====================
    // Cùng bố cục trang /Bom/Result (header 2 dòng). Số được ghi dạng số (Excel tính toán được), không phải chuỗi đã định dạng.

    private const string MoneyFormat = "#,##0";
    private const string StationCostFormat = "#,##0.00";
    /// Định dạng kế toán: "$" canh trái, số canh phải (như mẫu "$ 10.49").
    private const string UsdFormat = "_(\"$\"* #,##0.00_);_(\"$\"* (#,##0.00);_(\"$\"* \"-\"??_);_(@_)";

    /// Tên file: bang_tinh_gia_tkl_yyyyMMdd_HHmmss.xlsx (giờ Việt Nam).
    public static string ExcelFileName(DateTime utcNow) =>
        $"bang_tinh_gia_tkl_{utcNow.AddHours(7).ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}.xlsx";

    /// File .xlsx của bảng kết quả; tiêu đề, header, tên sheet theo ngôn ngữ đang chọn.
    public byte[] ExportExcel(BomResultViewModel data)
    {
        var tiers = BomResultViewModel.PriceTiers;
        var stations = data.Stations;

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(L["Result.PriceTab"].Value);

        // Cột: Item, Mã bản vẽ, Giá gốc, các cột đơn giá, 3 chi phí, các trạm, Total.
        var colPrice = 3;
        var colCost = colPrice + 1 + tiers.Count;
        var colStation = colCost + 3;
        var colTotal = colStation + stations.Count;
        var lastCol = colTotal;

        // ---- Tiêu đề ----
        ws.Cell(1, 1).Value = L["Result.Heading"].Value;
        ws.Range(1, 1, 1, lastCol).Merge().Style.Font.SetBold().Font.SetFontSize(14);

        // ---- Header dòng trên (4): Giá gốc, %, đơn giá nhân công, giá công đoạn trạm ----
        const int top = 4, head = 5, firstData = 6;
        ws.Cell(top, colPrice).Value = L["Result.BasePrice"].Value;
        for (var i = 0; i < tiers.Count; i++)
        {
            var c = ws.Cell(top, colPrice + 1 + i);
            c.Value = tiers[i].Percent / 100m;
            c.Style.NumberFormat.Format = "0.00%";
        }
        // Giá nhân công lúc tính; item tính với cấu hình khác nhau → "a / b" như trang kết quả.
        ws.Cell(top, colCost + 1).Value = L["Result.UnitPrice"].Value + "\n"
            + L["Result.PerMinute", BomResultViewModel.ConfigText(data.Rows, c => c.LaborRate, v => Fmt.Money(v))].Value;
        // Giá công đoạn lúc tính: một giá → ô số (đủ số lẻ); item tính với giá khác nhau → chữ "a / b" như trang kết quả.
        for (var i = 0; i < stations.Count; i++)
        {
            var c = ws.Cell(top, colStation + i);
            var costs = BomResultViewModel.StationCostsOf(data.Rows, stations[i].Id);
            if (costs.Count == 1) c.Value = costs[0];
            else if (costs.Count > 1) c.Value = string.Join(" / ", costs.Select(v => Fmt.Money2(v)));
            c.Style.NumberFormat.Format = StationCostFormat;
        }

        // ---- Header dòng dưới (5): tên cột ----
        ws.Cell(head, 1).Value = L["Field.Item"].Value;
        ws.Cell(head, 2).Value = L["Field.DrawingNo"].Value;
        var advUnitPrice = L["Result.AdvUnitPrice"].Value;
        ws.Cell(head, colPrice).Value = advUnitPrice + "\n" + L["Result.Pcs", 1].Value;
        for (var i = 0; i < tiers.Count; i++)
            ws.Cell(head, colPrice + 1 + i).Value = advUnitPrice + "\n" + L["Result.Pcs", tiers[i].Quantity].Value;
        ws.Cell(head, colCost).Value = L["Result.MaterialCost"].Value + "\n(VND)";
        ws.Cell(head, colCost + 1).Value = L["Result.LaborCost"].Value + "\n(VND)";
        ws.Cell(head, colCost + 2).Value = L["Result.ProcessCost"].Value + "\n(VND)";
        for (var i = 0; i < stations.Count; i++)
            ws.Cell(head, colStation + i).Value = stations[i].Code;
        ws.Cell(head, colTotal).Value = L["Result.Total"].Value;

        var header = ws.Range(top, 1, head, lastCol);
        header.Style.Font.SetBold()
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
            .Alignment.SetVertical(XLAlignmentVerticalValues.Center)
            .Alignment.SetWrapText();

        // ---- Dữ liệu ----
        var row = firstData;
        foreach (var r in data.Rows)
        {
            ws.Cell(row, 1).Value = r.ItemNo;
            ws.Cell(row, 2).Value = r.DwgNo;
            var basePrice = BomResultViewModel.BasePriceOf(r.CostSum);
            SetMoney(ws.Cell(row, colPrice), basePrice);
            for (var i = 0; i < tiers.Count; i++)
                SetMoney(ws.Cell(row, colPrice + 1 + i), tiers[i].PriceOf(basePrice));
            SetMoney(ws.Cell(row, colCost), r.MaterialCost);
            SetMoney(ws.Cell(row, colCost + 1), r.LaborCost);
            SetMoney(ws.Cell(row, colCost + 2), r.ProcessCost);
            for (var i = 0; i < stations.Count; i++)
                ws.Cell(row, colStation + i).Value = r.Times.TryGetValue(stations[i].Id, out var t) ? t : 0m;
            ws.Cell(row, colTotal).Value = r.TotalTime;
            ws.Cell(row, colTotal).Style.Font.SetBold();
            row++;
        }

        var table = ws.Range(top, 1, Math.Max(row - 1, head), lastCol);
        table.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin)
            .Border.SetInsideBorder(XLBorderStyleValues.Thin);

        // ---- Độ rộng cột, cố định header + cột Item khi cuộn ----
        ws.Column(1).Width = 16;
        ws.Column(2).Width = 18;
        ws.Columns(colPrice, colCost + 2).Width = 17;
        ws.Columns(colStation, colTotal).Width = 11;
        ws.Row(head).Height = 45;
        ws.Row(top).Height = 30;
        ws.SheetView.Freeze(head, 1);

        AddExchangeSheet(wb, data);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// 
    /// Sheet "Tỉ giá" (tab "Giá bán kinh doanh" trên web): mỗi item × mỗi mức Lot (1, 2, 5, 10, 20) một dòng — Item, Item Name = DWG No,
    /// Lot, VND = đơn giá mức đó, USD = ROUND(VND / tỉ giá × (1 + % cộng thêm), 2) theo cấu hình lúc tính của item
    /// (<see cref="PricingConfig.UsdOf"/>, = công thức Excel =ROUND(E/$H$1*1.05,2) với 26,266 và +5%).
    /// 
    private void AddExchangeSheet(XLWorkbook wb, BomResultViewModel data)
    {
        var tiers = BomResultViewModel.PriceTiers;
        var ws = wb.Worksheets.Add(L["Result.RateSheet"].Value);

        string[] headers = [L["Field.Item"].Value, L["Result.ItemName"].Value, L["Field.Lot"].Value, "VND", "USD"];
        for (var i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).Value = headers[i];
        ws.Range(1, 1, 1, headers.Length).Style.Font.SetBold()
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        var row = 2;
        foreach (var r in data.Rows)
        {
            var basePrice = BomResultViewModel.BasePriceOf(r.CostSum);
            foreach (var tier in tiers)
            {
                ws.Cell(row, 1).Value = r.ItemNo;
                ws.Cell(row, 2).Value = r.DwgNo;
                ws.Cell(row, 3).Value = tier.Quantity;
                var vnd = tier.PriceOf(basePrice);
                SetMoney(ws.Cell(row, 4), vnd);
                var usd = ws.Cell(row, 5);
                if (r.Config.UsdOf(vnd) is { } u) usd.Value = u;
                usd.Style.NumberFormat.Format = UsdFormat;
                row++;
            }
        }

        var lastRow = Math.Max(row - 1, 1);
        ws.Range(1, 1, lastRow, headers.Length).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin)
            .Border.SetInsideBorder(XLBorderStyleValues.Thin);
        ws.Range(1, 1, lastRow, headers.Length).SetAutoFilter();
        ws.Column(1).Width = 16;
        ws.Column(2).Width = 45;
        ws.Column(3).Width = 8;
        ws.Columns(4, 5).Width = 13;
        ws.SheetView.FreezeRows(1);
    }

    private static void SetMoney(IXLCell cell, decimal? value)
    {
        if (value is { } v) cell.Value = v;
        cell.Style.NumberFormat.Format = MoneyFormat;
    }
}
