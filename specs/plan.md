# Kế hoạch chuyển sang ASP.NET Core MVC

Mục tiêu: chuyển project `costmaster` từ **Web API** sang **MVC** (Razor Views), dùng giao diện của project mẫu QES. Đặc tả chi tiết: [`spec.md`](./spec.md).

## Hiện trạng

| Phần | Trạng thái | Xử lý |
|---|---|---|
| `Entities/`, `Data/AppDbContext.cs`, `Exceptions/` | Đã có, chạy tốt | **Giữ nguyên** |
| `Services/` (CRUD + import capacity / BOM + `CsvParser`) | Đã có, đã test | **Giữ**, chỉnh nhỏ nếu cần cho View |
| `database/QES_create_tables.sql` | Đã có | Giữ |
| `Controllers/*Controller.cs` (API) | Trả JSON | **Thay** bằng controller MVC |
| `DTOs/` | Dùng cho API | Giữ làm dữ liệu vào/ra của Services (đã bỏ phần chỉ dùng cho API); form dùng `ViewModels/` |
| `Middleware/ExceptionHandlingMiddleware.cs` | Trả ProblemDetails JSON | **Bỏ**, thay bằng `UseExceptionHandler` + xử lý trong controller |
| Swagger, CORS, `costmaster.http` | Cho API | **Bỏ** |
| `specs/api.md` | Mô tả REST API | **Xóa** khi xong giai đoạn 6 (quy tắc import đã chuyển vào `spec.md`) |
| `wwwroot/`, `Views/Shared/_Layout.cshtml`, `Error.cshtml`, `Models/ErrorViewModel.cs` | **Đã chép từ QES** | Dùng làm nền giao diện |

## Giai đoạn

### 0. Chuẩn bị giao diện — ✅ xong

- [x] Chép `wwwroot/` (css, js, bootstrap, jquery, jquery-validation) từ QES.
- [x] Chép `_Layout.cshtml`, `_Layout.cshtml.css`, `_ValidationScriptsPartial.cshtml`, `Error.cshtml`, `_ViewStart.cshtml`; tạo `_ViewImports.cshtml` với namespace `costmaster`.
- [x] Chép `Models/ErrorViewModel.cs`.
- [x] Xóa folder `QES/`.

### 1. Khung MVC — ✅ xong

- [x] `Program.cs`: `AddControllersWithViews`, `UseExceptionHandler("/Home/Error")`, `UseStatusCodePagesWithReExecute`, `UseStaticFiles`, route mặc định. Bỏ Swagger, CORS, middleware JSON.
- [x] Gỡ package `Swashbuckle.AspNetCore`.
- [x] `HomeController`: `Index` (Dashboard tạm), `Error` (xử lý cả mã 404).
- [x] `_Layout.cshtml`: sửa menu sidebar (Dashboard, Upload File, QuoteEstimate, Products, Stations), đánh dấu `active` theo controller hiện tại.
- [x] Partial dùng chung: `_Alerts.cshtml` (TempData), `_Pager.cshtml` (phân trang).
- [x] Helper hiển thị: giờ Việt Nam `dd/MM/yyyy HH:mm`, số bỏ số 0 thừa.
- [x] Đổi `launchSettings.json`: bỏ `launchUrl: swagger`.

**Kiểm tra:** `dotnet run` → mở `/` thấy layout QES, sidebar thu gọn / mở được.

### 2. Stations — ✅ xong

- [x] `StationsController`: Index (tìm, lọc trạng thái, phân trang, sắp xếp), Create, Edit, ToggleActive, Delete.
- [x] Views: `Index`, `Create`, `Edit` (dùng chung partial `_Form`).
- [x] Bắt `ConflictException` (trùng mã) → lỗi dưới ô Station Code.
- [x] Xóa trạm còn công đoạn → alert lỗi.

**Kiểm tra:** thêm / sửa / tắt / xóa trạm; thêm trùng mã báo lỗi; 23 trạm ban đầu hiển thị đủ.

### 3. Products — ✅ xong

