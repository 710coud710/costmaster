using System.ComponentModel.DataAnnotations;
using costmaster.DTOs.Common;

namespace costmaster.DTOs.MaterialItems;

public class MaterialItemDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string? ItemNo { get; set; }
    public string MaterialNo { get; set; } = null!;
    public decimal? Weight { get; set; }
    public decimal? Bom { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
}

public class MaterialItemRequest
{
    [Required]
    public int? ItemId { get; set; }

    [Required, StringLength(50, MinimumLength = 1)]
    public string MaterialNo { get; set; } = null!;

    [Range(typeof(decimal), "0", "999999999999.999999")]
    public decimal? Weight { get; set; }

    [Range(typeof(decimal), "0", "999999999999.999999")]
    public decimal? Bom { get; set; }
}

public class MaterialItemQuery : QueryParams
{
    public int? ItemId { get; set; }
}
