namespace QES.Models;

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
    /// Id của item (không có ràng buộc FK).
    public int ItemId { get; set; }
    public string MaterialNo { get; set; } = null!;
    /// Khối lượng, DECIMAL(18,6).
    public decimal? Weight { get; set; }
    /// Định mức BOM (số), DECIMAL(18,6).
    public decimal? Bom { get; set; }
}

public class Station : BaseEntity
{
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    /// Giá công đoạn (VND / phút) — station_cost. NULL = chưa có giá.
    public decimal? StationCost { get; set; }
}

public class WoConfig : BaseEntity
{
    /// Id của item (không có ràng buộc FK).
    public int ItemId { get; set; }
    /// Id của station (không có ràng buộc FK).
    public int StationId { get; set; }
    public decimal Time { get; set; }
}

/// 
/// Kết quả tính chi phí của một item (bảng results_cost). Mỗi item chỉ tính 1 lần, kết quả cố định
/// nên không có update_at (không kế thừa BaseEntity; CreateAt do service gán).
/// 
public class ResultCost
{
    public int Id { get; set; }
    /// Id của item (không có ràng buộc FK).
    public int ItemId { get; set; }
    /// Chi phí NVL (VND), DECIMAL(18,2).
    public decimal? MaterialCost { get; set; }
    /// Chi phí nhân công (VND), DECIMAL(18,2).
    public decimal? LaborCost { get; set; }
    /// Chi phí công đoạn (VND), DECIMAL(18,2).
    public decimal? ProcessCost { get; set; }
    /// Thời điểm tính (UTC).
    public DateTime CreateAt { get; set; }
    /// Người tính.
    public string CreateBy { get; set; } = null!;
}

/// 
/// Một giá trị cấu hình tính giá (bảng system_config). Không sửa / xóa dòng: mỗi lần đổi giá trị thêm 1 dòng mới,
/// nên không có update_at (không kế thừa BaseEntity; CreateAt do service gán).
/// 
public class SystemConfig
{
    public int Id { get; set; }
    /// Tên cấu hình: labor_rate | usd_rate | usd_markup (xem <see cref="PricingConfig"/>).
    public string Key { get; set; } = null!;
    /// Giá trị, DECIMAL(18,6).
    public decimal Value { get; set; }
    /// Thời điểm bắt đầu áp dụng (UTC).
    public DateTime CreateAt { get; set; }
    /// Người sửa.
    public string CreateBy { get; set; } = null!;
}
