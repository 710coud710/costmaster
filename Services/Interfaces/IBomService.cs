using costmaster.DTOs.Bom;
using costmaster.DTOs.Common;

namespace costmaster.Services.Interfaces;

public interface IBomService
{
    /// <summary>
    /// Danh sách material_item kèm ItemNo / DWGNo (chỉ đọc) của các item CHƯA tính: tìm kiếm, sắp xếp, phân trang.
    /// </summary>
    Task<PagedResult<BomRowDto>> GetListAsync(BomQuery q);

    /// <summary>
    /// Điền Material Name cho các dòng (thường là một trang) từ store getPriceProduct, khớp SKU = material_no.
    /// Trả về null nếu đọc được store; không gọi được store → trả về thông báo lỗi, tên để trống.
    /// </summary>
    Task<string?> FillMaterialNamesAsync(IReadOnlyList<BomRowDto> rows);

    /// <summary>
    /// Tính riêng từng item (dùng toàn bộ material_item của item) và thêm vào results_cost trong một transaction.
    /// Mỗi item chỉ tính 1 lần: item đã có kết quả → BadRequestException, không ghi gì.
    /// Item không tồn tại / chưa có vật tư / không gọi được store giá → BadRequestException, không ghi gì.
    /// Item thiếu một trong 3 chi phí → không lưu (vẫn ở trang BOM), kèm cảnh báo; không item nào lưu được → BadRequestException.
    /// </summary>
    Task<BomCalcOutcome> CalculateAsync(IReadOnlyCollection<int> itemIds);

    /// <summary>Kết quả đã lưu của các item (item chưa có results_cost bị bỏ qua), theo thứ tự itemIds.</summary>
    Task<BomResultDto> GetResultAsync(IReadOnlyCollection<int> itemIds);
}
