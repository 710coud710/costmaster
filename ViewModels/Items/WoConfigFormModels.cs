using System.ComponentModel.DataAnnotations;

namespace costmaster.ViewModels.Items;

/// <summary>Form thêm nhanh công đoạn trên trang chi tiết.</summary>
public class WoConfigAddModel
{
    public int ItemId { get; set; }

    [Display(Name = "Trạm")]
    [Required(ErrorMessage = "Vui lòng chọn trạm.")]
    public int? StationId { get; set; }

    [Display(Name = "Time (phút)")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [Range(0.0001, 999999.9999, ErrorMessage = "{0} phải lớn hơn 0 và không quá {2}.")]
    public decimal? Time { get; set; }
}

/// <summary>Form sửa công đoạn (modal): chỉ sửa time, trạm giữ nguyên.</summary>
public class WoConfigEditModel
{
    public int ItemId { get; set; }

    public int Id { get; set; }

    [Display(Name = "Time (phút)")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [Range(0.0001, 999999.9999, ErrorMessage = "{0} phải lớn hơn 0 và không quá {2}.")]
    public decimal? Time { get; set; }
}
