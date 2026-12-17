using costmaster.DTOs.Config;

namespace costmaster.Services.Interfaces;

public interface ISystemConfigService
{
    /// <summary>Đọc toàn bộ system_config. Thiếu key → BadRequestException.</summary>
    Task<PricingConfigHistory> LoadAsync();

    /// <summary>Thêm 1 dòng cho mỗi giá trị có thay đổi (cùng thời điểm, người sửa hiện tại). Trả về số giá trị đã đổi.</summary>
    Task<int> UpdateAsync(PricingConfig input);

    /// <summary>Lịch sử thay đổi, mới nhất trước.</summary>
    Task<List<SystemConfigChangeDto>> GetChangesAsync();
}
