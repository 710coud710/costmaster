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

### 7. Trang BOM — giao diện ✅, logic Tính ⏳

- [x] `BomController.Index` + `BomService`: `item` LEFT JOIN `material_item` (item chưa có vật tư vẫn hiện), tìm kiếm, sắp xếp, phân trang (mặc định 10 dòng / trang).
- [x] `Views/Bom/Index.cshtml` theo ảnh mẫu (kiểu DataTables): "Hiển thị N dòng", "Tìm kiếm:", bảng có viền (ItemNo, DWGNo, Material Item, Khối lượng phôi, BOM), "Dòng x đến y trong tổng z dòng", Trước / Sau.
- [x] Ô chọn + nút **Tính** ở đầu trang (`POST /Bom/Calculate`, hiện chỉ báo "chưa có logic").
- [x] Menu sidebar **BOM**; thẻ "Vật tư (BOM)" và lối tắt trên Dashboard mở trang BOM.
- [ ] Logic nút Tính.
- [x] ~~Các lựa chọn của ô chọn~~ — bỏ ô chọn (16/12/2026): nghiệp vụ không có lựa chọn, bấm Tính là tính (xem giai đoạn 8).

**Kiểm tra (16/12/2026):** build 0 lỗi, 0 cảnh báo. Số dòng khớp truy vấn LEFT JOIN trong DB. Đã thử phân trang, đổi số dòng, sắp xếp từng cột, tìm kiếm, trang vượt quá → trang cuối. Nút Tính: thiếu token → 400, chưa chọn → báo lỗi, `returnUrl` ngoài → về `/Bom`. Products / Stations giữ kiểu phân trang cũ. Giao diện desktop và màn hình hẹp chụp bằng Chrome và Edge headless.

### 8. Trang BOM — chọn dòng, Tính, trang kết quả — ✅ luồng xong, ⏳ công thức

Mục tiêu: mỗi dòng có ô chọn ở đầu; bấm **Tính** sẽ tính riêng cho từng item đã chọn, lưu `results_cost` và mở trang kết quả. Chi tiết: `spec.md` mục 5.6, 5.7.

**Nguồn dữ liệu đổi sang `material_item`** (thay cho `item` LEFT JOIN `material_item` ở giai đoạn 7):

- [x] Mỗi dòng của bảng là **một bản ghi `material_item`**; `item` chỉ JOIN vào để lấy ItemNo, DWGNo.
- [x] Item chưa có vật tư không còn hiện trên trang BOM (Dashboard vẫn đếm số Products chưa có vật tư).
- [x] Sắp xếp mặc định theo item rồi vật tư, để các vật tư của cùng một item nằm liền nhau.

**Ô chọn ở đầu mỗi dòng:**

- [x] Cột checkbox đầu tiên, mỗi dòng mang `data-item-id`.
- [x] **Chọn theo item**: tick / bỏ tick 1 dòng thì cả nhóm cùng item đổi theo (2 `material_item` → chọn 1 dòng thành 2 dòng).
- [x] Gửi lên **danh sách item id**; server lấy **toàn bộ** `material_item` của item đó (kể cả dòng ở trang khác).
- [x] Ô **chọn tất cả** cho trang hiện tại, có trạng thái lửng.
- [x] **Không giữ lựa chọn** khi chuyển trang / lọc / quay lại bằng nút Back.
- [x] "Đã chọn X item (Y dòng)" cạnh nút Tính; chưa chọn dòng → trình duyệt chặn, server kiểm tra lại.

**Bảng `results_cost` + nút Tính:**

- [x] Bảng `results_cost` (`Id`, `item_id` UNIQUE, `material_cost`, `labor_cost`, `process_cost` DECIMAL(18,2) NULL, `create_at`, `update_at`) trong `QES_create_tables.sql`, entity `ResultCost`, `DATABASE.md`. Mỗi item 1 dòng.
- [x] `POST /Bom/Calculate` (`itemIds`, `returnUrl`): kiểm tra item còn tồn tại và có vật tư (sai → báo lỗi, không ghi gì); tối đa 100 item.
- [x] Lưu trong một transaction: chưa có dòng → thêm, có rồi → cập nhật (`update_at` luôn được ghi nhận). Lỗi UNIQUE do 2 lần Tính đồng thời → báo lỗi.
- [x] Post / Redirect / Get sang `GET /Bom/Result?itemIds=...`.

