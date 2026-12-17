using System.ComponentModel.DataAnnotations;

namespace costmaster.ViewModels.Items;

/// <summary>Form thêm nhanh công đoạn trên trang chi tiết.</summary>
public class WoConfigAddModel
{
    public int ItemId { get; set; }

    [Display(Name = "Field.Station")]
    [Required(ErrorMessage = "Validation.SelectStation")]
    public int? StationId { get; set; }

    [Display(Name = "Field.TimeMinutes")]
    [Required(ErrorMessage = "Validation.Required")]
    [Range(0.0001, 999999.9999, ErrorMessage = "Validation.GreaterThanZeroMax")]
    public decimal? Time { get; set; }
}

/// <summary>Form sửa công đoạn (modal): chỉ sửa time, trạm giữ nguyên.</summary>
public class WoConfigEditModel
{
    public int ItemId { get; set; }

    public int Id { get; set; }

    [Display(Name = "Field.TimeMinutes")]
    [Required(ErrorMessage = "Validation.Required")]
    [Range(0.0001, 999999.9999, ErrorMessage = "Validation.GreaterThanZeroMax")]
    public decimal? Time { get; set; }
}
