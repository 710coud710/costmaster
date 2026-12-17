namespace costmaster.Entities;

/// <summary>
/// Một giá trị cấu hình tính giá (bảng system_config). Không sửa / xóa dòng: mỗi lần đổi giá trị thêm 1 dòng mới,
/// nên không có update_at (không kế thừa BaseEntity; CreateAt do service gán).
/// </summary>
public class SystemConfig
{
    public int Id { get; set; }
    /// <summary>Tên cấu hình: labor_rate | usd_rate | usd_markup (xem <see cref="DTOs.Config.PricingConfig"/>).</summary>
    public string Key { get; set; } = null!;
    /// <summary>Giá trị, DECIMAL(18,6).</summary>
    public decimal Value { get; set; }
    /// <summary>Thời điểm bắt đầu áp dụng (UTC).</summary>
    public DateTime CreateAt { get; set; }
    /// <summary>Người sửa.</summary>
    public string CreateBy { get; set; } = null!;
}
