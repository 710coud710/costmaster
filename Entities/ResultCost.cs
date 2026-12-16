namespace costmaster.Entities;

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
