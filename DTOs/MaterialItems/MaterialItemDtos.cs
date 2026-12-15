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
    public string? Bom { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
}

public class MaterialItemRequest
{
    [Required]
    public int? ItemId { get; set; }

    [Required, StringLength(50, MinimumLength = 1)]
    public string MaterialNo { get; set; } = null!;

    [Range(0, double.MaxValue)]
    public decimal? Weight { get; set; }

    [StringLength(100)]
    public string? Bom { get; set; }
}

public class MaterialItemQuery : QueryParams
{
    public int? ItemId { get; set; }
}
