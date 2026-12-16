using System.ComponentModel.DataAnnotations;
using costmaster.DTOs.Items;

namespace costmaster.ViewModels.Items;

/// <summary>Form thêm / sửa product (item).</summary>
public class ItemFormModel
{
    public int Id { get; set; }

    [Display(Name = "Item No")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [StringLength(50, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string ItemNo { get; set; } = "";

    [Display(Name = "Dwg No")]
    [StringLength(50, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? DwgNo { get; set; }

    [Display(Name = "Description")]
    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? Description { get; set; }

    public ItemRequest ToRequest() => new() { ItemNo = ItemNo, DwgNo = DwgNo, Description = Description };

    public static ItemFormModel From(ItemDto d) => new()
    {
        Id = d.Id, ItemNo = d.ItemNo, DwgNo = d.DwgNo, Description = d.Description,
    };
}
