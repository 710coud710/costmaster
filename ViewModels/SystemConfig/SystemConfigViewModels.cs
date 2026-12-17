using System.ComponentModel.DataAnnotations;
using System.Globalization;
using costmaster.DTOs.Config;
using costmaster.Helpers;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace costmaster.ViewModels.SystemConfig;

/// <summary>Trang Cấu hình (GET / POST /SystemConfig): form sửa giá trị hiện hành + lịch sử thay đổi.</summary>
public class SystemConfigIndexViewModel
{
    public SystemConfigFormViewModel Form { get; set; } = new();

    /// <summary>Lịch sử thay đổi, mới nhất trước (không nhận từ form).</summary>
    [BindNever]
    public List<SystemConfigChangeDto> Changes { get; set; } = [];
}

/// <summary>Form 3 giá trị cấu hình tính giá.</summary>
public class SystemConfigFormViewModel
{
    [Display(Name = "Giá nhân công (VND/phút)")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [Range(typeof(decimal), "0.000001", "999999999999", ErrorMessage = "{0} phải lớn hơn 0.")]
    public decimal? LaborRate { get; set; }

    [Display(Name = "Tỉ giá (VND/USD)")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [Range(typeof(decimal), "0.000001", "999999999999", ErrorMessage = "{0} phải lớn hơn 0.")]
    public decimal? UsdRate { get; set; }

    [Display(Name = "Cộng thêm khi quy đổi USD (%)")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [Range(typeof(decimal), "0", "100", ErrorMessage = "{0} phải từ {1} đến {2}.")]
    public decimal? UsdMarkupPercent { get; set; }

    public PricingConfig ToConfig() => new(LaborRate!.Value, UsdRate!.Value, UsdMarkupPercent!.Value);

    public static SystemConfigFormViewModel From(PricingConfig c) => new()
    {
        LaborRate = Trim(c.LaborRate),
        UsdRate = Trim(c.UsdRate),
        UsdMarkupPercent = Trim(c.UsdMarkupPercent),
    };

    /// <summary>Bỏ số 0 thừa của cột DECIMAL(18,6) để ô nhập hiện "1916" thay vì "1916.000000".</summary>
    private static decimal Trim(decimal v) => decimal.Parse(Fmt.Num(v), CultureInfo.InvariantCulture);
}
