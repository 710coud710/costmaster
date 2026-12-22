using System.ComponentModel.DataAnnotations;
using costmaster.DTOs.Common;

namespace costmaster.DTOs.Stations;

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

public class StationRequest
{
    [Required, StringLength(50, MinimumLength = 1)]
    public string StationCode { get; set; } = null!;

    [Required, StringLength(100, MinimumLength = 1)]
    public string StationName { get; set; } = null!;

    [StringLength(255)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    [Range(typeof(decimal), "0", "999999999999")]
    public decimal? StationCost { get; set; }
}

public class StationQuery : QueryParams
{
    public override int DefaultPageSize => 25;

    public bool? IsActive { get; set; }
}
