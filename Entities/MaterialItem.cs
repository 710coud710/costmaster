namespace costmaster.Entities;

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
