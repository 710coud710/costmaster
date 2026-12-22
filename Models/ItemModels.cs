using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace costmaster.Models;

// Màn hình Products (/Items): danh sách, chi tiết item kèm công đoạn (wo_config) và vật tư (material_item).

public class ItemDto
{
    public int Id { get; set; }
    public string ItemNo { get; set; } = null!;
    public string? DwgNo { get; set; }
    public string? Description { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }

    /// <summary>Số wo_config (số trạm item đi qua).</summary>
    public int StationCount { get; set; }
    /// <summary>Tổng thời gian các công đoạn (phút).</summary>
    public decimal TotalTime { get; set; }
    /// <summary>Số material_item của item.</summary>
    public int MaterialCount { get; set; }
}

public class WoConfigDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string? ItemNo { get; set; }
    public int StationId { get; set; }
    public string? StationCode { get; set; }
    public string? StationName { get; set; }
    /// <summary>Trạm đang hoạt động (false nếu trạm ngưng hoặc không còn tồn tại).</summary>
    public bool StationActive { get; set; }
    public decimal Time { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
}

public class MaterialItemDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string? ItemNo { get; set; }
    public string MaterialNo { get; set; } = null!;
    public decimal? Weight { get; set; }
    public decimal? Bom { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
}

/// <summary>Trạm có thể chọn khi thêm công đoạn cho item.</summary>
public class StationOptionDto
{
    public int Id { get; set; }
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
}

/// <summary>Trang danh sách Products.</summary>
public class ItemIndexViewModel
{
    public List<ItemDto> Items { get; init; } = [];
    public ListState State { get; init; } = null!;
    public QueryParams Query { get; init; } = new();
}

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

/// <summary>Form sửa product (item); service nhận thẳng form này.</summary>
public class ItemFormModel
{
    public int Id { get; set; }

    [Display(Name = "Field.ItemNo")]
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(50, ErrorMessage = "Validation.MaxLength")]
    public string ItemNo { get; set; } = "";

    [Display(Name = "Field.DwgNo")]
    [StringLength(50, ErrorMessage = "Validation.MaxLength")]
    public string? DwgNo { get; set; }

    [Display(Name = "Field.Description")]
    [StringLength(255, ErrorMessage = "Validation.MaxLength")]
    public string? Description { get; set; }

    public static ItemFormModel From(ItemDto d) => new()
    {
        Id = d.Id, ItemNo = d.ItemNo, DwgNo = d.DwgNo, Description = d.Description,
    };
}

/// <summary>Form thêm / sửa vật tư của item (Id = 0 khi thêm); service nhận thẳng form này.</summary>
public class MaterialFormModel
{
    public int ItemId { get; set; }

    public int Id { get; set; }

    [Display(Name = "Field.MaterialNo")]
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(50, ErrorMessage = "Validation.MaxLength")]
    public string MaterialNo { get; set; } = "";

    [Display(Name = "Field.Weight")]
    [Range(typeof(decimal), "0", "999999999999.999999", ErrorMessage = "Validation.NonNegative",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Weight { get; set; }

    [Display(Name = "Field.Bom")]
    [Range(typeof(decimal), "0", "999999999999.999999", ErrorMessage = "Validation.NonNegative",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Bom { get; set; }
}

/// <summary>Form thêm nhanh công đoạn trên trang chi tiết.</summary>
public class WoConfigAddModel
{
    public int ItemId { get; set; }

    [Display(Name = "Field.Station")]
    [Required(ErrorMessage = "Validation.SelectStation")]
    public int? StationId { get; set; }

    [Display(Name = "Field.TimeMinutes")]
    [Required(ErrorMessage = "Validation.Required")]
    [Range(0.0001, 999999.9999, ErrorMessage = "Validation.GreaterThanZeroMax")]
    public decimal? Time { get; set; }
}

/// <summary>Form sửa công đoạn (modal): chỉ sửa time, trạm giữ nguyên.</summary>
public class WoConfigEditModel
{
    public int ItemId { get; set; }

    public int Id { get; set; }

    [Display(Name = "Field.TimeMinutes")]
    [Required(ErrorMessage = "Validation.Required")]
    [Range(0.0001, 999999.9999, ErrorMessage = "Validation.GreaterThanZeroMax")]
    public decimal? Time { get; set; }
}
