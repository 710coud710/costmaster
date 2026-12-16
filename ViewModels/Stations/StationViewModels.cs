using System.ComponentModel.DataAnnotations;
using costmaster.DTOs.Stations;
using costmaster.ViewModels.Shared;

namespace costmaster.ViewModels.Stations;

/// <summary>Trang danh sách Stations.</summary>
public class StationIndexViewModel
{
    public StationQuery Query { get; init; } = new();
    public List<StationDto> Items { get; init; } = [];
    public ListState State { get; init; } = null!;
}

/// <summary>Form thêm / sửa Station.</summary>
public class StationFormViewModel
{
    [Display(Name = "Station Code")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [StringLength(50, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string StationCode { get; set; } = "";

    [Display(Name = "Station Name")]
    [Required(ErrorMessage = "{0} là bắt buộc.")]
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string StationName { get; set; } = "";

    [Display(Name = "Description")]
    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? Description { get; set; }

    [Display(Name = "Hoạt động")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Giá công đoạn (VND/phút)")]
    [Range(typeof(decimal), "0", "999999999999", ErrorMessage = "{0} phải từ {1} trở lên.")]
    public decimal? StationCost { get; set; }

    public StationRequest ToRequest() => new()
    {
        StationCode = StationCode,
        StationName = StationName,
        Description = string.IsNullOrWhiteSpace(Description) ? null : Description,
        IsActive = IsActive,
        StationCost = StationCost,
    };

    public static StationFormViewModel From(StationDto d) => new()
    {
        StationCode = d.StationCode,
        StationName = d.StationName,
        Description = d.Description,
        IsActive = d.IsActive,
        StationCost = d.StationCost,
    };
}