**Trang kết quả `/Bom/Result`:**

- [x] Chỉ hiện các item vừa tính. Cột: Item, Mã bản vẽ, Đơn giá sản xuất tại ADV(VND) 1 / 2 / 5 / 10 / 20 PCS, Chi phí NVL, Chi phí nhân công, Chi phí công đoạn, Phân loại, Metal002 … Metal024 (mỗi trạm một cột, `wo_config.time` hoặc `0`), Total (Σ thời gian các trạm).
- [x] Bảng cuộn ngang, tiêu đề xuống dòng, cột Item ghim bên trái; nút Quay lại BOM.

**Còn chờ:**

- [x] Chi phí NVL = Σ giá (store `getPriceProduct`, SKU = `material_no`) × `bom` (16/12/2026). Vật tư thiếu giá / BOM, giá không phải VND hoặc SKU nhiều giá → để trống + cảnh báo. Test DB local với store giả: 5/5 trường hợp đúng, store lỗi → không ghi gì.
- [x] Chi phí nhân công = Σ `wo_config.time` (Total, phút) × 1.916 VND/phút (16/12/2026). Chưa có thời gian công đoạn → để trống + cảnh báo. Test DB local: N33588101 16,8 phút → 32.188,80.
- [x] Thêm `station.station_cost` (giá công đoạn VND/phút, 23 giá trị; Metal021 chưa có giá → NULL), sửa được ở trang Stations. Đã chạy lên DB local và server `192.168.4.10` (16/12/2026), checksum dữ liệu cũ không đổi.
- [x] Chi phí công đoạn = Σ (`wo_config.time` × `station_cost`) (16/12/2026). Trạm có thời gian mà chưa có giá → để trống + cảnh báo. Test DB local: N33588101 → 133.081,31.
- [x] **Đơn giá sản xuất tại ADV (VND)** (16/12/2026):
  - [x] 1PCS = Chi phí NVL + Chi phí nhân công + Chi phí công đoạn (mốc **100%**). Thiếu một trong 3 chi phí → để trống.
  - [x] 2PCS = 1PCS × **97,50%**; 5PCS = 1PCS × **97,50%**; 10PCS = 1PCS × **95,00%**; 20PCS = 1PCS × **95,00%** (sửa từ 95,50%). Làm tròn theo trăm đồng (xem quy tắc làm tròn bên dưới).
  - [x] Hiện % của từng cột ngay trên tiêu đề cột (100% / 97.50% / 97.50% / 95.00% / 95.00%).
  - [x] Tính khi hiển thị từ 3 chi phí đã lưu (không thêm cột vào `results_cost`); bảng % khai báo một chỗ: `BomResultViewModel.PriceTiers`.
  - Kiểm tra DB local (trước khi có quy tắc làm tròn): N33588101 → 1PCS 175.183,15; 2/5PCS 170.803,57; 10PCS 166.423,99; 20PCS 167.299,91. Item thiếu Chi phí công đoạn → 5 cột đơn giá để trống. Kết quả hiện tại: xem mục Cột Giá gốc bên dưới.
