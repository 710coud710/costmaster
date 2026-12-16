namespace costmaster.ViewModels.Import;

/// <summary>Loại file import: chỉ nhận "capacity" hoặc "bom".</summary>
public static class ImportTypes
{
    public const string Capacity = "capacity";
    public const string Bom = "bom";

    /// <summary>Chuẩn hóa về "capacity" | "bom"; giá trị khác → null.</summary>
    public static string? Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        Capacity => Capacity,
        Bom => Bom,
        _ => null,
    };

    public static string Label(string type) => type == Bom ? "BOM" : "Capacity";
}
