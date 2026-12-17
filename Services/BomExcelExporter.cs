using System.Globalization;
using ClosedXML.Excel;
using costmaster.DTOs.Bom;
using costmaster.Helpers;
using costmaster.ViewModels.Bom;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

/// <summary>
/// Xuất bảng kết quả tính (cùng bố cục trang /Bom/Result: header 2 dòng) ra file Excel .xlsx.
/// Số được ghi dạng số (Excel tính toán được), không phải chuỗi đã định dạng.
/// </summary>
public static class BomExcelExporter
{
    private const string MoneyFormat = "#,##0";
    private const string StationCostFormat = "#,##0.00";
    /// <summary>Định dạng kế toán: "$" canh trái, số canh phải (như mẫu "$ 10.49").</summary>
    private const string UsdFormat = "_(\"$\"* #,##0.00_);_(\"$\"* (#,##0.00);_(\"$\"* \"-\"??_);_(@_)";

    /// <summary>Tên file: bang_tinh_gia_tkl_yyyyMMdd_HHmmss.xlsx (giờ Việt Nam).</summary>
    public static string FileName(DateTime utcNow) =>
        $"bang_tinh_gia_tkl_{utcNow.AddHours(7).ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}.xlsx";

    /// <param name="L">Bản dịch theo ngôn ngữ đang chọn (tiêu đề, header, tên sheet).</param>
    public static byte[] Build(BomResultDto data, DateTime utcNow, IStringLocalizer L)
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
        var first = data.Rows.Min(r => r.CalculatedAt);
        var last = data.Rows.Max(r => r.CalculatedAt);
        // ws.Cell(2, 1).Value =
        //     $"{data.Rows.Count} item · " +
        //     (Fmt.Time(first) == Fmt.Time(last) ? $"{Fmt.Time(last)}" : $"{Fmt.Time(first)} - {Fmt.Time(last)}") +
        //     $" · {string.Join(", ", data.Rows.Select(r => r.CalculatedBy).Distinct())}";
        // ws.Range(2, 1, 2, lastCol).Merge().Style.Font.SetItalic();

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
        for (var i = 0; i < stations.Count; i++)
        {
            var c = ws.Cell(top, colStation + i);
            if (stations[i].Cost is { } cost) c.Value = cost;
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

        AddExchangeSheet(wb, data, L);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// Sheet "Tỉ giá" (tab "Giá bán kinh doanh" trên web): mỗi item × mỗi mức Lot (1, 2, 5, 10, 20) một dòng — Item, Item Name = DWG No,
    /// Lot, VND = đơn giá mức đó, USD = ROUND(VND / tỉ giá × (1 + % cộng thêm), 2) theo cấu hình lúc tính của item
    /// (<see cref="DTOs.Config.PricingConfig.UsdOf"/>, = công thức Excel =ROUND(E/$H$1*1.05,2) với 26,266 và +5%).
    /// </summary>
    private static void AddExchangeSheet(XLWorkbook wb, BomResultDto data, IStringLocalizer L)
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