- [x] **Quy tắc làm tròn** Chi phí NVL, Chi phí nhân công, Chi phí công đoạn (16/12/2026): làm tròn đến hàng đơn vị VND như `ROUND(x, 0)` của Excel (.5 làm tròn ra xa số 0): 74,920.62 → 74,921. Làm tròn **tổng** của từng chi phí (không làm tròn từng vật tư / từng trạm), trước khi lưu vào `results_cost`; Hàm `BomService.RoundVnd`. Kết quả đã lưu trước đó (2 số lẻ) cần bấm Tính lại.
- [x] **Quy tắc làm tròn Đơn giá 1PCS – 20PCS** (16/12/2026): làm tròn theo **trăm đồng** như `ROUND(x, -2)` của Excel (50 làm tròn lên): 271,350 → 271,400; 271,349 → 271,300. Giá gốc = ROUND(NVL + nhân công + công đoạn, -2); mỗi cột = ROUND(Giá gốc × %, -2) (xem mục Cột Giá gốc bên dưới). Hàm `PriceTier.RoundHundred`; chỉ đổi lúc hiển thị, không cần Tính lại.
- [x] **Cột Giá gốc** (16/12/2026):
  - [x] Thêm cột "Giá gốc" (Đơn giá sản xuất tại ADV(VND) (1PCS)) đứng trước 5 cột đơn giá: Giá gốc = ROUND(NVL + nhân công + công đoạn, -2), giống Excel `=ROUND(SUM($K2718:$M2718),-2)`.
  - [x] Mỗi cột đơn giá = ROUND(Giá gốc đã làm tròn × %, -2), giống Excel `=ROUND($I$8*$F2718,-2)`. Chốt với người dùng qua item N36691302: tổng 176.153 → Giá gốc 176.200 → 95% = 167.390 → **167.400** (nhân từ tổng chưa làm tròn sẽ ra 167.300, sai).
  - Đối chiếu server N36691503: NVL 275.689 + nhân công 106.242 + công đoạn 419.869 = 801.800 (tròn trăm sẵn, trùng hợp) → Giá gốc 801.800; 97,5% 781.800; 95% 761.700. 3 chi phí khớp dữ liệu gốc (9 vật tư, 55,45 phút, 9 trạm).
  - [x] % khai báo trong code: `BomResultViewModel.PriceTiers` (đổi % → sửa danh sách và build lại; đã thử đưa ra `appsettings.json` rồi bỏ theo yêu cầu). 20PCS đổi **95,50% → 95,00%**.
  - Kiểm tra DB local: N33588101 → Giá gốc 175.200 (tổng 175.183); 1PCS 175.200; 2/5PCS 170.800; 10/20PCS 166.400.
- [x] **Thêm dòng header phía trên** trang kết quả (16/12/2026), theo mẫu Excel: trên 5 cột đơn giá là % (100.00% … 95.00%), trên cột Giá gốc ghi "Giá gốc", trên Chi phí nhân công ghi "Đơn giá 1,916/phút" (`BomService.LaborRatePerMinute`), trên mỗi cột Metal là `station_cost` (2 số lẻ, `Fmt.Money2`; chưa có giá → trống). Các cột khác để trống. Giữ màu hiện tại (class `price-pct`), người dùng tự chỉnh màu sau. Kiểm tra trên server (chỉ GET): 23 giá trạm khớp bảng `station`, Metal021 trống.
- [ ] Công thức cột Phân loại.
- [x] Bỏ ô select "Lựa chọn 1 / 2 / 3" đầu trang BOM (16/12/2026): nghiệp vụ không có lựa chọn, bấm Tính là tính luôn.
- [x] Chạy `QES_create_tables.sql` trên database server `192.168.4.10` (16/12/2026). Server đã có sẵn 4 bảng kèm dữ liệu nên script chỉ tạo thêm `results_cost`; checksum 4 bảng cũ không đổi.

**Kiểm tra (16/12/2026, DB local):** build 0 lỗi, 0 cảnh báo.

- HTTP: thiếu token → 400; chưa chọn dòng / chưa chọn lựa chọn / item không tồn tại / item chưa có vật tư (kể cả lẫn với item hợp lệ) → báo lỗi và `results_cost` không đổi; id gửi trùng chỉ tính 1 lần.
- Trang kết quả đủ 35 cột; thời gian từng trạm khớp `wo_config`, Total đúng (16.8 và 4.75). F5 không tạo dòng mới; tính lại vẫn 1 dòng / item và `update_at` được cập nhật.
- Chrome headless qua DevTools (10/10 bước đạt): tick theo nhóm 2 dòng, bỏ tick cả nhóm, chọn tất cả / trạng thái lửng, chặn submit khi chưa chọn, Tính → sang trang kết quả, Back → mất tick, màn hình 400px không tràn ngang.
- Dữ liệu test (`ZZTEST-BOM` và các dòng `results_cost`) đã xóa; 4 bảng cũ khớp checksum trước khi test.

### 9. Master data Price Product — ✅ xong

