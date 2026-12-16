namespace costmaster.ViewModels.Import;

public class ImportIndexViewModel
{
    /// <summary>Tab đang mở: "capacity" | "bom".</summary>
    public string ActiveType { get; set; } = ImportTypes.Capacity;
    public int MaxFileSizeMB { get; set; }
}
