# Kế hoạch

1. [Lịch sử giá công đoạn (`station_cost_history`)](#1-lịch-sử-giá-công-đoạn-station_cost_history--đã-làm) — đã làm, đã chạy script trên server
2. [Refactor: MVC, giảm số file](#2-refactor-mvc-giảm-số-file--đã-xong) — đã xong
3. [Dữ liệu lúc tính (`results_cost.calc_data`)](#3-dữ-liệu-lúc-tính-results_costcalc_data--đã-làm) — đã làm, đã chạy script trên server
4. [Item nhiều phiên bản (`item.revision`)](#4-item-nhiều-phiên-bản-itemrevision--đã-làm) — đã làm, đã chạy script trên server
5. [Việc còn mở](#5-việc-còn-mở)

Kế hoạch cũ (chuyển Web API → MVC, giai đoạn 0–10, đã xong) xem trong git history (commit `0f8a207`).

## 1. Lịch sử giá công đoạn (`station_cost_history`) — đã làm

Thiết kế bảng: [`DATABASE.md`](./DATABASE.md) 3.4. Giao diện và quy tắc: [`spec.md`](./spec.md) 5.4 (Stations, Lịch sử giá), 5.6 (Chi phí công đoạn), 5.7 (giá lúc tính), 6.1, 7.1, 9.

### Mục tiêu

- Bỏ cột `station.station_cost`. Giá công đoạn lưu ở bảng mới `station_cost_history`, mỗi lần đổi giá thêm 1 dòng.
- Cột `is_activate`: `1` = giá mới nhất (đang áp dụng), mỗi trạm tối đa 1 dòng; đổi giá thì dòng cũ tự về `0`. Mọi truy vấn giá đi qua bảng này.
- **Sửa chỉ đổi giá**: mã và tên công đoạn không sửa được (bổ sung theo yêu cầu khi triển khai).
- **Lịch sử giá** (modal trên trang Stations): chọn công đoạn → các lần đổi giá (chênh lệch so với giá trước) và **thời gian áp dụng** (từ … đến …), mới nhất trước.
- Trang kết quả / Excel hiện giá trạm **lúc tính**, đổi giá không làm đổi báo giá cũ (như `system_config`).
- Giữ nguyên: công thức tính, làm tròn, URL đang có (trừ `POST /Stations/Edit` → `POST /Stations/EditCost`), giá 16 số lẻ.

### Quyết định

| Vấn đề | Chọn | Lý do |
|---|---|---|
| Thời gian áp dụng | Từ `create_at` (lúc lưu) đến `create_at` của dòng kế tiếp cùng trạm | Khớp quy tắc "dòng `is_activate = 1` là giá hiện hành"; không cần cột ngày kết thúc |
| Trạm chưa có giá | Không có dòng `is_activate = 1` | `station_cost` NOT NULL, lịch sử không có dòng "giá rỗng" |
| Bỏ trống giá khi trạm đã có giá | Không cho, chỉ đổi sang giá khác (kể cả 0) | Như trên. Trước đây được (lưu NULL) |
| Sửa mà giá không đổi | Không thêm dòng, thông báo "không thay đổi" | Lịch sử chỉ chứa lần đổi giá thật |
| Sửa tên / mã | Không cho: Sửa chỉ có ô giá (`POST /Stations/EditCost`), mã và tên chỉ đọc | Yêu cầu "ko sửa tên, chỉ sửa giá" |
| Hai lần đổi giá cùng lúc | Unique index lọc chặn, báo lỗi | Không bao giờ có 2 giá hiện hành |
| Giá trên trang kết quả / Excel | Dòng mới nhất có `create_at` ≤ `results_cost.create_at`; không có → trống. **Sau này:** đọc từ `results_cost.calc_data`, cách này chỉ còn cho kết quả cũ (mục 3) | Giống `system_config`; báo giá cũ giữ đúng giá trạm lúc tính. Không lấy "dòng đầu tiên" như `system_config`: trạm chưa có giá lúc tính thì chi phí công đoạn cũng để trống |
| "Áp dụng từ" của giá chép từ cột cũ / giá ban đầu | `station.create_at` | Không biết giá cũ có từ lúc nào; lấy ngày tạo trạm thì mọi kết quả tính sau khi có trạm đều tìm được giá (dùng `update_at` sẽ làm báo giá cũ mất giá trạm) |
| Giá ban đầu (23 trạm mẫu) | Chỉ trạm vừa thêm, hoặc mọi trạm khi bảng lịch sử còn trống | Chạy lại script không ghi đè giá đã đổi trên app |
| Xem lịch sử | Modal, chỉ có ô chọn công đoạn; mới nhất trước; không lọc / sắp xếp / phân trang; trang tải sẵn lịch sử mọi trạm | Mỗi năm chỉ đổi giá 1–2 lần. Bản đầu là trang riêng `/Stations/PriceHistory` có bộ lọc + sắp xếp, đã bỏ theo yêu cầu |
| Giá đặt trước cho ngày tương lai | Chưa làm (spec 11) | Mâu thuẫn với "dòng mới nhất = giá hiện hành" |

### Các bước

#### 1.1. Database — `database/QES_create_tables.sql`

- [x] Tạo bảng `station_cost_history` (`IF OBJECT_ID(...) IS NULL`), cột như DATABASE.md 3.4: mặc định `is_activate` = 1, `create_at` = `GETUTCDATE()`, `create_by` = `N'admin'`.
- [x] Index `IX_station_cost_history_station_create_at` (`station_id`, `create_at`); unique lọc `UQ_station_cost_history_active` (`station_id`) `WHERE is_activate = 1`. Index lọc cần `QUOTED_IDENTIFIER ON` mà sqlcmd mặc định OFF → đầu script đặt `SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;`.
- [x] Chuyển giá cũ: nếu cột `station.station_cost` còn, chép các giá khác NULL sang (`is_activate` = 1, `create_at` = `station.create_at`, `create_by` = `admin`, chỉ trạm chưa có dòng lịch sử), rồi `DROP COLUMN station_cost`, cả hai trong một transaction (`XACT_ABORT ON`). Câu chép viết trong `EXEC(N'...')`, vì batch tham chiếu cột không tồn tại sẽ lỗi ngay khi biên dịch.
- [x] Bỏ 2 khối nâng cấp cũ của `station_cost` (thêm cột + điền giá, nới lên DECIMAL(28,16)). Nếu giữ, chạy lại script sẽ **thêm lại cột vừa xóa**.
- [x] Bỏ `station_cost` trong `CREATE TABLE station` và trong INSERT dữ liệu ban đầu. Dữ liệu mẫu để trong biến bảng `@seed` (`COLLATE DATABASE_DEFAULT` để không lỗi collation), INSERT trạm dùng `OUTPUT inserted.Id`, rồi ghi giá ban đầu (`create_at` = `station.create_at`) **chỉ cho trạm vừa thêm**, hoặc cho mọi trạm mẫu khi bảng lịch sử còn trống. Metal021 vẫn không có giá.

#### 1.2. Entity, DbContext

- [x] `Models/Entities.cs`: bỏ `Station.StationCost`; thêm `StationCostHistory` (`Id`, `StationId`, `StationCost`, `IsActivate`, `CreateAt`, `CreateBy`). Không kế thừa `BaseEntity` (không có `update_at`), service tự gán `CreateAt` như `SystemConfig`.
- [x] `Data/AppDbContext.cs`: map bảng / cột, `HasPrecision(28, 16)`, khai báo 2 index (`HasFilter("[is_activate] = 1")`) cho khớp script.

#### 1.3. Stations — `StationService`, `StationsController`, view

- [x] `Query()`: giá hiện hành và "Áp dụng từ" lấy bằng subquery dòng `is_activate = 1`. Sắp xếp `stationcost` theo giá đó, thêm `costfrom`.
- [x] `CreateAsync`: có giá → trong một transaction lưu trạm, rồi thêm dòng lịch sử đầu tiên với `Id` vừa có (`create_at` = `station.create_at`).
- [x] `UpdateCostAsync` (thay `UpdateAsync`, **chỉ đổi giá**): giá khác giá hiện hành → trong một transaction `ExecuteUpdateAsync` dòng hiện hành về `is_activate = 0` **trước**, rồi thêm dòng mới (đúng thứ tự để không vướng unique index lọc). Giá không đổi → không ghi. Ô giá trống mà trạm đã có giá → `BadRequestException`. Vi phạm `UQ_station_cost_history_active` → `ConflictException`.
- [x] `public LoadCostsAsync()` → `StationCosts` gồm `Current(stationId)` và `At(stationId, thờiĐiểm)` (dòng mới nhất có `create_at` ≤ thời điểm, không có → null). `BomService` gọi sang.
- [x] `GetPriceHistoryAsync()`: lịch sử mọi trạm (đọc 1 lần), mỗi trạm mới nhất trước; giá trước / "Áp dụng đến" = dòng liền trước / kế tiếp cùng trạm theo `Id` (cùng thứ tự với `create_at`, vì dòng chỉ được thêm).
- [x] `StationsController`: `EditCost` (thay `Edit`); `Index` truyền thêm lịch sử giá cho modal.
- [x] `Views/Stations/Index.cshtml`: nút **Lịch sử giá** đầu trang, cột **Áp dụng từ**, menu ⋯ có **Sửa giá** (modal: mã, tên chỉ đọc; giá hiện hành + thời điểm áp dụng; ô giá mới) và **Lịch sử giá** (modal: ô chọn công đoạn + bảng). Thông báo khi đổi giá có thời điểm áp dụng.
- [x] Key dịch vi + ja: 29 key mới nhóm `Station` + `Result.MixedStationCost`; bỏ `Station.EditTitle`, `Station.Updated` (không còn dùng). Hai file giữ cùng bộ key.

#### 1.4. BOM — `BomService`

- [x] `CalculateAsync`: giá trạm lấy từ `StationService.LoadCostsAsync().Current`, thay cho `station.StationCost`. Cách tính và làm tròn giữ nguyên.
- [x] `GetResultAsync` / `ExportExcel`: giá trên header cột Metal = `At(stationId, results_cost.create_at)` của từng item; các item có giá khác nhau → nối " / " theo thứ tự thời điểm tính (giống cấu hình); Excel: một giá → ô số đủ số lẻ, nhiều giá → chữ.

#### 1.5. Kiểm tra

- [x] Build: 0 lỗi, 0 cảnh báo.
- [x] Script trên DB test local: DB mới (23 trạm, 22 giá); DB cũ `station_cost` DECIMAL(18,6) có giá đã sửa / NULL / trạm thêm tay / trạm mẫu bị xóa → giá chép sang đúng từng số, "Áp dụng từ" = `station.create_at`, giá NULL không có dòng, cột cũ bị xóa, chạy lại 2 lần không đổi gì; bước chuyển giá lỗi mà vẫn chạy tiếp (kiểu SSMS) → không ghi gì, sửa lỗi chạy lại thì đúng; DB đổi collation sau khi tạo bảng → không lỗi. (Sửa 2 lỗi tìm được: giá mẫu ghi đè khi bước chuyển giá lỗi; xung đột collation khi so `station_code`.)
- [x] Chạy thử app trên DB mới: danh sách, Sửa giá (2 lần) → modal Lịch sử giá đủ 3 dòng mới nhất trước, chênh lệch, badge Đang áp dụng, 23 trạm trong ô chọn, trạm chưa có giá; giao diện ja.
- [ ] Các bước dưới chưa chạy hết (dừng giữa chừng theo yêu cầu). Trên DB test riêng (không ghi gì lên `192.168.4.10`):
  - Thêm trạm có giá và không có giá.
  - Đổi giá 2 lần → 3 dòng, chỉ dòng cuối `is_activate = 1`.
  - Chỉ sửa tên → không thêm dòng.
  - Bỏ trống giá → báo lỗi.
  - 16 số lẻ được nhận, 17 số lẻ bị từ chối.
  - 2 request đổi giá song song → 1 request lỗi, vẫn chỉ 1 dòng `is_activate = 1`.
- [ ] Tính trước và sau khi đổi giá: `process_cost` theo giá lúc bấm Tính. Trang kết quả và Excel của item tính trước vẫn hiện giá cũ; xem chung 2 item → "giá cũ / giá mới".
- [ ] So sánh trước / sau (như đợt refactor) cho các trang không liên quan (Products, Import, Lịch sử tính, Cấu hình): HTML giống hệt.

### Rủi ro

- Script **xóa cột** `station.station_cost`: bản code đang chạy lỗi ngay ở Stations, nút Tính, trang kết quả. Thứ tự deploy: dừng app → backup DB → chạy script → chép code mới → bật lại. Ở máy local cũng phải dừng `dotnet run` trước.
- Không lùi được bằng script cũ (cột đã bị xóa). Muốn lùi phải tự thêm lại cột từ các dòng `is_activate = 1`, nên phải backup DB server trước khi chạy.
- Giá chép từ cột cũ có "Áp dụng từ" = ngày tạo trạm (gần đúng). Báo giá tính trước đó vẫn hiện giá này, vì không còn dữ liệu giá cũ hơn (giống hành vi hiện tại).
- DB local và server đang có `station_cost` DECIMAL(18,6): giá chép sang chỉ có 6 số lẻ (vd. Metal005 = `6598.578799`). Cần nhập lại giá đủ số lẻ qua Sửa; việc này sẽ tạo thêm 1 dòng lịch sử.

## 2. Refactor: MVC, giảm số file — đã xong

### Mục tiêu

- Project chỉ còn các phần chính: **Controllers, Models, Views, Services, Data**.
- **Mỗi màn hình có 1 controller + 1 service.** Hàm dùng chung để `public` trong service của màn hình sở hữu nó, service khác inject và gọi sang (không tách lớp "common").
- **Migration = `database/QES_create_tables.sql`** (giữ nguyên, chạy lại nhiều lần an toàn). Không dùng EF Core Migrations.
- Bỏ lớp trung gian không cần: interface của service, cặp DTO ↔ ViewModel chuyển qua lại.
- Bỏ action / màn hình không còn dùng.
- **Không đổi hành vi**: URL, công thức tính, import, Excel, song ngữ giữ nguyên.

### Kết quả (nhánh `refactor/simplify`)

| | Trước | Sau |
|---|---|---|
| File C# | 83 | 29 |
| View (`.cshtml`) | 24 | 18 |
| Service | 14 class + 12 interface | 7 class |
| Key dịch mỗi ngôn ngữ | 323 | 293 |

#### Màn hình → controller → service

| Màn hình | Controller | Service | Gọi sang service khác |
|---|---|---|---|
| BOM, Kết quả tính, Xuất Excel | `BomController` | `BomService` | `PriceProductService.GetAllAsync`, `SystemConfigService.LoadAsync` |
| Lịch sử tính | `HistoryController` | `HistoryService` | — |
| Upload File (import capacity / BOM) | `ImportController` | `ImportService` | — |
| Products (item + công đoạn + vật tư) | `ItemsController` | `ItemService` | — |
| Price Product | `PriceProductsController` | `PriceProductService` | — |
| Danh sách công đoạn (Stations) | `StationsController` | `StationService` | — |
| Cấu hình | `SystemConfigController` | `SystemConfigService` | — |
| Trang lỗi, đổi ngôn ngữ | `HomeController` | — | — |

`AppController` là lớp cơ sở của mọi controller (`Success` / `Error` / `Info`, `LocalOrNull`).

#### Cấu trúc

```
QES/
├── Controllers/      9 file (8 màn hình + AppController)
├── Services/         7 file, class cụ thể, không interface
├── Models/           9 file
│   ├── Entities.cs           entity EF: Item, MaterialItem, Station, WoConfig, ResultCost, SystemConfig
│   ├── Common.cs             QueryParams, PagedResult, ListState, ErrorViewModel, exception, CurrentUser
│   └── <Màn hình>Models.cs   Bom, History, Import, Item, PriceProduct, Station, SystemConfig
├── Views/            18 file
├── Helpers/          ViewHelpers.cs (Fmt, SortHeader, ActiveIf), Localization.cs (JsonStringLocalizer, AppLanguages)
├── Data/             AppDbContext.cs
├── database/         QES_create_tables.sql  ← migration
├── Resources/Lang/   vi.json, ja.json
└── Program.cs
```

**Quy ước:**

- Controller gọi thẳng service (đăng ký `AddScoped<XxxService>()`), không dùng `AppDbContext`.
- **Một model cho cả view và service**: form bind thẳng vào model, service nhận và trả model đó. Entity không đưa ra view.
- Mỗi thư mục một namespace: `QES.Controllers`, `.Services`, `.Models`, `.Helpers`, `.Data`.
- Đổi cấu trúc bảng: sửa `QES_create_tables.sql` (viết kiểu `IF NOT EXISTS` để chạy lại an toàn) + entity / `AppDbContext`, chạy script trên DB **trước** khi chép code mới.

### Đã làm

#### 1. Xóa code không dùng

- [x] Dashboard: `HomeController.Index`, `DashboardService` + interface, `DashboardViewModel`, `Views/Home/Index`. `/Home` giờ trả 404; trang mặc định `/` vẫn là BOM.
- [x] Stations: Create / Edit / ToggleActive / Delete cùng 3 view, `StationFormViewModel`, `StationRequest` và 4 hàm service. Giữ `Index` và `EditCost`.
- [x] Items: `Create` + view (chỉ có link từ Dashboard); gộp `_Form` vào `Edit`.
- [x] `CurrentUser` + interface → hằng số `CurrentUser.Name = "admin"` (`Models/Common.cs`).
- [x] 30 key dịch không còn dùng (`Dashboard.*`, `Station.Create*`, `Product.Create*`...).
- [x] Package `Microsoft.EntityFrameworkCore.Design` (chỉ cần cho EF migrations).

#### 2. Gộp Models

- [x] `Entities/`, `DTOs/`, `ViewModels/`, `Exceptions/` → `Models/` (1 file mỗi màn hình). Bỏ class trùng (`ItemRequest`, `MaterialItemRequest`, `WoConfigRequest`...) và hàm chuyển đổi `ToRequest()`.

#### 3. Services: bỏ interface, mỗi màn hình 1 service

- [x] Xóa `Services/Interfaces/` (12 file).
- [x] `ItemService` + `MaterialItemService` + `WoConfigService` → `ItemService`.
- [x] `BomExcelExporter` → `BomService.ExportExcel`.
- [x] `CapacityImportService` + `BomImportService` + `ImportFileReader` + `CsvParser` + `ImportSampleBuilder` + `Helpers/ImportFileStore` → `ImportService`.
- [x] Hàm dùng chung để public: `PriceProductService.GetAllAsync`, `SystemConfigService.LoadAsync` (BomService gọi khi tính và hiện kết quả).

#### 4. Controllers, Helpers

- [x] `LanguageController` → `HomeController.SetLanguage` (`POST /Home/SetLanguage`).
- [x] `Fmt` + `HtmlHelpers` → `Helpers/ViewHelpers.cs`; 3 file `Localization/` → `Helpers/Localization.cs`.

#### 5. Kiểm tra

- [x] Build: 0 lỗi, 0 cảnh báo.
- [x] Chạy bản **trước** và **sau** refactor trên 2 DB test riêng (`localhost\SQLEXPRESS`, tạo bằng `QES_create_tables.sql` + store giá giả), cùng 102 request: Import (xem trước, xác nhận, hủy, CSV + XLSX, file lỗi, file mẫu), BOM → Tính → Kết quả, Xuất Excel (vi + ja), Lịch sử, Products (sửa item, thêm / sửa / xóa vật tư và công đoạn, các ca lỗi), Stations sửa giá, Cấu hình, đổi ngôn ngữ. **Kết quả giống hệt** (HTML, nội dung Excel), trừ `/Home` (Dashboard đã bỏ → 404). Log không có key dịch thiếu, không có exception.
- [x] Không ghi gì lên server `192.168.4.10`.

### Rủi ro và lưu ý

- Diff lớn (đổi namespace, chuyển file) → nên merge sớm, tránh có nhánh khác sửa cùng file trong lúc làm.
- Link / bookmark cũ tới `/Home`, `/Stations/Create`, `/Stations/Edit/{id}`, `/Items/Create` giờ trả 404.
- `appsettings.json` đang chứa mật khẩu DB và đã commit vào git → nên chuyển sang user-secrets hoặc biến môi trường (ngoài phạm vi refactor).

## 3. Dữ liệu lúc tính (`results_cost.calc_data`) — đã làm

Thiết kế: [`DATABASE.md`](./DATABASE.md) 3.6. Quy tắc: [`spec.md`](./spec.md) 5.6, 5.7.

### Mục tiêu

- Khi Tính, lưu kèm mỗi item một JSON các dữ liệu dùng để tính **tại thời điểm đó**: giá nhân công, tỉ giá USD, % cộng thêm; mã, tên, giá công đoạn của mọi trạm và thời gian của item tại từng trạm; vật tư (SKU, BOM, đơn giá, thành tiền).
- Xem lại kết quả (trang kết quả, Excel, mở từ Lịch sử tính) đọc từ JSON này, nên sau này đổi giá công đoạn / cấu hình / import lại năng lực / thêm trạm cũng không làm đổi kết quả đã tính.

### Quyết định

| Vấn đề | Chọn | Lý do |
|---|---|---|
| Nơi lưu | 1 cột `calc_data NVARCHAR(MAX) NULL` trong `results_cost` | Theo yêu cầu; ghi cùng dòng kết quả, một lần SaveChanges. Không cần bảng chi tiết |
| Trạm lưu vào JSON | **Mọi trạm** (kể cả tạm dừng, chưa có giá), `time` = 0 nếu item không đi qua | Header trang kết quả hiện giá mọi cột trạm; ~2–3 KB / item |
| Cột trạm trên trang kết quả | Các trạm trong JSON của bảng giá đó (xem PA2 bên dưới) | Trạm thêm sau không hiện với item tính trước |
| Kết quả cũ (`calc_data` NULL) | Không ghi bù; khi xem thì dựng lại từ lịch sử giá / cấu hình tại `create_at`, thời gian theo `wo_config` hiện tại | Không biết chắc thời gian lúc đó; giữ cách hiện cũ cho các dòng này |
| Vật tư | Lưu, chưa hiển thị | Yêu cầu chỉ cần lưu để truy vấn lại (`OPENJSON(calc_data, '$.materials')`) |
| Xem chung item có `calc_data` khác nhau | **PA2**: tách theo bảng giá (cấu hình + mã / tên / giá mọi trạm), mỗi bảng giá 1 bảng trên web + 1 sheet Excel, ghi chỗ khác bảng giá trước | Chọn giữa 3 phương án (PA1: 1 bảng ghi "a / b"; PA2: tách bảng; PA3: không cho xem chung). PA2 giữ header đúng tuyệt đối và ô Excel là số; chỉ 1 bảng giá thì giống như trước |
| Khi nào là "khác bảng giá" | Khác bất kỳ: 1 trong 3 cấu hình, giá / mã / tên một trạm, có trạm mới | Header luôn đúng; thêm trạm hiếm và đúng là bảng giá đã đổi. Thời gian, vật tư không tính (đã hiện từng dòng) |
| Excel nhiều bảng giá | Mỗi bảng giá 1 sheet "Bảng tính giá (n)"; sheet "Tỉ giá" vẫn 1 bảng, thêm cột Tỉ giá / % cộng thêm | Mỗi sheet đúng mẫu, giữ cố định header; sheet Tỉ giá vẫn lọc được |

### Đã làm

- [x] Script: `calc_data` trong `CREATE TABLE results_cost` + khối nâng cấp `IF COL_LENGTH(...) IS NULL ALTER TABLE ... ADD` (dòng cũ NULL).
- [x] `ResultCost.CalcData` + map cột `calc_data`.
- [x] `BomCalcSnapshot` / `BomCalcStation` / `BomCalcMaterial` (`Models/BomModels.cs`), JSON camelCase (`System.Text.Json`, mặc định Web).
- [x] `BomService.CalculateAsync`: ghi JSON cho từng item lưu được; `Compute` trả thêm danh sách vật tư đã tính.
- [x] `BomService.GetResultAsync`: cấu hình, giá trạm, thời gian, cột trạm lấy từ JSON; dòng NULL → `RebuildSnapshotsAsync` (cách cũ). Excel dùng cùng dữ liệu.
- [x] Kiểm tra trên DB test local (20/20): JSON đủ cấu hình / 23 trạm / giá đủ số lẻ / Metal021 `null` / thời gian / vật tư; sau khi đổi giá trạm, sửa dòng lịch sử giá, nhân đôi cấu hình, đổi `wo_config`, thêm trạm → trang kết quả và file Excel **giống hệt** trước; dòng cũ NULL vẫn hiện (theo lịch sử); xem chung dòng mới + cũ; giao diện ja. Script chạy trên DB chưa có cột → thêm cột, chạy lại 2 lần không lỗi.
- [x] PA2 (nhiều bảng giá): `BomPriceGroup` (`Models/BomModels.cs`); `GetResultAsync` gom item theo bảng giá (`SamePrices`), ghi chỗ khác (`DescribeChanges`); `Views/Bom/Result.cshtml` mỗi bảng giá 1 bảng ở cả 2 tab; `ExportExcel` mỗi bảng giá 1 sheet. Bỏ cách ghi "a / b" (`ConfigText`, `MixedConfig`, `StationCostsOf`, key `Result.MixedConfig` / `Result.MixedStationCost`), thêm 6 key `Result.*` (vi + ja). Sau đó bỏ dòng "N item · tính lúc / từ … đến …" (key `GroupAt`, `GroupRange`) trên web và Excel; Excel dòng 2 chỉ ghi chỗ khác bảng giá trước.
- [x] Kiểm tra PA2 trên DB test local (29/29): 1 bảng giá (dòng cũ dựng lại + dòng mới cùng giá) → 1 bảng, không cảnh báo, Excel 2 sheet như cũ; đổi giá Metal005 + giá nhân công, thêm trạm → 3 bảng giá đúng thứ tự, header đúng từng nhóm, dòng "Khác bảng giá", tab Giá bán tách theo nhóm; Excel 3 sheet giá (ô số, đủ số lẻ) + sheet Tỉ giá 7 cột; dòng cũ (danh sách trạm hiện tại) với dòng mới → "không có trạm này"; ja.
- [x] 23/12/2026: đã chạy `database/QES_create_tables.sql` trên server `192.168.4.10` (DB `QES`): thêm cột `calc_data` NVARCHAR(MAX) NULL; 2 dòng `results_cost` cũ để NULL; số dòng các bảng khác không đổi. Code mới đọc cột này, nên bản code cũ vẫn chạy được (không đọc cột), còn bản mới cần DB đã có cột.

## 4. Item nhiều phiên bản (`item.revision`) — đã làm

Thiết kế: [`DATABASE.md`](./DATABASE.md) 3.1. Quy tắc: [`spec.md`](./spec.md) 6.6 (và 5.3, 5.5, 5.6, 5.7, 5.9, 6.1 – 6.5).

### Mục tiêu

- Item đã tính mà cần tính lại (đổi năng lực / BOM, hoặc chỉ để tính theo giá hiện tại) → lưu thành **item khác** (phiên bản mới), báo giá cũ giữ nguyên.
- Item đã tính không hiện lại ở trang BOM; chỉ khi upload lại cả file capacity và BOM (kể cả không thay đổi) mới tính lại được.
- Trước khi tính, upload lại cùng mã là cập nhật nếu có thay đổi.
- Trang kiểm tra file cho biết từng item sẽ được xử lý thế nào và thay đổi gì.

### Quyết định

| Vấn đề | Chọn | Lý do |
|---|---|---|
| Lưu phiên bản | Cột `item.revision INT NOT NULL DEFAULT 1`, UNIQUE (`Item_no`, `revision`); mỗi phiên bản 1 dòng `item` (Id riêng) | `wo_config`, `material_item`, `results_cost` vẫn trỏ `item_id` như cũ, không đổi bảng nào khác; kết quả cũ trỏ đúng phiên bản đã tính |
| Đánh dấu đã tính | Không thêm cột: có dòng `results_cost` = đã tính = khóa | Như trang BOM đang lọc (`NOT EXISTS`) |
| So khi upload | So với phiên bản mới nhất; chưa tính → cập nhật tại chỗ / không đổi; đã tính → luôn tạo phiên bản mới (kể cả file không đổi) | Mỗi mã tối đa 1 phiên bản chưa tính; upload lại = cách tính lại theo giá mới |
| Dữ liệu phiên bản mới | Chỉ phần của file tạo ra nó (capacity: `dwg_no` + công đoạn; BOM: vật tư); không chép công đoạn / vật tư của phiên bản trước (chỉ chép `description`; BOM giữ `dwg_no`) → phải upload cả 2 file, thứ tự tùy ý, file sau sửa tại chỗ | Yêu cầu 25/12/2026: không tính phiên bản mới với dữ liệu cũ. Trước đó chép phần file không có từ phiên bản trước |
| Kiểm tra trước khi ghi | Bảng "Xử lý item" ở trang kiểm tra; dấu `plan` (SHA-256 của mã / cách xử lý / phiên bản) gửi kèm Xác nhận; lúc ghi phân loại lại, khác → không ghi | Không ghi khác với những gì người dùng đã xem (vd. item vừa được tính ở tab khác) |
| Hiển thị phiên bản | Không hiện ở bất cứ đâu: mọi trang, thông báo và Excel chỉ ghi mã; bảng Xử lý item không có cột phiên bản, chỉ ghi "Bản mới" | Yêu cầu 25/12/2026 (bỏ `N36691302 (R4)`). Trước đó (mặc định tự chọn) ghi `ABC-001 (R2)` từ R2 |
| Upload lại item đã tính mà file không đổi | Cột Chi tiết ghi "Không thay đổi so với bản trước" + cảnh báo chung số bản mới, nhắc upload file còn lại; không chặn | **Mặc định tự chọn** |
| Products | Liệt kê mọi phiên bản (sắp theo mã rồi phiên bản, không ghi số); phiên bản đã tính chỉ xem | **Mặc định tự chọn** |
| Item No | Chỉ sửa ở R1 (R1 còn sửa được thì chưa có phiên bản khác); từ R2 chỉ đọc | Các phiên bản giữ chung mã |
| Số liệu import cũ (`CapacityImportResult`, `BomImportResult`...) | Bỏ, thay bằng `ImportResult` + `ItemImportLine` | Không còn hiện ở đâu (5.5 đã bỏ số liệu theo bảng) |

### Đã làm

- [x] Script: `revision` + UNIQUE (`Item_no`, `revision`) trong `CREATE TABLE item`; khối nâng cấp: thêm cột (dòng cũ = 1), thêm ràng buộc, xóa ràng buộc / index unique cũ chỉ trên `Item_no` (tên nào cũng xóa). Chạy lại nhiều lần không lỗi.
- [x] `Item.Revision` + map cột; index unique EF đổi sang (`ItemNo`, `Revision`); `Fmt.ItemNo` (đã bỏ 25/12/2026).
- [x] `ImportService`: phân loại theo phiên bản mới nhất (`LatestItemsAsync`, `Classify`), chi tiết thay đổi, ghi trong 1 transaction (tạo / cập nhật / phiên bản mới); dấu `plan` (`SetPlan`). `ImportController.Confirm` nhận `plan`, khác → `Import.PlanChanged`.
- [x] `Views/Import/Preview.cshtml`: bảng Xử lý item (đếm, badge, chi tiết, cảnh báo phiên bản mới), input ẩn `plan`.
- [x] Products: badge Đã tính, chỉ xem (không nút sửa / xóa / thêm), chặn cả ở server (`ItemService.EnsureEditableAsync`) khi sửa / xóa item, công đoạn, vật tư; Item No chỉ đọc từ R2; dòng Phiên bản ở trang chi tiết (đã bỏ 25/12/2026).
- [x] BOM, kết quả (web + Excel 2 sheet), Lịch sử tính: hiện phiên bản; sắp theo Item = mã rồi phiên bản (đã bỏ 25/12/2026, xem dưới).
- [x] 26 key ngôn ngữ mới (vi + ja), không có key thừa.
- [x] Kiểm tra trên DB test local (54/54): tạo R1, cập nhật tại chỗ; tính → ẩn khỏi BOM, khóa ở Products (cả khi POST thẳng); upload lại không đổi → R2 (chép công đoạn / vật tư / dwg); sửa R2 chưa tính → tại chỗ, không tạo R3; chi tiết thay đổi capacity đúng thứ tự; item được tính giữa lúc kiểm tra và xác nhận → không ghi gì; thiếu `plan` → không ghi; xóa R2 chưa tính → upload lại tạo R2; Lịch sử / kết quả / Excel ghi (R2); sửa R2 (mã giữ nguyên); giao diện ja. Script nâng cấp từ bản cũ (và từ biến thể index `IX_item_Item_no`) chạy 2 lần không lỗi, dòng cũ = R1, chỉ còn ràng buộc mới, chặn trùng (mã, phiên bản). Kiểm tra lại PA2 (31/31). Build 0 cảnh báo, 0 lỗi.
- [x] 25/12/2026: phiên bản mới không chép công đoạn / vật tư của phiên bản trước, phải upload cả 2 file (bỏ phần chép trong `ImportCapacityAsync` / `ImportBomAsync`); cảnh báo trên trang kiểm tra theo loại file (`Import.NewRevisionNoteCapacity` / `Import.NewRevisionNoteBom`), "Không thay đổi so với phiên bản trước" (`Import.SameAsPrevious`). Kiểm tra trên DB test local (35/35): capacity tạo R2 chỉ có công đoạn (không lấy vật tư, không lấy công đoạn ở trạm tạm dừng), chưa hiện ở trang BOM → BOM sửa tại chỗ R2 → tính được; BOM tạo R3 chỉ có vật tư → Tính báo chưa có thời gian công đoạn, không lưu → capacity sửa tại chỗ R3 → tính được; cảnh báo vi / ja. Kiểm tra 54/54 ở trên là theo cách cũ (có chép).
- [x] 25/12/2026: đã chạy `database/QES_create_tables.sql` trên server `192.168.4.10` (DB `QES`) (chạy tay). Code mới cần cột `revision` nên script phải chạy **trước** khi deploy code mới. Code cũ vẫn chạy được với DB đã nâng cấp cho đến khi có R2 (code cũ coi `Item_no` là duy nhất).
- [x] 25/12/2026: không hiện số phiên bản trên giao diện (bỏ kiểu `N36691302 (R4)`). Products (danh sách; chi tiết bỏ dòng Phiên bản, badge Đã tính cạnh Item No; trang sửa ghi "Item No giữ như bản đã tính trước đó, không sửa được."), BOM (Chờ tính báo giá), kết quả + Excel, Lịch sử tính, thông báo chỉ ghi mã. Bảng Xử lý item bỏ cột Phiên bản, badge "Bản mới", đếm "Bản mới: n", cảnh báo / chi tiết nói "bản mới / bản cũ / bản trước". Bỏ `Fmt.ItemNo`, `Revision` trong DTO BOM / kết quả / lịch sử, key `Field.Revision`, `Import.NewRevision` (còn 347 key, không thừa / thiếu). `item.revision` vẫn dùng nội bộ (so bản mới nhất, dấu `plan`, Item No chỉ đọc, thứ tự Products). Không đổi DB. Kiểm tra trên DB test local (52/52): các trang trên (vi + ja), Excel 2 sheet, thông báo ghi / tính / khóa / sửa / xóa không có `(R…)`, `R… → R…`, chữ "phiên bản"; chạy lại kiểm tra no-copy theo giao diện mới (35/35). Build 0 cảnh báo, 0 lỗi.

### Rủi ro và lưu ý

- Item đã tính trước đây (toàn R1) bị khóa ngay khi deploy: muốn sửa phải upload lại cả 2 file để tạo R2.
- Chỉ upload 1 file → phiên bản mới thiếu nửa dữ liệu: thiếu vật tư thì chưa hiện ở trang BOM, thiếu công đoạn thì Tính không lưu.
- 37 dòng `results_cost` trên server trỏ tới item đã bị xóa (mục 5) không ảnh hưởng: chỉ khóa item còn tồn tại.

## 5. Việc còn mở

- [ ] Công thức cột Phân loại.
- [ ] 37 dòng `results_cost` trên server trỏ tới item đã bị xóa — chưa xóa, chờ quyết định.
- [x] 23/12/2026: đã chạy `database/QES_create_tables.sql` trên server `192.168.4.10` (DB `QES`): tạo `station_cost_history`, chép 23 giá (đủ số lẻ, Áp dụng từ = 16/12/2026 08:55 giờ VN), xóa cột `station.station_cost`. Từ đây chỉ chạy bản code mới với DB này.
