using System.Globalization;
using System.Text;
using costmaster.Data;
using costmaster.DTOs.Import;
using costmaster.Entities;
using costmaster.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Services;

/// <summary>
/// Import file BOM: mỗi dòng là một vật tư của item.
/// Item phải đã có (tạo từ file capacity), tra theo item_no + dwg_no.
/// </summary>
public class BomImportService(AppDbContext db) : IBomImportService
{
    private static readonly string[] RequiredColumns = ["item_no", "dwg_no", "material_item", "weight", "bom"];
    private const decimal MaxValue = 999999999999.999999m; // DECIMAL(18,6)
    private const int MaxScale = 6;

    private record ParsedRow(int RowNo, Item Item, string MaterialNo, decimal? Weight, decimal? Bom);

    public async Task<BomImportResult> ImportAsync(Stream stream, bool dryRun)
    {
        var result = new BomImportResult { DryRun = dryRun };
        var errors = result.Errors;

        string text;
        using (var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true))
            text = await reader.ReadToEndAsync();

        var rows = CsvParser.Parse(text);
        if (rows.Count == 0)
        {
            errors.Add(new ImportError(1, null, "File rỗng."));
            return result;
        }

        // ---------- Header ----------
        var header = rows[0].Select(h => h.Trim()).ToList();
        var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in RequiredColumns)
        {
            var idx = header.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) errors.Add(new ImportError(1, name, $"Header thiếu cột '{name}'."));
            else col[name] = idx;
        }
        if (errors.Count > 0) return result;

        // ---------- Tra item ----------
        var dataRows = rows.Skip(1)
            .Select((cells, i) => (cells, rowNo: i + 2))
            .Where(r => !r.cells.All(string.IsNullOrWhiteSpace))
            .ToList();
        result.TotalRows = dataRows.Count;

        // File chỉ có header: không có gì để import → báo lỗi thay vì "thành công 0 dòng".
        if (dataRows.Count == 0)
        {
            errors.Add(new ImportError(1, null, "File không có dòng dữ liệu nào (chỉ có dòng header)."));
            return result;
        }

        string Cell(List<string> cells, string name) => col[name] < cells.Count ? cells[col[name]].Trim() : "";

        var itemNos = dataRows.Select(r => Cell(r.cells, "item_no")).Where(x => x.Length > 0).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => itemNos.Contains(i.ItemNo)).ToListAsync())
            .ToDictionary(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);

        // ---------- Dữ liệu ----------
        var parsed = new List<ParsedRow>();
        var seen = new Dictionary<(int, string), int>();

        foreach (var (cells, rowNo) in dataRows)
        {
            var itemNo = Cell(cells, "item_no");
            var dwgNo = Cell(cells, "dwg_no");
            var materialNo = Cell(cells, "material_item");
            var ok = true;

            Item? item = null;
            if (itemNo.Length == 0)
            { errors.Add(new ImportError(rowNo, "item_no", "item_no bị trống.")); ok = false; }
            else if (!items.TryGetValue(itemNo, out item))
            { errors.Add(new ImportError(rowNo, "item_no", $"Item '{itemNo}' chưa có, hãy import capacity trước.")); ok = false; }
            else if (dwgNo.Length > 0 && !string.Equals(dwgNo, item.DwgNo, StringComparison.OrdinalIgnoreCase))
            { errors.Add(new ImportError(rowNo, "dwg_no", $"dwg_no '{dwgNo}' không khớp với item '{itemNo}' (đang là '{item.DwgNo}').")); ok = false; }

            if (materialNo.Length == 0)
            { errors.Add(new ImportError(rowNo, "material_item", "material_item bị trống.")); ok = false; }
            else if (materialNo.Length > 50)
            { errors.Add(new ImportError(rowNo, "material_item", "material_item dài quá 50 ký tự.")); ok = false; }
            else if (item != null)
            {
                if (seen.TryGetValue((item.Id, materialNo.ToUpperInvariant()), out var first))
                { errors.Add(new ImportError(rowNo, "material_item", $"Vật tư '{materialNo}' của item '{itemNo}' trùng với dòng {first}.")); ok = false; }
                else seen[(item.Id, materialNo.ToUpperInvariant())] = rowNo;
            }

            var weight = ParseNumber(Cell(cells, "weight"), "weight", rowNo, errors, ref ok);
            var bom = ParseNumber(Cell(cells, "bom"), "bom", rowNo, errors, ref ok);

            if (ok) parsed.Add(new ParsedRow(rowNo, item!, materialNo, weight, bom));
        }

        if (errors.Count > 0) return result;

        // ---------- Đồng bộ với database ----------
        var itemIds = parsed.Select(p => p.Item.Id).Distinct().ToList();
        result.Items = itemIds.Count;

        var existing = await db.MaterialItems.Where(m => itemIds.Contains(m.ItemId)).ToListAsync();
        var existingByKey = existing.ToDictionary(m => (m.ItemId, m.MaterialNo.ToUpperInvariant()));
        var keep = new HashSet<int>();

        foreach (var p in parsed)
        {
            if (existingByKey.TryGetValue((p.Item.Id, p.MaterialNo.ToUpperInvariant()), out var m))
            {
                keep.Add(m.Id);
                if (m.MaterialNo != p.MaterialNo || m.Weight != p.Weight || m.Bom != p.Bom)
                {
                    m.MaterialNo = p.MaterialNo;
                    m.Weight = p.Weight;
                    m.Bom = p.Bom;
                    result.MaterialItems.Updated++;
                }
                else result.MaterialItems.Unchanged++;
            }
            else
            {
                if (!dryRun)
                    db.MaterialItems.Add(new MaterialItem { ItemId = p.Item.Id, MaterialNo = p.MaterialNo, Weight = p.Weight, Bom = p.Bom });
                result.MaterialItems.Created++;
            }
        }

        // Vật tư của item có trong file nhưng không còn trong file → xóa
        foreach (var m in existing.Where(m => !keep.Contains(m.Id)))
        {
            if (!dryRun) db.MaterialItems.Remove(m);
            result.MaterialItems.Deleted++;
        }

        if (!dryRun) await db.SaveChangesAsync(); // SaveChanges tự bọc transaction
        return result;
    }

    private static decimal? ParseNumber(string raw, string column, int rowNo, List<ImportError> errors, ref bool ok)
    {
        if (raw.Length == 0) return null;
        if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
        { errors.Add(new ImportError(rowNo, column, $"Giá trị '{raw}' không phải số.")); ok = false; return null; }
        if (v < 0)
        { errors.Add(new ImportError(rowNo, column, $"Giá trị '{raw}' không được âm.")); ok = false; return null; }
        if (v > MaxValue || decimal.Round(v, MaxScale) != v)
        { errors.Add(new ImportError(rowNo, column, $"Giá trị '{raw}' vượt quá giới hạn (tối đa {MaxScale} chữ số thập phân).")); ok = false; return null; }
        return v;
    }
}
