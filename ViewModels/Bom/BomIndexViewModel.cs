using costmaster.DTOs.Bom;
using costmaster.ViewModels.Shared;

namespace costmaster.ViewModels.Bom;

/// <summary>Trang Chi tiết BOM.</summary>
public class BomIndexViewModel
{
    public BomQuery Query { get; init; } = new();
    public List<BomRowDto> Rows { get; init; } = [];
    public ListState State { get; init; } = null!;

    /// <summary>Lựa chọn đang chọn ở ô select cạnh nút Tính (giữ lại sau khi bấm Tính).</summary>
    public string? CalcOption { get; init; }

    /// <summary>Các lựa chọn "Hiển thị N dòng".</summary>
    public static readonly int[] PageSizes = [10, 25, 50, 100];
}

/// <summary>
/// Các lựa chọn của ô select cạnh nút "Tính" trên trang BOM.
/// TẠM THỜI là giá trị mẫu — thay bằng các lựa chọn thật khi bổ sung logic Tính
/// (chỉ cần sửa danh sách này; Value được gửi lên POST /Bom/Calculate).
/// </summary>
public static class BomCalcOptions
{
    public static readonly IReadOnlyList<(string Value, string Label)> All =
    [
        ("1", "Lựa chọn 1"),
        ("2", "Lựa chọn 2"),
        ("3", "Lựa chọn 3"),
    ];

    /// <summary>Nhãn của lựa chọn; null nếu giá trị không có trong danh sách.</summary>
    public static string? LabelOf(string? value) => All.FirstOrDefault(o => o.Value == value).Label;
}
