namespace costmaster.Entities;

public class Item : BaseEntity
{
    public string ItemNo { get; set; } = null!;
    public string? DwgNo { get; set; }
    public string? Description { get; set; }
}
