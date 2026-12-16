namespace costmaster.Entities;

/// <summary>Kết quả tính chi phí của một item (bảng results_cost). Mỗi item 1 dòng.</summary>
public class ResultCost : BaseEntity
{
    /// <summary>Id của item (không có ràng buộc FK).</summary>
    public int ItemId { get; set; }
    /// <summary>Chi phí NVL (VND), DECIMAL(18,2).</summary>
    public decimal? MaterialCost { get; set; }
    /// <summary>Chi phí nhân công (VND), DECIMAL(18,2).</summary>
    public decimal? LaborCost { get; set; }
    /// <summary>Chi phí công đoạn (VND), DECIMAL(18,2).</summary>
    public decimal? ProcessCost { get; set; }
}