Mục tiêu: tra cứu bảng giá vật tư mà nút Tính dùng cho Chi phí NVL. Chi tiết: `spec.md` mục 5.8.

- [x] `IPriceProductService` gọi thẳng store `QES.dbo.getPriceProduct` (dùng chung cho trang tra cứu và `BomService`).
- [x] Trang `/PriceProducts` (menu MASTER DATA → Price Product): SKU, Tên sản phẩm, Giá, Đơn vị tiền, Thuế, Lot; tìm kiếm, lọc đơn vị tiền, sắp xếp, phân trang trong bộ nhớ; badge "nhiều giá".
- [x] Không gọi được store → trang hiện thông báo lỗi, không lỗi trắng trang.

**Kiểm tra (16/12/2026):** build 0 lỗi, 0 cảnh báo. Với store thật trên server: 643 dòng, lọc USD 40 dòng, tìm `S20000105` ra 2 dòng có badge "nhiều giá", sắp giá giảm dần, trang vượt quá → trang cuối, màn hình 400px không tràn ngang, không lỗi JS. DB local không có store → hiện thông báo lỗi. Trang BOM sau khi bỏ ô chọn: Chrome headless tick 1 dòng → Tính → sang trang kết quả, không lỗi JS.

### 10. Lịch sử tính + mỗi item chỉ tính 1 lần — ✅ xong

Mục tiêu: xem lại kết quả đã tính; kết quả cố định. Chi tiết: `spec.md` mục 5.6, 5.7, 5.9; `DATABASE.md` 3.5.

- [x] `results_cost`: bỏ `update_at` (chỉ tính 1 lần), thêm `create_by NVARCHAR(100) NOT NULL DEFAULT 'admin'`, thêm index `IX_results_cost_create_at`. Script có khối nâng cấp idempotent cho DB đã có bảng (dòng cũ nhận `'admin'`).
- [x] Người tính tạm thời: `Services/CurrentUser` luôn trả `admin`; có đăng nhập thì chỉ sửa lớp này.
- [x] Nút Tính: item đã tính → báo lỗi, không ghi gì; chỉ lưu item **đủ cả 3 chi phí**, item thiếu → không lưu, vẫn ở BOM kèm lý do; không item nào đủ → báo lỗi. Không còn nhánh cập nhật / tính lại.
- [x] Trang BOM ẩn item đã tính (`NOT EXISTS` trên `results_cost.item_id`).
- [x] Tab **Lịch sử tính** `/History` (sidebar dưới BOM): mỗi dòng 1 item, Giá gốc + 3 chi phí, ngày tính, người tính; tìm kiếm, lọc ngày (giờ VN), sắp xếp, phân trang; tick nhiều dòng → Xem kết quả; link Xem từng dòng. Không có sửa / xóa / tính lại (đã chốt với người dùng).
- [x] Trang kết quả: hiện người tính, khoảng thời gian tính (khi gộp nhiều lần), nút Lịch sử tính.
- [x] Chạy script nâng cấp lên server `192.168.4.10` (16/12/2026, người dùng đồng ý): xóa `update_at`, thêm `create_by` (39 dòng cũ = `admin`), thêm `IX_results_cost_create_at`. Checksum `item`, `material_item`, `station`, `wo_config` và phần còn lại của `results_cost` không đổi. Kiểm tra bằng GET: `/Bom` trống (2 item đều đã tính), `/History` 2 dòng, `/Bom/Result` hiện người tính.
- [ ] Còn chờ người dùng quyết: 37 dòng `results_cost` trên server trỏ tới item đã bị xóa (do xóa / import lại khi test, item nhận Id mới) — chưa xóa. Cân nhắc lưu thêm `Item_no` vào `results_cost` nếu muốn "1 lần" theo mã item (import lại cùng mã vẫn không tính lại được) và để Lịch sử vẫn hiện khi item bị xóa.

- [x] Dashboard tạm ẩn (16/12/2026): bỏ khỏi sidebar, giữ code (`/Home` vẫn mở trực tiếp được); trang mặc định `/` đổi sang BOM, logo QES và nút ở trang lỗi về BOM.

