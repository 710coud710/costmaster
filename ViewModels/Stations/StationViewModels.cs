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
    [Display(Name = "Field.StationCode")]
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(50, ErrorMessage = "Validation.MaxLength")]
    public string StationCode { get; set; } = "";

    [Display(Name = "Field.StationName")]
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(100, ErrorMessage = "Validation.MaxLength")]
    public string StationName { get; set; } = "";

    [Display(Name = "Field.Description")]
    [StringLength(255, ErrorMessage = "Validation.MaxLength")]
    public string? Description { get; set; }

    [Display(Name = "Field.Active")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Field.StationCost")]
    [Range(typeof(decimal), "0", "999999999999", ErrorMessage = "Validation.MinValue")]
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
