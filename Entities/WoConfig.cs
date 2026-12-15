namespace costmaster.Entities;

public class WoConfig : BaseEntity
{
    /// <summary>Id của item (không có ràng buộc FK).</summary>
    public int ItemId { get; set; }
    /// <summary>Id của station (không có ràng buộc FK).</summary>
    public int StationId { get; set; }
    public decimal Time { get; set; }
}