- [x] Upload File (16/12/2026): trang kiểm tra bỏ thông tin bảng database (số liệu item / wo_config / material_item, cảnh báo xóa). Hợp lệ → "File hợp lệ: N dòng hợp lệ"; lỗi → "X / N dòng dữ liệu không hợp lệ" + bảng Dòng | Thông tin không hợp lệ (gom theo dòng). Thông báo sau import chỉ còn số dòng; lỗi "không tồn tại trong bảng station" → "không có trong danh sách công đoạn". Test DB local (chỉ kiểm tra, không ghi): file đúng 3 dòng; file sai 3/5 dòng lỗi (dòng 3 có 2 lỗi); header sai trạm → báo dòng 1.
- [x] Upload File (17/12/2026): trang kiểm tra thêm bảng **Nội dung file** xem trước file — dòng hợp lệ ✓ xanh, dòng lỗi nền đỏ + ✗, ô sai đỏ đậm (rê chuột xem lỗi), cột "Lỗi" ghi nội dung; công tắc "Chỉ hiện dòng lỗi"; tối đa 500 dòng đầu + mọi dòng lỗi. Bảng lỗi riêng cũ bỏ (lỗi tiêu đề liệt kê trong thông báo đỏ). Test DB local (chỉ kiểm tra, không ghi): file đúng 3 dòng ✓; file sai dòng 3/4/5 đỏ, ô item_no trống / abc / -3 / trùng đánh dấu đúng; tiêu đề Metal999 tô đỏ, dữ liệu không có ✓; file 520 dòng lỗi ở dòng 515 → hiện 500 dòng đầu + dòng 515.
- [x] Upload File (17/12/2026): nhận **`.xlsx` (Excel) và `.csv`**. `Services/ImportFileReader` đọc file thành các dòng (xlsx: sheet đầu, số dòng = số dòng Excel, số theo giá trị thật, công thức lấy giá trị đã tính / tự tính); 2 service import đổi sang nhận các dòng thay vì Stream; file tạm giữ phần mở rộng. File mẫu tải về mặc định **`.xlsx`, chỉ tiêu đề + 1 dòng mẫu** (`Services/ImportSampleBuilder`, có link bản `.csv`). Test DB local: xlsx đúng 2 dòng; xlsx sai — dòng trống 4 bỏ qua, số dòng khớp Excel, mã số 12345678 đọc đúng, `=0.1+0.2` → 0.3, `#NAME?` và `=1/3` báo lỗi; file Excel hỏng / `.txt` bị từ chối; file mẫu xlsx upload lại hợp lệ; Xác nhận import từ xlsx ghi đúng (ZZTEST, đã dọn, checksum khớp).
- [x] Upload File (17/12/2026): kiểm tra **đủ các trường**. Capacity: header phải có `item_no`, `dwg_no` + cột mọi trạm đang hoạt động (Metal002…Metal024); mỗi dòng bắt buộc `item_no`, `dwg_no`, ô trạm đang hoạt động không được trống (0 = không qua trạm). BOM: header đủ 5 cột `item_no`, `dwg_no`, `material_item`, `weight`, `bom`; mỗi dòng bắt buộc `item_no`, `dwg_no` (phải khớp item), `material_item`, `bom`. Giá trị `weight` **được để trống** (có giá trị thì phải là số hợp lệ) — test local: weight trống → hợp lệ; không có cột weight → báo thiếu cột; "abc", "-1" → lỗi. Thông báo lỗi không lặp tên cột, giá trị trong ngoặc kép (`item_no: "N36691503" trùng với dòng 3.`), các lỗi cùng nội dung trong 1 dòng được gom (`Metal005, Metal006: ...`).
- [x] Ước tính báo giá (17/12/2026): nút **Tính khóa** khi danh sách trống hoặc chưa tick dòng nào; bấm Tính → **loading toàn màn hình** (`PageLoading` trong `site.js`, dùng lại được cho trang khác). Test DB local (chỉ kiểm tra, chặn gửi form): khóa / mở đúng theo tick, lớp loading hiện "Đang tính báo giá 1 item...", checksum DB không đổi.

