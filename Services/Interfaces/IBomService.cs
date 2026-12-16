using costmaster.DTOs.Bom;
using costmaster.DTOs.Common;

namespace costmaster.Services.Interfaces;

public interface IBomService
{
    /// <summary>Danh sách material_item kèm ItemNo / DWGNo (chỉ đọc): tìm kiếm, sắp xếp, phân trang.</summary>
    Task<PagedResult<BomRowDto>> GetListAsync(BomQuery q);

    /// <summary>
    /// Tính riêng từng item (dùng toàn bộ material_item của item) và lưu vào results_cost
    /// (chưa có thì thêm, có rồi thì cập nhật) trong một transaction. Trả về Id các item đã tính.
    /// Item không tồn tại hoặc chưa có vật tư → BadRequestException, không ghi gì.
    /// </summary>
    Task<List<int>> CalculateAsync(IReadOnlyCollection<int> itemIds);

    /// <summary>Kết quả đã lưu của các item (item chưa có results_cost bị bỏ qua), theo thứ tự itemIds.</summary>
    Task<BomResultDto> GetResultAsync(IReadOnlyCollection<int> itemIds);
}
