using costmaster.DTOs.Common;
using costmaster.DTOs.Items;
using costmaster.ViewModels.Shared;

namespace costmaster.ViewModels.Items;

/// <summary>Trang danh sách Products.</summary>
public class ItemIndexViewModel
{
    public List<ItemDto> Items { get; init; } = [];
    public ListState State { get; init; } = null!;
    public QueryParams Query { get; init; } = new();
}
