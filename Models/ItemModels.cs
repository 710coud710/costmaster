using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace QES.Models;

// Màn hình Products (/Items): danh sách, chi tiết item kèm công đoạn (wo_config) và vật tư (material_item).

public class ItemDto
{
    public int Id { get; set; }
    public string ItemNo { get; set; } = null!;
    /// Phiên bản của mã item (1, 2, ...).
    public int Revision { get; set; }
    /// Đã tính (có results_cost): chỉ xem, không sửa / xóa item, công đoạn, vật tư.
    public bool Calculated { get; set; }
    public string? DwgNo { get; set; }
    public string? Description { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }

    /// Số wo_config (số trạm item đi qua).
    public int StationCount { get; set; }
    /// Tổng thời gian các công đoạn (phút).
    public decimal TotalTime { get; set; }
    /// Số material_item của item.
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
    /// Trạm đang hoạt động (false nếu trạm ngưng hoặc không còn tồn tại).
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

/// Trạm có thể chọn khi thêm công đoạn cho item.
public class StationOptionDto
{
    public int Id { get; set; }
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
}

/// Trang danh sách Products.
public class ItemIndexViewModel
{
    public List<ItemDto> Items { get; init; } = [];
    public ListState State { get; init; } = null!;
    public QueryParams Query { get; init; } = new();
}

/// Trang chi tiết product: thông tin item + công đoạn + vật tư.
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

/// Form sửa product (item); service nhận thẳng form này.
public class ItemFormModel
{
    public int Id { get; set; }

    /// Chỉ để hiển thị (phiên bản ≥ 2 không đổi được Item No); server không đọc giá trị gửi lên.
    public int Revision { get; set; } = 1;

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
        Id = d.Id, Revision = d.Revision, ItemNo = d.ItemNo, DwgNo = d.DwgNo, Description = d.Description,
    };
}

/// Form thêm / sửa vật tư của item (Id = 0 khi thêm); service nhận thẳng form này.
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

/// Form thêm nhanh công đoạn trên trang chi tiết.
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

/// Form sửa công đoạn (modal): chỉ sửa time, trạm giữ nguyên.
public class WoConfigEditModel
{
    public int ItemId { get; set; }

    public int Id { get; set; }

    [Display(Name = "Field.TimeMinutes")]
    [Required(ErrorMessage = "Validation.Required")]
    [Range(0.0001, 999999.9999, ErrorMessage = "Validation.GreaterThanZeroMax")]
    public decimal? Time { get; set; }
}
