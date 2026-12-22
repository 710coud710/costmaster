# Kế hoạch refactor: MVC, giảm số file

Kế hoạch cũ (chuyển Web API → MVC, giai đoạn 0–10, đã xong) xem trong git history (commit `0f8a207`).

## Mục tiêu

- Project chỉ còn các phần chính: **Controllers, Models, Views, Services, Data**.
- **Mỗi màn hình có 1 controller + 1 service.** Hàm dùng chung để `public` trong service của màn hình sở hữu nó, service khác inject và gọi sang (không tách lớp "common").
- **Migration = `database/QES_create_tables.sql`** (giữ nguyên, chạy lại nhiều lần an toàn). Không dùng EF Core Migrations.
- Bỏ lớp trung gian không cần: interface của service, cặp DTO ↔ ViewModel chuyển qua lại.
- Bỏ action / màn hình không còn dùng.
- **Không đổi hành vi**: URL, công thức tính, import, Excel, song ngữ giữ nguyên.

## Kết quả (nhánh `refactor/simplify`)

| | Trước | Sau |
|---|---|---|
| File C# | 83 | 29 |
| View (`.cshtml`) | 24 | 18 |
| Service | 14 class + 12 interface | 7 class |
| Key dịch mỗi ngôn ngữ | 323 | 293 |

### Màn hình → controller → service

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

### Cấu trúc

```
costmaster/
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
- Mỗi thư mục một namespace: `costmaster.Controllers`, `.Services`, `.Models`, `.Helpers`, `.Data`.
- Đổi cấu trúc bảng: sửa `QES_create_tables.sql` (viết kiểu `IF NOT EXISTS` để chạy lại an toàn) + entity / `AppDbContext`, chạy script trên DB **trước** khi chép code mới.

## Đã làm

### 1. Xóa code không dùng

- [x] Dashboard: `HomeController.Index`, `DashboardService` + interface, `DashboardViewModel`, `Views/Home/Index`. `/Home` giờ trả 404; trang mặc định `/` vẫn là BOM.
- [x] Stations: Create / Edit / ToggleActive / Delete cùng 3 view, `StationFormViewModel`, `StationRequest` và 4 hàm service. Giữ `Index` và `EditCost`.
- [x] Items: `Create` + view (chỉ có link từ Dashboard); gộp `_Form` vào `Edit`.
- [x] `CurrentUser` + interface → hằng số `CurrentUser.Name = "admin"` (`Models/Common.cs`).
- [x] 30 key dịch không còn dùng (`Dashboard.*`, `Station.Create*`, `Product.Create*`...).
- [x] Package `Microsoft.EntityFrameworkCore.Design` (chỉ cần cho EF migrations).

### 2. Gộp Models

- [x] `Entities/`, `DTOs/`, `ViewModels/`, `Exceptions/` → `Models/` (1 file mỗi màn hình). Bỏ class trùng (`ItemRequest`, `MaterialItemRequest`, `WoConfigRequest`...) và hàm chuyển đổi `ToRequest()`.

### 3. Services: bỏ interface, mỗi màn hình 1 service

- [x] Xóa `Services/Interfaces/` (12 file).
- [x] `ItemService` + `MaterialItemService` + `WoConfigService` → `ItemService`.
- [x] `BomExcelExporter` → `BomService.ExportExcel`.
- [x] `CapacityImportService` + `BomImportService` + `ImportFileReader` + `CsvParser` + `ImportSampleBuilder` + `Helpers/ImportFileStore` → `ImportService`.
- [x] Hàm dùng chung để public: `PriceProductService.GetAllAsync`, `SystemConfigService.LoadAsync` (BomService gọi khi tính và hiện kết quả).

### 4. Controllers, Helpers

- [x] `LanguageController` → `HomeController.SetLanguage` (`POST /Home/SetLanguage`).
- [x] `Fmt` + `HtmlHelpers` → `Helpers/ViewHelpers.cs`; 3 file `Localization/` → `Helpers/Localization.cs`.

### 5. Kiểm tra

- [x] Build: 0 lỗi, 0 cảnh báo.
- [x] Chạy bản **trước** và **sau** refactor trên 2 DB test riêng (`localhost\SQLEXPRESS`, tạo bằng `QES_create_tables.sql` + store giá giả), cùng 102 request: Import (xem trước, xác nhận, hủy, CSV + XLSX, file lỗi, file mẫu), BOM → Tính → Kết quả, Xuất Excel (vi + ja), Lịch sử, Products (sửa item, thêm / sửa / xóa vật tư và công đoạn, các ca lỗi), Stations sửa giá, Cấu hình, đổi ngôn ngữ. **Kết quả giống hệt** (HTML, nội dung Excel), trừ `/Home` (Dashboard đã bỏ → 404). Log không có key dịch thiếu, không có exception.
- [x] Không ghi gì lên server `192.168.4.10`.

## Rủi ro và lưu ý

- Diff lớn (đổi namespace, chuyển file) → nên merge sớm, tránh có nhánh khác sửa cùng file trong lúc làm.
- Link / bookmark cũ tới `/Home`, `/Stations/Create`, `/Stations/Edit/{id}`, `/Items/Create` giờ trả 404.
- `appsettings.json` đang chứa mật khẩu DB và đã commit vào git → nên chuyển sang user-secrets hoặc biến môi trường (ngoài phạm vi refactor).

## Việc còn mở từ kế hoạch cũ

- [ ] Công thức cột Phân loại.
- [ ] 37 dòng `results_cost` trên server trỏ tới item đã bị xóa — chưa xóa, chờ quyết định.
- [ ] Server `192.168.4.10` chưa có `system_config` → chạy `database/QES_create_tables.sql` trên server trước khi deploy.
