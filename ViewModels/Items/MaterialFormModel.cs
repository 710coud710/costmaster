using System.ComponentModel.DataAnnotations;
using costmaster.DTOs.MaterialItems;

namespace costmaster.ViewModels.Items;

/// <summary>Form thêm / sửa vật tư của item (Id = 0 khi thêm).</summary>
public class MaterialFormModel
{
    public int ItemId { get; set; }

    public int Id { get; set; }

    [Display(Name = "Field.MaterialNo")]
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(50, ErrorMessage = "Validation.MaxLength")]
    public string MaterialNo { get; set; } = "";

    [Display(Name = "Field.Weight")]
    [Range(typeof(decimal), "0", "999999999999.999999", ErrorMessage = "Validation.NonNegative",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Weight { get; set; }

    [Display(Name = "Field.Bom")]
    [Range(typeof(decimal), "0", "999999999999.999999", ErrorMessage = "Validation.NonNegative",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Bom { get; set; }

    public MaterialItemRequest ToRequest(int itemId) => new()
    {
        ItemId = itemId, MaterialNo = MaterialNo, Weight = Weight, Bom = Bom,
    };
}
