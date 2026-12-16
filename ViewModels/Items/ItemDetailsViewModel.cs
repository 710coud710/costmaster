using costmaster.DTOs.Items;
using costmaster.DTOs.MaterialItems;
using costmaster.DTOs.WoConfigs;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace costmaster.ViewModels.Items;

/// <summary>Trang chi tiết product: thông tin item + công đoạn + vật tư.</summary>
public class ItemDetailsViewModel
{
    public ItemDto Item { get; init; } = null!;
    public List<WoConfigDto> WoConfigs { get; init; } = [];
    public List<StationOptionDto> AvailableStations { get; init; } = [];
    public List<MaterialItemDto> Materials { get; init; } = [];

    // Model rỗng cho các form (tên field có tiền tố NewWo., EditWo., ... — controller dùng [Bind(Prefix = ...)]).
    public WoConfigAddModel NewWo { get; init; } = new();
    public WoConfigEditModel EditWo { get; init; } = new();
    public MaterialFormModel NewMaterial { get; init; } = new();
    public MaterialFormModel EditMaterial { get; init; } = new();

    public IEnumerable<SelectListItem> StationOptions =>
        AvailableStations.Select(s => new SelectListItem($"{s.StationCode} - {s.StationName}", s.Id.ToString()));
}