- [x] **Xuất Excel** (16/12/2026): nút trên trang kết quả (sau khi Tính và khi mở từ Lịch sử) và trên Lịch sử (các dòng đã tick) → `GET /Bom/Export` tải `bang_tinh_gia_tkl_yyyyMMdd_HHmmss.xlsx`, cùng bố cục header 2 dòng, số dạng số có định dạng, cố định header + cột Item. Thêm NuGet ClosedXML 0.105.1. Kiểm tra trên server (chỉ GET): file 2 item đọc lại bằng openpyxl khớp trang web (Giá gốc 176.200 / 801.800, 95% 167.400 / 761.700, 23 giá trạm, Total 10.2); không chọn item → về Lịch sử.
- [x] Excel thêm sheet **"Tỉ giá"** (16/12/2026): Item / Item Name (trống) / Lot / VND / USD, USD = ROUND(VND / 26,266 × 1.05, 2) — tỉ giá và hệ số +5% ban đầu ghi cứng trong code, **đã chuyển vào DB** (`system_config`, 17/12/2026, xem bên dưới). Kiểm tra server: 176.200 → $7.04, 761.700 → $30.45; khớp mẫu Excel 262.500 → $10.49, 201.000 → $8.04
- [x] Trang kết quả có 2 tab **Bảng tính giá / Tỉ giá** (16/12/2026); tab Tỉ giá hiện VND, USD; dòng "Tỉ giá: 1 USD = 26,266 VND" ngay trên bảng, "+5%" trên header cột USD; `BomResultViewModel.UsdOf` dùng chung cho web và Excel. Kiểm tra Chrome trên server (GET): 10 dòng (2 item × 5 Lot) khớp file Excel, F5 với `#pane-rate` giữ tab.
- [x] Mở kết quả từ Lịch sử (link Xem / nút Xem kết quả gửi `from=history`) → sidebar vẫn active "Lịch sử tính" (`ViewData["ActiveMenu"]`, `Html.ActiveIf` ưu tiên giá trị này)..
- [x] Mọi bảng cuộn ngang: thêm `padding-bottom: 12px` cho `.table-responsive` để thanh cuộn không dính sát dòng cuối.

- [x] **Bảng `system_config` + trang Cấu hình** (17/12/2026): giá nhân công (1,916 VND/phút), tỉ giá (26,266 VND/USD), % cộng thêm khi quy đổi USD (5) chuyển từ hằng số trong code vào DB (`spec.md` 5.10, `DATABASE.md` 3.6). Tỉ lệ đơn giá theo Lot vẫn ở code (người dùng chọn chưa đưa vào).
  - Bảng có lịch sử: không sửa / xóa dòng, đổi giá trị = thêm dòng mới (chỉ key có đổi). **Kết quả đã tính giữ giá trị lúc tính** (người dùng chọn): tra dòng mới nhất có `create_at` ≤ `results_cost.create_at`, không cần thêm cột vào `results_cost`.
  - Code: `Entities/SystemConfig`, `DTOs/Config/PricingConfig` (`PricingConfigHistory.At`, `UsdOf`), `Services/SystemConfigService`, `Controllers/SystemConfigController`, `Views/SystemConfig/Index`, sidebar "Cấu hình". `BomService` bỏ 3 hằng số: nút Tính dùng giá nhân công tại thời điểm tính; `BomResultRowDto.Config` cho trang kết quả / Excel; xem item có cấu hình khác nhau → header "a / b".
  - **Kiểm tra (DB local, store giá giả, ZZTEST):** build 0 lỗi, 0 cảnh báo. Script chạy 2 lần → đúng 3 dòng seed, checksum 4 bảng cũ không đổi. Trang Cấu hình: 0 / -1 / trống / "abc" / tỉ giá 0 / 101% / -1% bị từ chối (thông báo tiếng Việt cả phía trình duyệt lẫn server), không ghi; Lưu không đổi → "Không có thay đổi"; đổi 3 giá trị → thêm đúng 3 dòng, lịch sử hiện đủ. Tính A (1,916) → đổi 2,000 / 26,500 / 6% → tính B: nhân công A = 15 × 1,916 = 28,740, B = 15 × 2,000 = 30,000; xem A+B → "1,916 / 2,000/phút", "1 USD = 26,266 / 26,500 VND", "+5% / +6%"; 10 dòng USD (A theo 26,266 +5%, B theo 26,500 +6%) khớp tính tay và file Excel; xem riêng A vẫn 1,916 / 26,266 / +5%. Dữ liệu test, dòng cấu hình test và store giả đã xóa, identity đặt lại, checksum khớp.
  - [ ] **Server `192.168.4.10`: chưa chạy script** (chờ người dùng đồng ý). Phải chạy script **trước khi** deploy bản code này, vì trang kết quả / Excel / nút Tính đều đọc `system_config`.

