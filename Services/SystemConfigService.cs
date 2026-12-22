using costmaster.Data;
using costmaster.Helpers;
using costmaster.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace costmaster.Services;

/// <summary>
/// Màn hình Cấu hình: cấu hình tính giá (bảng system_config, vài chục dòng). Không sửa / xóa dòng: đổi giá trị = thêm dòng mới,
/// nhờ đó kết quả đã tính vẫn tra được giá trị lúc tính (<see cref="PricingConfigHistory.At"/>).
/// </summary>
public class SystemConfigService(AppDbContext db, IStringLocalizer<SharedResource> L)
{
    /// <summary>Mọi lần đặt giá trị, để tra giá trị theo thời điểm. Dùng chung với BomService (Tính, trang kết quả).</summary>
    public async Task<PricingConfigHistory> LoadAsync()
    {
        var rows = await db.SystemConfigs.AsNoTracking()
            .Select(c => new PricingConfigEntry(c.Id, c.Key, c.Value, c.CreateAt))
            .ToListAsync();
        var missing = PricingConfig.Keys.Where(k => !rows.Any(r => r.Key == k)).ToList();
        if (missing.Count > 0)
            throw new BadRequestException(
                L["Config.MissingKeys", string.Join(", ", missing.Select(k => $"\"{k}\""))].Value);
        return new PricingConfigHistory(rows);
    }

    /// <summary>Thêm 1 dòng cho mỗi giá trị có thay đổi (cùng thời điểm, người sửa hiện tại). Trả về số giá trị đã đổi.</summary>
    public async Task<int> UpdateAsync(PricingConfig input)
    {
        var current = (await LoadAsync()).Current;
        var now = DateTime.UtcNow;
        var changed = 0;
        foreach (var key in PricingConfig.Keys)
        {
            // Cột DECIMAL(18,6): làm tròn trước khi so sánh để không thêm dòng trùng giá trị sau khi SQL làm tròn.
            var value = Math.Round(input.ValueOf(key), 6, MidpointRounding.AwayFromZero);
            if (value == current.ValueOf(key)) continue;
            db.SystemConfigs.Add(new SystemConfig { Key = key, Value = value, CreateAt = now, CreateBy = CurrentUser.Name });
            changed++;
        }
        if (changed > 0) await db.SaveChangesAsync();
        return changed;
    }

    public Task<List<SystemConfigChangeDto>> GetChangesAsync() =>
        db.SystemConfigs.AsNoTracking()
            .OrderByDescending(c => c.CreateAt).ThenByDescending(c => c.Id)
            .Select(c => new SystemConfigChangeDto(c.Key, c.Value, c.CreateAt, c.CreateBy))
            .ToListAsync();
}