- [x] `ItemsController`: Index, Create, Edit, Delete, Details.
- [x] Danh sách có cột Số trạm, Tổng thời gian (phút / giờ), Số vật tư — thêm query tổng hợp trong `ItemService`.
- [x] Trang **Details**: bảng công đoạn + form thêm nhanh (dropdown trạm đang hoạt động mà item chưa có); bảng vật tư + form thêm nhanh; sửa bằng modal.
- [x] Action `AddWoConfig`, `EditWoConfig`, `DeleteWoConfig`, `AddMaterial`, `EditMaterial`, `DeleteMaterial` → redirect về Details kèm thông báo.
- [x] Xóa item còn công đoạn → alert lỗi.

**Kiểm tra:** với dữ liệu đã import, tổng thời gian ở Details khớp `total_h` trong `capacity.csv`.

### 4. Upload File — ✅ xong

- [x] `ImportController`: `Index` (2 tab Capacity / BOM), `Preview`, `Confirm`.
- [x] Lưu file tạm `App_Data/uploads/{guid}.csv`; dọn file quá 1 giờ; kiểm tra đuôi `.csv` và ≤ 5 MB.
- [x] `Preview`: chạy service với `dryRun = true`, hiện số liệu dự kiến hoặc bảng lỗi.
- [x] `Confirm`: chạy thật theo `token`, xóa file tạm, redirect + thông báo kết quả.
- [x] Link tải file mẫu `docs/capacity.csv`, `docs/bom.csv` (phục vụ qua action, không mở cả thư mục `docs`).
- [x] Thêm `App_Data/` vào `.gitignore`.

**Kiểm tra:** import `capacity.csv` lần 1 tạo đủ item / công đoạn, lần 2 báo "không đổi"; file lỗi hiện đúng dòng / cột, không ghi DB; import BOM với item chưa có báo lỗi.

### 5. Dashboard — ✅ xong

- [x] Thẻ thống kê: Products, Stations (hoạt động / tổng), công đoạn, vật tư.
- [x] Lối tắt tới Upload File, Products, Stations.

### 6. Dọn dẹp — ✅ xong

- [x] Xóa API controllers cũ, `Middleware/`, `costmaster.http`, package Swashbuckle; bỏ các method / DTO chỉ dùng cho API (`MaterialItemQuery`, `WoConfigQuery`, `GetByStationAsync`, `ImportFileForm`, `StationActiveRequest`).
- [x] Xóa `specs/api.md`; cập nhật link trong `DATABASE.md`.
- [x] Rà lại `spec.md` cho khớp với code thực tế.
- [x] Test toàn bộ luồng (curl + headless Chrome, cả màn hình nhỏ). Chưa test riêng trên Edge.

## Kết quả kiểm thử (15/12/2026)

- Build: 0 lỗi, 0 cảnh báo.
- 3 agent kiểm tra độc lập (Stations, Products, Upload File) chạy app thật, test bằng curl và headless Chrome; 9 lỗi tìm được đều đã sửa và test lại, gồm:
  - Thông báo bị cuộn khuất sau thao tác ở trang chi tiết Product.
  - Modal sửa còn lỗi cũ khi mở lại.
  - Thông báo lỗi số bằng tiếng Anh.
  - Nhập dấu phẩy thập phân (`17,2`) bị lưu thành `172` → tự đổi phẩy thành chấm.
  - Số trang quá lớn gây lỗi 500.
  - Bấm Xác nhận import nhiều lần cùng lúc gây lỗi 500 → chỉ một lần được chạy.
  - File chỉ có header được coi là hợp lệ → báo lỗi.
  - Thêm / sửa Station làm mất bộ lọc danh sách.
  - Thông báo lỗi hiện 2 lần khi thao tác trên item đã bị xóa.
- Dữ liệu thật trong database `QES` không bị thay đổi sau toàn bộ quá trình test (đối chiếu checksum trước / sau).

## Ngoài kế hoạch này

QuoteEstimate, đăng nhập, xuất Excel, lịch sử import — xem `spec.md` mục 11.