- [x] **Cột Material Name trên trang BOM** (17/12/2026), sau cột Material Item: `ProductName` của store `getPriceProduct`, khớp `SKU = material_no` như lúc Tính; không lưu DB, không sắp xếp / tìm kiếm theo tên (`spec.md` 5.6). Store gọi 1 lần mỗi lần mở trang, chỉ điền cho các dòng đang hiện (`BomService.FillMaterialNamesAsync`); store lỗi → danh sách vẫn hiện, cảnh báo vàng, cột trống.
  - Dữ liệu server (chỉ đọc, 17/12/2026): store 602 dòng / 600 SKU, không SKU nào có 2 tên, không dòng nào thiếu tên; 10/11 `material_item` có tên (`S50000025` không có trong bảng giá).
  - **Kiểm tra (DB local, store giá giả, ZZTEST):** build 0 lỗi, 0 cảnh báo. Không có store → trang 200, cảnh báo, cột trống. Có store: tên có `<b>` được escape; SKU khác hoa thường / có khoảng trắng vẫn khớp; SKU 2 tên → "Tên A / Tên B" (trùng sau trim chỉ ghi 1 lần); SKU tên trống → ô trống; SKU không có → "(không có trong bảng giá)"; sắp xếp theo Material Item giảm dần đúng; tìm không ra → ô thông báo colspan 7. Dữ liệu test và store giả đã xóa, identity đặt lại, checksum khớp.
- [x] **Item Name = DWG No** (17/12/2026) ở tab "Giá bán kinh doanh" (trước để trống) và sheet "Tỉ giá" của file Excel. Kiểm tra DB local (2 item ZZTEST có sẵn `results_cost`, một item có DWG No chứa `<b>`, một item DWG No NULL): web hiện DWG No ở cả 5 dòng Lot, ký tự HTML được escape; item NULL → ô trống; Excel đọc bằng openpyxl khớp web, ô NULL để trống, xuất không lỗi. Dữ liệu test đã xóa, identity đặt lại, checksum khớp.

