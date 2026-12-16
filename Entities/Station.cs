namespace costmaster.Entities;

public class Station : BaseEntity
{
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Giá công đoạn (VND / phút) — station_cost. NULL = chưa có giá.</summary>
    public decimal? StationCost { get; set; }
}
