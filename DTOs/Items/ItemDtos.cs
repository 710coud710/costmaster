using System.ComponentModel.DataAnnotations;

namespace costmaster.DTOs.Items;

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

/// <summary>Body dùng chung cho tạo và cập nhật.</summary>
public class ItemRequest
{
    [Required, StringLength(50, MinimumLength = 1)]
    public string ItemNo { get; set; } = null!;

    [StringLength(50)]
    public string? DwgNo { get; set; }

    [StringLength(255)]
    public string? Description { get; set; }
}
