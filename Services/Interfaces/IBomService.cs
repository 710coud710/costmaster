using costmaster.DTOs.Bom;
using costmaster.DTOs.Common;

namespace costmaster.Services.Interfaces;

public interface IBomService
{
    /// <summary>Danh sách material_item kèm ItemNo / DWGNo (chỉ đọc): tìm kiếm, sắp xếp, phân trang.</summary>
    Task<PagedResult<BomRowDto>> GetListAsync(BomQuery q);

    /// <summary>
    /// Tính riêng từng item (dùng toàn bộ material_item của item) và lưu vào results_cost
    /// (chưa có thì thêm, có rồi thì cập nhật) trong một transaction.
    /// Chi phí NVL = Σ (giá VND của SKU = material_no, lấy từ store getPriceProduct) × bom.
    /// Item không tồn tại / chưa có vật tư / không gọi được store giá → BadRequestException, không ghi gì.
    /// Vật tư thiếu giá hoặc BOM → Chi phí NVL của item đó để trống, kèm cảnh báo.
    /// </summary>
    Task<BomCalcOutcome> CalculateAsync(IReadOnlyCollection<int> itemIds);

    /// <summary>Kết quả đã lưu của các item (item chưa có results_cost bị bỏ qua), theo thứ tự itemIds.</summary>
    Task<BomResultDto> GetResultAsync(IReadOnlyCollection<int> itemIds);
}
