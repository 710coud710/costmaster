using System.ComponentModel.DataAnnotations;
using costmaster.DTOs.Common;

namespace costmaster.DTOs.WoConfigs;

public class WoConfigDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string? ItemNo { get; set; }
    public int StationId { get; set; }
    public string? StationCode { get; set; }
    public string? StationName { get; set; }
    public decimal Time { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
}

public class WoConfigRequest
{
    [Required]
    public int? ItemId { get; set; }

    [Required]
    public int? StationId { get; set; }

    [Required, Range(0.0001, 999999.9999)]
    public decimal? Time { get; set; }
}

public class WoConfigQuery : QueryParams
{
    public int? ItemId { get; set; }
    public int? StationId { get; set; }
}
