using System.ComponentModel.DataAnnotations;

namespace QES.Models;

// Màn hình Danh sách công đoạn (/Stations): danh sách, thêm, sửa giá, tạm dừng / kích hoạt lại,
// lịch sử giá (modal). Giá công đoạn lưu ở bảng station_cost_history.

public class StationDto
{
    public int Id { get; set; }
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    /// Giá công đoạn hiện hành (VND / phút): dòng station_cost_history có is_activate = 1; null = chưa có giá.
    public decimal? StationCost { get; set; }
    /// Thời điểm giá hiện hành bắt đầu áp dụng (UTC); null = chưa có giá.
    public DateTime? CostFrom { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
    /// Số wo_config (công đoạn) đang dùng trạm này.
    public int ItemCount { get; set; }
}

public class StationQuery : QueryParams
{
    public override int DefaultPageSize => 25;

    public bool? IsActive { get; set; }
}

/// Form modal "Thêm công đoạn": mã, tên (không đổi được sau khi thêm), giá (để trống = chưa có giá).
public class StationFormModel
{
    [Display(Name = "Station.Code")]
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(50, ErrorMessage = "Validation.MaxLength")]
    public string StationCode { get; set; } = "";

    [Display(Name = "Station.Name")]
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(100, ErrorMessage = "Validation.MaxLength")]
    public string StationName { get; set; } = "";

    /// Giá công đoạn (VND / phút); để trống = chưa có giá (không ghi lịch sử giá).
    [Display(Name = "Field.StationCost")]
    [Range(typeof(decimal), "0", "999999999999", ErrorMessage = "Validation.Range",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? StationCost { get; set; }
}

///
/// Form modal "Sửa giá": chỉ đổi giá, mã và tên giữ nguyên. Giá khác giá hiện hành → thêm 1 dòng station_cost_history
/// (áp dụng từ lúc lưu), dòng đang áp dụng về is_activate = 0. Trạm đã có giá thì không bỏ trống được.
///
public class StationCostFormModel
{
    public int Id { get; set; }

    [Display(Name = "Field.StationCost")]
    [Range(typeof(decimal), "0", "999999999999", ErrorMessage = "Validation.Range",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? StationCost { get; set; }
}

/// Kết quả "Sửa giá": mã trạm, có thêm dòng lịch sử giá không (giá có đổi), thời điểm giá mới bắt đầu áp dụng (UTC).
public record StationCostChange(string StationCode, bool Changed, DateTime? AppliedFrom);

/// Trang danh sách công đoạn.
public class StationIndexViewModel
{
    public StationQuery Query { get; init; } = new();
    public List<StationDto> Items { get; init; } = [];
    public ListState State { get; init; } = null!;
    /// Lịch sử giá của mọi trạm (theo mã) cho modal Lịch sử giá.
    public List<StationPriceHistoryDto> PriceHistory { get; init; } = [];
}

// ---------- Giá công đoạn theo thời điểm (dùng chung với BomService) ----------

/// Một dòng station_cost_history dùng để tra giá.
public record StationCostEntry(int Id, int StationId, decimal Cost, bool IsActivate, DateTime CreateAt);

///
/// Toàn bộ lịch sử giá công đoạn (station_cost_history) của mọi trạm:
/// - <see cref="Current"/>: giá hiện hành = dòng is_activate = 1 (nút Tính).
/// - <see cref="At"/>: giá có hiệu lực tại một thời điểm (trang kết quả / Excel hiện giá lúc tính).
///
public class StationCosts
{
    private readonly ILookup<int, StationCostEntry> byStation;

    public StationCosts(IEnumerable<StationCostEntry> entries)
    {
        // Theo Id = thứ tự thêm (dòng chỉ được thêm, không sửa thời điểm).
        byStation = entries.OrderBy(e => e.Id).ToLookup(e => e.StationId);
    }

    /// Giá hiện hành của trạm (dòng is_activate = 1); không có → null (chưa có giá).
    public decimal? Current(int stationId) => byStation[stationId].FirstOrDefault(e => e.IsActivate)?.Cost;

    ///
    /// Giá có hiệu lực tại thời điểm <paramref name="utc"/>: dòng mới nhất của trạm có CreateAt &lt;= thời điểm, kể cả dòng
    /// đã về is_activate = 0. Trạm chưa có giá lúc đó (giá đầu tiên đặt sau thời điểm này) → null, giống lúc Tính:
    /// trạm chưa có giá thì chi phí công đoạn để trống. Giá chuyển từ DB cũ / giá ban đầu lấy CreateAt = station.create_at
    /// nên mọi kết quả tính sau khi có trạm đều tìm được giá.
    ///
    public decimal? At(int stationId, DateTime utc) =>
        byStation[stationId].LastOrDefault(e => e.CreateAt <= utc)?.Cost;
}

// ---------- Lịch sử giá (modal trên trang Stations) ----------

/// Lịch sử giá của một trạm, mới nhất trước (mỗi năm chỉ đổi 1–2 lần nên trang tải sẵn lịch sử của mọi trạm).
public class StationPriceHistoryDto
{
    public int Id { get; set; }
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
    public bool IsActive { get; set; }
    public List<StationCostHistoryRowDto> Rows { get; set; } = [];
}

/// Một dòng lịch sử giá: một lần đặt giá của trạm, kèm giá trước đó và khoảng thời gian áp dụng.
public class StationCostHistoryRowDto
{
    public int Id { get; set; }
    /// Giá của lần đặt này (VND / phút).
    public decimal Cost { get; set; }
    /// Giá của dòng liền trước cùng trạm; null = giá đầu tiên của trạm.
    public decimal? PreviousCost { get; set; }
    /// true = giá đang áp dụng.
    public bool IsActivate { get; set; }
    /// Áp dụng từ (UTC).
    public DateTime CreateAt { get; set; }
    /// Áp dụng đến (UTC) = CreateAt của dòng kế tiếp cùng trạm; null = đang áp dụng.
    public DateTime? AppliedTo { get; set; }
    public string CreateBy { get; set; } = null!;

    /// Chênh lệch so với giá trước; null = giá đầu tiên.
    public decimal? Diff => PreviousCost is { } p ? Cost - p : null;

    /// Chênh lệch theo % giá trước; giá trước = 0 hoặc không có → null. Quá giới hạn decimal (giá trước rất nhỏ,
    /// vd. 0.0000000000000001 → 999999999999) → null, không làm lỗi trang.
    public decimal? DiffPercent
    {
        get
        {
            if (PreviousCost is not { } p || p == 0) return null;
            try { return (Cost - p) / p * 100m; }
            catch (OverflowException) { return null; }
        }
    }
}
