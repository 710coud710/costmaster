namespace costmaster.Entities;

public class MaterialItem : BaseEntity
{
    /// <summary>Id của item (không có ràng buộc FK).</summary>
    public int ItemId { get; set; }
    public string MaterialNo { get; set; } = null!;
    public decimal? Weight { get; set; }
    public string? Bom { get; set; }
}
