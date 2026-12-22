namespace costmaster.Models;

// Entity ánh xạ bảng trong database QES (cấu hình cột ở Data/AppDbContext.cs, tạo bảng bằng database/QES_create_tables.sql).
// Không khai báo quan hệ / FK: các cột *_id chỉ lưu Id. Entity không đưa thẳng ra view.

public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
}

public class Item : BaseEntity
{
    public string ItemNo { get; set; } = null!;
    public string? DwgNo { get; set; }
    public string? Description { get; set; }
}

public class MaterialItem : BaseEntity
{
    /// <summary>Id của item (không có ràng buộc FK).</summary>
    public int ItemId { get; set; }
    public string MaterialNo { get; set; } = null!;
    /// <summary>Khối lượng, DECIMAL(18,6).</summary>
    public decimal? Weight { get; set; }
    /// <summary>Định mức BOM (số), DECIMAL(18,6).</summary>
    public decimal? Bom { get; set; }
}

public class Station : BaseEntity
{
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Giá công đoạn (VND / phút) — station_cost. NULL = chưa có giá.</summary>
    public decimal? StationCost { get; set; }
}

public class WoConfig : BaseEntity
{
    /// <summary>Id của item (không có ràng buộc FK).</summary>
    public int ItemId { get; set; }
    /// <summary>Id của station (không có ràng buộc FK).</summary>
    public int StationId { get; set; }
    public decimal Time { get; set; }
}

/// <summary>
/// Kết quả tính chi phí của một item (bảng results_cost). Mỗi item chỉ tính 1 lần, kết quả cố định
/// nên không có update_at (không kế thừa BaseEntity; CreateAt do service gán).
/// </summary>
public class ResultCost
{
    public int Id { get; set; }
    /// <summary>Id của item (không có ràng buộc FK).</summary>
    public int ItemId { get; set; }
    /// <summary>Chi phí NVL (VND), DECIMAL(18,2).</summary>
    public decimal? MaterialCost { get; set; }
    /// <summary>Chi phí nhân công (VND), DECIMAL(18,2).</summary>
    public decimal? LaborCost { get; set; }
    /// <summary>Chi phí công đoạn (VND), DECIMAL(18,2).</summary>
    public decimal? ProcessCost { get; set; }
    /// <summary>Thời điểm tính (UTC).</summary>
    public DateTime CreateAt { get; set; }
    /// <summary>Người tính.</summary>
    public string CreateBy { get; set; } = null!;
}

/// <summary>
/// Một giá trị cấu hình tính giá (bảng system_config). Không sửa / xóa dòng: mỗi lần đổi giá trị thêm 1 dòng mới,
/// nên không có update_at (không kế thừa BaseEntity; CreateAt do service gán).
/// </summary>
public class SystemConfig
{
    public int Id { get; set; }
    /// <summary>Tên cấu hình: labor_rate | usd_rate | usd_markup (xem <see cref="PricingConfig"/>).</summary>
    public string Key { get; set; } = null!;
    /// <summary>Giá trị, DECIMAL(18,6).</summary>
    public decimal Value { get; set; }
    /// <summary>Thời điểm bắt đầu áp dụng (UTC).</summary>
    public DateTime CreateAt { get; set; }
    /// <summary>Người sửa.</summary>
    public string CreateBy { get; set; } = null!;
}
