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
    /// Phiên bản của mã item (1, 2, ...), (ItemNo, Revision) duy nhất. Item đã tính (có results_cost) không sửa nữa:
    /// upload lại mã đó → phiên bản mới. Upload luôn ghi vào phiên bản mới nhất.
    public int Revision { get; set; } = 1;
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

/// Trạm / công đoạn. Giá công đoạn không nằm ở đây mà ở <see cref="StationCostHistory"/>.
public class Station : BaseEntity
{
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

///
/// Một lần đặt giá công đoạn (bảng station_cost_history). Không sửa giá trị / xóa dòng: đổi giá = thêm dòng mới
/// (IsActivate = true) và đưa dòng đang áp dụng về false, nên không có update_at (CreateAt do service gán).
///
public class StationCostHistory
{
    /// Unique index lọc (station_id) WHERE is_activate = 1: hai lần đổi giá cùng lúc cho một trạm thì một lần bị chặn.
    public const string ActiveIndexName = "UQ_station_cost_history_active";

    public int Id { get; set; }
    /// Id của station (không có ràng buộc FK).
    public int StationId { get; set; }
    /// Giá công đoạn (VND / phút), DECIMAL(28,16): lưu đủ số lẻ.
    public decimal StationCost { get; set; }
    /// true = giá đang áp dụng (mỗi trạm tối đa 1 dòng), false = giá cũ đã được thay.
    public bool IsActivate { get; set; }
    /// Thời điểm bắt đầu áp dụng (UTC); áp dụng đến CreateAt của dòng kế tiếp cùng trạm.
    public DateTime CreateAt { get; set; }
    /// Người đổi giá.
    public string CreateBy { get; set; } = null!;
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
    /// JSON dữ liệu lúc tính (<see cref="BomCalcSnapshot"/>); NULL = tính trước khi có cột.
    public string? CalcData { get; set; }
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
