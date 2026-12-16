using System.ComponentModel.DataAnnotations;
using costmaster.DTOs.MaterialItems;

namespace costmaster.ViewModels.Items;

/// <summary>Form thêm / sửa vật tư của item (Id = 0 khi thêm).</summary>
public class MaterialFormModel
{
    public int ItemId { get; set; }

    public int Id { get; set; }

    [Display(Name = "Material No")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [StringLength(50, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string MaterialNo { get; set; } = "";

    [Display(Name = "Weight")]
    [Range(typeof(decimal), "0", "999999999999.999999", ErrorMessage = "{0} phải là số ≥ 0.",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Weight { get; set; }

    [Display(Name = "BOM")]
    [Range(typeof(decimal), "0", "999999999999.999999", ErrorMessage = "{0} phải là số ≥ 0.",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Bom { get; set; }

    public MaterialItemRequest ToRequest(int itemId) => new()
    {
        ItemId = itemId, MaterialNo = MaterialNo, Weight = Weight, Bom = Bom,
    };
}
