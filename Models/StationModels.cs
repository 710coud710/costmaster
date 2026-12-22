namespace costmaster.Models;

// Màn hình Danh sách công đoạn (/Stations): danh sách + sửa giá công đoạn.

public class StationDto
{
    public int Id { get; set; }
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    /// <summary>Giá công đoạn (VND / phút).</summary>
    public decimal? StationCost { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
    /// <summary>Số wo_config (công đoạn) đang dùng trạm này.</summary>
    public int ItemCount { get; set; }
}

public class StationQuery : QueryParams
{
    public override int DefaultPageSize => 25;

    public bool? IsActive { get; set; }
}

/// <summary>Trang danh sách công đoạn.</summary>
public class StationIndexViewModel
{
    public StationQuery Query { get; init; } = new();
    public List<StationDto> Items { get; init; } = [];
    public ListState State { get; init; } = null!;
}
