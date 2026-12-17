using System.ComponentModel.DataAnnotations;
using costmaster.DTOs.Items;

namespace costmaster.ViewModels.Items;

/// <summary>Form thêm / sửa product (item).</summary>
public class ItemFormModel
{
    public int Id { get; set; }

    [Display(Name = "Field.ItemNo")]
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(50, ErrorMessage = "Validation.MaxLength")]
    public string ItemNo { get; set; } = "";

    [Display(Name = "Field.DwgNo")]
    [StringLength(50, ErrorMessage = "Validation.MaxLength")]
    public string? DwgNo { get; set; }

    [Display(Name = "Field.Description")]
    [StringLength(255, ErrorMessage = "Validation.MaxLength")]
    public string? Description { get; set; }

    public ItemRequest ToRequest() => new() { ItemNo = ItemNo, DwgNo = DwgNo, Description = Description };

    public static ItemFormModel From(ItemDto d) => new()
    {
        Id = d.Id, ItemNo = d.ItemNo, DwgNo = d.DwgNo, Description = d.Description,
    };
}