- [x] **Đa ngôn ngữ Tiếng Việt / 日本語** (17/12/2026, `spec.md` 5.11): nút đổi ngôn ngữ trên header, cạnh thông tin user (dropdown, `POST /Language/Set`, cookie `.AspNetCore.Culture` 1 năm, mặc định tiếng Việt). Bản dịch trong `Resources/Lang/vi.json`, `ja.json` (JSON thuần, nhóm lồng nhau → key tiếng Anh `Common.Save`, 321 key mỗi file), đọc bằng `Localization/JsonStringLocalizer` (thiếu bản dịch → tiếng Việt → chính key; Development ghi log key thiếu / lệch giữa 2 file; JSON sai hoặc trùng key → app không khởi động). Định dạng số giữ en-US ở cả 2 ngôn ngữ.
  - Đã dịch: layout, menu, mọi trang (BOM, kết quả, Lịch sử, Bảng giá, Cấu hình, Upload File, Products, Stations, Dashboard, trang lỗi, phân trang), thông báo của controller / service, lỗi validation (DataAnnotations + lỗi binding kiểu số, cả phía trình duyệt), chuỗi trong JS (`@Json.Serialize` + `formatText`), file Excel (tiêu đề, header, tên sheet). Không dịch: dữ liệu trong DB, tên file Excel, log, đơn vị VND / USD.
  - Razor trả chữ Việt / Nhật dạng chữ thật thay vì `&#x...;` (`HtmlEncoder.Create(UnicodeRanges.All)` trong `Program.cs`).
  - **Kiểm tra (DB local, store giá giả, ZZTEST):** build 0 lỗi, 0 cảnh báo. 17 trang × 2 ngôn ngữ: không còn key thô, bản ja không sót chữ Việt (kể cả chuỗi JS); so với bản HEAD (tiếng Việt) chữ hiển thị giống hệt, trừ tooltip sidebar (nay trùng chữ menu) và sửa chính tả "ưu tiên"; Excel tiếng Việt khớp bản HEAD 0 ô khác. Đổi ngôn ngữ: giữ trang + `#hash`; mã sai / cookie rác → tiếng Việt; `returnUrl` ra ngoài (`https://`, `//`, `/\`) → `/`; thiếu token → 400; GET → 405. Tiếng Nhật: lỗi form (trình duyệt + server, kể cả "abc" ở ô số), lỗi Tính, Upload preview (3 file CSV lỗi / đúng, sai đuôi, không chọn file), Excel; không ghi gì vào DB. Log không có key thiếu. Chrome headless: dropdown trên header đúng vị trí. Dữ liệu test và store giả đã xóa, identity đặt lại, checksum khớp.
  - Đã biết: màn hình hẹp (~420px) tên app dài đẩy cả cụm Administrator / Logout ra ngoài màn hình (có từ trước), nên nút ngôn ngữ cũng bị khuất.

**Phương án đánh dấu "đã tính" khi dữ liệu nhiều — không thêm cột vào `item`:**

- Dùng `NOT EXISTS (results_cost.item_id)`. Unique index `UQ_results_cost_item` sẵn có → mỗi dòng BOM là 1 lần index seek (anti-semi-join), nhanh tương đương lọc một cột cờ, kể cả hàng triệu item; COUNT khi phân trang cũng dùng index này.
- Một nguồn sự thật: không phải ghi 2 bảng trong cùng transaction, không lo cờ lệch (vd. `item` bị import / sửa ở chỗ khác).
- Khi cần nhiều trạng thái (đang duyệt / đã báo giá...) → thêm `status` vào `results_cost` hoặc bảng báo giá, vẫn không đặt vào `item`.
- Việc nên làm thêm khi dữ liệu lớn: tìm kiếm `LIKE '%x%'` không dùng được index → nếu chậm thì chuyển sang tìm theo tiền tố hoặc Full-Text Search.

**Giới hạn đã biết:** trang kết quả lấy thời gian trạm và `station_cost` hiện tại, còn 3 chi phí là số đã lưu. Muốn cố định hẳn thì thêm bảng chi tiết lưu thời gian / giá trạm lúc tính (`spec.md` mục 11).

**Kiểm tra (16/12/2026, DB local, store giá giả):** build 0 lỗi, 0 cảnh báo.

- Script chạy 2 lần: lần 2 không đổi gì; `update_at` bị xóa, có `create_by` và `IX_results_cost_create_at`; checksum 4 bảng cũ không đổi.
- Tính ZZTEST-A (đủ) + ZZTEST-B (thiếu giá) → chỉ lưu ZZTEST-A (`create_by = admin`), thông báo "Chưa lưu … ZZMAT-NOPRICE chưa có giá"; BOM còn ZZTEST-B. Tính lại ZZTEST-A → lỗi "đã được tính trước đó", không ghi gì. Chỉ ZZTEST-B → lỗi "Không item nào đủ chi phí", không ghi gì. N33588101 → 9.913 / 32.189 / 133.081.
- Lịch sử: tìm theo Item / Mã bản vẽ, lọc ngày, sắp xếp, trang vượt quá → trang cuối; biên ngày giờ VN đúng (16/12 00:00 VN thuộc ngày 16, 23:59:59 ngày 15 thuộc ngày 15).
- Chrome headless: chưa chọn → chặn; chọn tất cả / trạng thái lửng; Xem kết quả → `/Bom/Result?itemIds=34&itemIds=35`; đầu trang kết quả ghi khoảng thời gian và người tính.
- Dữ liệu test và store giả đã xóa, identity đặt lại; 4 bảng cũ khớp checksum trước khi test.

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

QuoteEstimate, logic Tính trang BOM, đăng nhập, xuất Excel, lịch sử import — xem `spec.md` mục 11.
