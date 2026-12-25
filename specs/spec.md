# QES – Specification (ASP.NET Core MVC)

## 1. Tổng quan

**QES (Quote Estimation System)** là ứng dụng web **ASP.NET Core MVC**: server render HTML (Razor Views), người dùng thao tác trực tiếp trên trình duyệt — xem, thêm, sửa, xóa dữ liệu và import file CSV. Không còn tách riêng Web API + frontend.

Dữ liệu quản lý (chi tiết bảng xem [`DATABASE.md`](./DATABASE.md)):

| Màn hình | Bảng | Mô tả |
|---|---|---|
| Products | `item` | Sản phẩm / chi tiết (mã hàng, số bản vẽ) |
| Products → chi tiết | `material_item` | Vật tư cấu thành item (BOM) |
| Products → chi tiết | `wo_config` | Thời gian gia công (phút) của item tại từng trạm |
| Stations | `station`, `station_cost_history` | Danh mục trạm sản xuất, giá công đoạn hiện hành |
| Stations → Lịch sử giá (modal) | `station_cost_history`, `station` | Các lần đổi giá công đoạn và thời gian áp dụng |
| Upload File | `item`, `wo_config`, `material_item` | Import file capacity và file BOM |
| BOM | `material_item`, `item` | Chi tiết BOM: vật tư kèm ItemNo / DWGNo, chọn dòng + nút Tính |
| BOM → Kết quả tính | `results_cost` (kèm `calc_data`) | Chi phí của từng item vừa tính + thời gian tại từng trạm + giá công đoạn, cấu hình lúc tính |
| Lịch sử tính | `results_cost`, `item` | Tra cứu các item đã tính, mở lại bảng kết quả |
| Price Product | store `getPriceProduct` | Tra cứu bảng giá vật tư (chỉ xem, gọi thẳng store) |

Phạm vi phiên bản hiện tại:

- Products: sửa / xóa item, thêm / sửa / xóa công đoạn và vật tư qua giao diện web (item đã tính chỉ xem); item mới được tạo bằng import capacity.
- **Item nhiều phiên bản**: item đã tính mà upload lại (kể cả file không đổi) → tạo phiên bản mới để tính lại, kết quả cũ giữ nguyên. Phiên bản mới không lấy công đoạn / vật tư của phiên bản cũ: phải upload cả file capacity và BOM (6.6). Giao diện không hiện số phiên bản, chỉ ghi mã.
- Stations: thêm công đoạn, sửa giá (chỉ giá — mã và tên không sửa được), tạm dừng / kích hoạt lại; không xóa. Mỗi lần đổi giá được lưu lại: xem lịch sử thay đổi giá cùng thời gian áp dụng (5.4).
- Import CSV có bước **xem trước** (preview) trước khi ghi, kèm cách xử lý từng item (tạo mới / cập nhật / bản mới / không đổi).
- Danh sách có phân trang, tìm kiếm, sắp xếp.
- Trang **BOM**: chọn dòng + nút **Tính** lưu kết quả vào `results_cost` và mở trang kết quả; công thức Đơn giá / Phân loại bổ sung sau (xem 5.6, 5.7).
- Trang **Price Product**: tra cứu bảng giá từ store `getPriceProduct` (xem 5.8).
- Trang **Lịch sử tính**: tra cứu kết quả đã tính (mỗi phiên bản item chỉ tính 1 lần), mở lại bảng kết quả (xem 5.9).
- **Chưa có đăng nhập / phân quyền.** Phần "Administrator / Logout" trên header chỉ là giao diện tĩnh.
- Màn hình **QuoteEstimate** để trống, làm ở giai đoạn sau.

Kế hoạch triển khai: xem [`plan.md`](./plan.md).

## 2. Công nghệ

| Thành phần | Lựa chọn |
|---|---|
| Framework | ASP.NET Core **MVC** .NET 8.0 (LTS), Razor Views |
| ORM | Entity Framework Core 8 |
| Database | SQL Server, database **`QES`** (local: `localhost\SQLEXPRESS`) |
| Giao diện | Bootstrap 5.1, jQuery 3 (trong `wwwroot/lib`); Bootstrap Icons 1.11.3 nạp từ CDN jsDelivr (layout lấy từ project mẫu QES) |
| Validation | Data Annotations + jQuery Validation Unobtrusive (kiểm tra cả client và server) |
| Hosting | IIS (ASP.NET Core Hosting Bundle 8.0) hoặc Kestrel |

> Bootstrap Icons được nạp từ Internet (`cdn.jsdelivr.net`, trong `_Layout.cshtml`). Máy không truy cập được Internet sẽ không thấy icon (menu sidebar khi thu gọn, các nút chỉ có icon ở Stations). Nếu triển khai trong mạng nội bộ, nên chép bộ icon vào `wwwroot/lib`.

NuGet packages:

```
Microsoft.EntityFrameworkCore.SqlServer      8.*
ClosedXML                                    0.105.*   # xuất Excel bảng kết quả tính (MIT)
```

Bỏ: Swashbuckle (Swagger), CORS — không còn cần vì không có client riêng gọi API.

## 3. Kiến trúc

Một project MVC duy nhất, phân lớp:

```
Trình duyệt (HTML form, link, jQuery)
        │  GET / POST (form)
        ▼
┌──────────────────────────┐
│  Controllers (MVC)       │  Nhận request, kiểm tra ModelState, chọn View / Redirect
├──────────────────────────┤
│  Views (Razor .cshtml)   │  Render HTML theo model
├──────────────────────────┤
│  Services                │  Nghiệp vụ, kiểm tra ràng buộc, import, Excel
├──────────────────────────┤
│  Data (AppDbContext)     │  EF Core → SQL Server
└──────────────────────────┘
```

- **Mỗi màn hình có 1 controller + 1 service** (vd. `ItemsController` → `ItemService`). Hàm dùng chung để `public` trong service của màn hình sở hữu nó, service khác inject và gọi sang: `BomService` gọi `PriceProductService.GetAllAsync` (bảng giá), `SystemConfigService.LoadAsync` (cấu hình giá) và `StationService.LoadCostsAsync` (giá công đoạn hiện hành + lịch sử giá). Service là class cụ thể (không interface), đăng ký `AddScoped<XxxService>()`.
- **Controller** không dùng `AppDbContext` trực tiếp, chỉ gọi Service. Mọi controller kế thừa `AppController` (`Success()` / `Error()` / `Info()` ghi thông báo vào `TempData`; `LocalOrNull()` chỉ nhận `returnUrl` nội bộ).
- **Model** (`Models/`): một model dùng chung cho view và service — form bind thẳng vào model, service nhận / trả model đó, không có lớp DTO riêng. **Entity** (`Models/Entities.cs`) chỉ dùng trong service, không đưa ra view.
- Service báo lỗi nghiệp vụ bằng exception (`NotFoundException`, `ConflictException`, `BadRequestException`); controller bắt và chuyển thành lỗi trên form hoặc thông báo (xem mục 7).
- Riêng import: Service **không ném exception** mà trả danh sách lỗi trong kết quả; `ImportController` bắt thêm `DbUpdateException` khi Confirm (ghi đồng thời).

## 4. Cấu trúc thư mục

```
QES/
├── Controllers/                      # 1 controller / màn hình
│   ├── AppController.cs              # Controller cơ sở: Success() / Error() / Info() ghi TempData, LocalOrNull()
│   ├── BomController.cs              # Chi tiết BOM, nút Tính, Kết quả, Xuất Excel
│   ├── HistoryController.cs          # Lịch sử tính (results_cost)
│   ├── ImportController.cs           # Upload File (capacity, BOM), file mẫu
│   ├── ItemsController.cs            # Products + công đoạn + vật tư của item
│   ├── PriceProductsController.cs    # Tra cứu bảng giá (store getPriceProduct)
│   ├── StationsController.cs         # Danh sách công đoạn: thêm, sửa giá, tạm dừng, lịch sử giá (modal)
│   ├── SystemConfigController.cs     # Cấu hình giá
│   └── HomeController.cs             # Trang lỗi (cả 404), đổi ngôn ngữ (5.11)
├── Services/                         # 1 service / màn hình, class cụ thể (không interface)
│   ├── BomService.cs                 # BOM, Tính, Kết quả, Xuất Excel (ClosedXML)
│   ├── HistoryService.cs
│   ├── ImportService.cs              # Đọc CSV / XLSX, file tạm, file mẫu, import capacity + BOM
│   ├── ItemService.cs                # item + wo_config + material_item
│   ├── PriceProductService.cs        # public GetAllAsync — BomService gọi sang
│   ├── StationService.cs             # public LoadCostsAsync — BomService gọi sang
│   └── SystemConfigService.cs        # public LoadAsync — BomService gọi sang
├── Models/
│   ├── Entities.cs                   # Entity EF: Item, MaterialItem, Station, StationCostHistory, WoConfig, ResultCost, SystemConfig
│   ├── Common.cs                     # QueryParams, PagedResult, ListState, ErrorViewModel, exception nghiệp vụ, CurrentUser (tạm "admin")
│   └── BomModels.cs, HistoryModels.cs, ImportModels.cs, ItemModels.cs,
│       PriceProductModels.cs, StationModels.cs, SystemConfigModels.cs   # model của từng màn hình
├── Views/
│   ├── _ViewImports.cshtml, _ViewStart.cshtml
│   ├── Shared/       _Layout (+ .cshtml.css), _Alerts, _Pager, _ValidationScriptsPartial, Error
│   ├── Bom/          Index, Result
│   ├── History/      Index
│   ├── Import/       Index, Preview
│   ├── Items/        Index, Details, Edit
│   ├── PriceProducts/ Index
│   ├── Stations/     Index (kèm modal Thêm, Sửa giá, Lịch sử giá)
│   └── SystemConfig/ Index
├── Helpers/
│   ├── ViewHelpers.cs                # Fmt (giờ Việt Nam, định dạng số), SortHeader, ActiveIf
│   └── Localization.cs               # AppLanguages (vi, ja), JsonStringLocalizer (đọc Resources/Lang/*.json), SharedResource
├── Resources/Lang/                   # vi.json, ja.json — bản dịch, key tiếng Anh (5.11)
├── Data/AppDbContext.cs
├── database/QES_create_tables.sql    # Migration: tạo bảng + dữ liệu ban đầu (mục 9)
├── wwwroot/                          # css/site.css, js/site.js, lib/ (bootstrap, jquery, jquery-validation)
├── docs/                             # File CSV ví dụ: capacity.csv, bom.csv — app không đọc (file mẫu tải về lấy từ cấu hình Import:Samples, mục 8)
└── Program.cs
```

Namespace theo thư mục: `QES.Controllers`, `QES.Services`, `QES.Models`, `QES.Helpers`, `QES.Data`.

## 5. Giao diện

### 5.1. Layout chung

Lấy từ project mẫu QES (`Views/Shared/_Layout.cshtml`, `wwwroot/css/site.css`):

- **Header** cố định: nút thu gọn sidebar, logo "Q QES", nút đổi ngôn ngữ (Tiếng Việt / 日本語, xem 5.11), thông tin người dùng (tĩnh), nút Logout (tĩnh).
- **Sidebar** nền xanh đậm `#172b4d`, thu gọn còn icon trên desktop, trượt ẩn trên mobile (≤ 768px).
- **Footer**: "©2026 Innovation - Adtec Plasma Technology Vietnam".
- Link đang mở được đánh dấu `active` theo controller hiện tại.

Menu sidebar:

| Nhóm | Mục | Icon | Đường dẫn |
|---|---|---|---|
| MAIN MENU | Upload File | `bi-cloud-upload` | `/Import` |
| MAIN MENU | BOM — **trang mặc định** | `bi-layers` | `/` (= `/Bom`) |
| MAIN MENU | Lịch sử tính | `bi-clock-history` | `/History` |
| MAIN MENU | QuoteEstimate | `bi-file-earmark-text` | `#` (chưa làm, hiển thị mờ) |
| MASTER DATA | Products | `bi-box-seam` | `/Items` |
| MASTER DATA | Stations | `bi-diagram-3` | `/Stations` |
| MASTER DATA | Price Product | `bi-tags` | `/PriceProducts` |
| MASTER DATA | Cấu hình | `bi-gear` | `/SystemConfig` |

Thành phần dùng chung:

- **Thông báo**: sau khi thêm / sửa / xóa / import thành công hoặc thất bại, hiển thị alert Bootstrap ở đầu trang (dùng `TempData["Success"]`, `TempData["Error"]`; `TempData["Info"]` cho thông báo thông tin, vd. nút Tính chưa có logic).
- **Xác nhận xóa**: nút Xóa nằm trong `<form method="post">`, có `confirm()` trước khi gửi.
- **Bảng danh sách**: `table table-hover`, ô tìm kiếm + nút Tìm phía trên, phân trang phía dưới ("Hiển thị x–y / tổng"). Bấm tiêu đề cột để sắp xếp (các cột sắp xếp được xem 7.3). Riêng trang BOM dùng bố cục kiểu DataTables (xem 5.6).
- **Ô nhập số** (Time, Weight, BOM): `type="number"`, dùng dấu chấm thập phân, có placeholder ví dụ (`vd. 17.2`). Gõ hoặc dán dấu phẩy sẽ tự đổi thành dấu chấm (`wwwroot/js/site.js`) để trình duyệt không hiểu `17,2` thành `172`.

### 5.2. Trang mặc định — `/`

- Trang mặc định `/` là **BOM** (route `{controller=Bom}`); logo QES và nút "Về trang chủ" ở trang lỗi đều về BOM.
- Dashboard (`/Home`) **đã bỏ** → `/Home` trả trang 404.

### 5.3. Products — `/Items`

**Danh sách** (`GET /Items?search=&page=&sortBy=&sortDir=`)

| Cột | Ghi chú |
|---|---|
| Item No | Link sang trang chi tiết; chỉ ghi mã, không ghi số phiên bản (6.6). Item đã tính có badge **Đã tính** |
| Dwg No | |
| Description | |
| Số trạm | Số `wo_config` của item |
| Tổng thời gian | Σ `time` (phút) và quy đổi giờ, vd. `13.7 phút · 0.2283 h` |
| Số vật tư | Số `material_item` |
| Thao tác | Sửa, Xóa (item chưa tính); item đã tính → "Chỉ xem" (không có nút) |

- Tìm theo Item No, Dwg No, Description. 20 dòng / trang.
- Liệt kê **mọi phiên bản** (mỗi phiên bản một dòng). Sắp theo Item No → các phiên bản của cùng mã nằm liền nhau, bản cũ trước bản mới (không ghi số phiên bản; bản đã tính có badge Đã tính).
- Không có nút Thêm: item được tạo qua **import capacity** (6.3).

**Sửa** (`/Items/Edit/{id}`): form `Item No` (bắt buộc, ≤ 50, không trùng — lỗi trùng hiện ngay dưới ô), `Dwg No` (≤ 50), `Description` (≤ 255). Item No chỉ sửa được ở **phiên bản 1**; bản mới của item đã tính (phiên bản 2 trở đi) ô chỉ đọc, ghi "Item No giữ như bản đã tính trước đó, không sửa được." (server cũng không đổi mã). Lưu thành công → chuyển tới **trang chi tiết** của product kèm thông báo. Nút Hủy / Quay lại → trang chi tiết. Item **đã tính** → mở trang Sửa hoặc lưu đều quay về trang chi tiết kèm lỗi "Item 'X' đã tính nên không sửa / xóa được. Upload lại file capacity và BOM để tạo bản mới." (X chỉ là mã)

**Chi tiết** (`/Items/Details/{id}`): đầu trang có nút Sửa / Xóa / Quay lại; thông tin item (Item No kèm badge Đã tính, Dwg No, Description, Tạo lúc, Cập nhật lúc; không có dòng phiên bản) và tóm tắt Số trạm / Tổng thời gian / Số vật tư. Item **đã tính** → **chỉ xem**: không có nút Sửa / Xóa, không có cột Thao tác và form thêm ở 2 bảng dưới; đầu trang có dòng "Item đã tính: chỉ xem… upload lại cả file capacity và BOM, hệ thống tạo bản mới (không lấy công đoạn / vật tư của bản này)." kèm link **Xem kết quả** (`/Bom/Result?itemIds={id}`). Hai khu vực:

1. **Công đoạn (wo_config)** — bảng các trạm item đi qua: Station Code, Station Name, Time (phút), thao tác Sửa / Xóa. Công đoạn ở trạm đang ngưng vẫn hiển thị (chữ mờ + badge "Ngưng"). Dòng cuối là tổng thời gian (phút và giờ). Form thêm nhanh ngay dưới bảng: chọn trạm (chỉ trạm đang hoạt động và item chưa có), nhập Time. Hết trạm để thêm → thay form bằng dòng thông báo.
2. **Vật tư (material_item)** — bảng: Material No, Weight, BOM, thao tác Sửa / Xóa. Form thêm nhanh: Material No, Weight, BOM.

Sửa một dòng bằng **modal Bootstrap**:

- Công đoạn: chỉ sửa **Time** (trạm hiển thị chỉ đọc; muốn đổi trạm thì xóa rồi thêm lại). Vẫn sửa / xóa được công đoạn ở trạm đang ngưng.
- Vật tư: sửa Material No, Weight, BOM.

Các thao tác trên trang chi tiết (thêm nhanh, sửa bằng modal, xóa công đoạn / vật tư) luôn quay về **đầu trang** `Details/{id}` kèm thông báo:

- Lỗi (trùng trạm / vật tư, quá số chữ số thập phân, trạm vừa bị ngưng, item vừa được tính, dữ liệu không hợp lệ...) được gộp thành một thông báo lỗi; dữ liệu vừa nhập không được giữ lại.
- Item không còn tồn tại (vd. bị xóa ở tab khác) → về danh sách Products kèm thông báo lỗi.
- Bản ghi công đoạn / vật tư không thuộc item đang xem → báo lỗi, không thay đổi gì.

**Xóa item** (`POST /Items/Delete/{id}`): nút Xóa có ở danh sách và ở đầu trang chi tiết, form gửi kèm `returnUrl`. Tự xóa vật tư của item trong cùng một transaction; nếu item đã tính hoặc còn công đoạn → báo lỗi, không xóa. Xóa phiên bản mới nhất (chưa tính) → phiên bản trước lại là phiên bản mới nhất (6.6). Sau khi xử lý:

- Xóa từ danh sách → quay lại đúng URL danh sách đang xem (giữ tìm kiếm / sắp xếp / trang).
- Xóa từ trang chi tiết → về danh sách Products nếu đã xóa (hoặc item không còn); ở lại trang chi tiết nếu bị chặn.
- `returnUrl` không phải URL nội bộ → về `/Items`.

### 5.4. Stations — `/Stations`

Menu "Danh sách công đoạn". 23 trạm ban đầu do `database/QES_create_tables.sql` tạo sẵn; trên giao diện được thêm, **sửa giá**, tạm dừng / kích hoạt lại, xem lịch sử giá. **Mã và tên công đoạn không sửa được** sau khi thêm. **Không xóa** trạm (dùng Tạm dừng).

**Giá công đoạn lưu ở bảng `station_cost_history`** (DATABASE.md 3.4), bảng `station` không còn cột giá: mỗi lần đổi giá thêm 1 dòng; dòng `is_activate = 1` là **giá hiện hành**, dòng cũ tự về `is_activate = 0`. Mọi chỗ đọc giá đều qua bảng này.

- **Danh sách**: Station Code, Station Name, Giá công đoạn (VND/phút, giá hiện hành), **Áp dụng từ** (thời điểm giá hiện hành bắt đầu áp dụng, giờ Việt Nam; trống nếu chưa có giá), Trạng thái (badge Hoạt động / Ngưng; dòng đang tạm dừng chữ mờ), Ngày tạo (giờ Việt Nam), cột **Thao tác** là nút **⋯**. Sắp xếp theo Mã, Tên, Giá công đoạn, Áp dụng từ, Ngày tạo. Mặc định **25 dòng / trang**. URL vẫn nhận `search` (mã / tên / mô tả) và `isActive` (`true` / `false`) dù trang không có ô nhập. Đầu trang có 2 nút: **Lịch sử giá** (mọi trạm, xem dưới) và **Thêm công đoạn**.
- **Thêm công đoạn** (nút trên đầu trang → modal; `POST /Stations/Create`, form: `StationCode`, `StationName`, `StationCost`, `returnUrl`): Mã (bắt buộc, ≤ 50, không trùng — không phân biệt hoa / thường), Tên (bắt buộc, ≤ 100), Giá (để trống → chưa có giá, không ghi lịch sử; có giá → dòng lịch sử đầu tiên, áp dụng từ lúc thêm, cùng transaction với việc thêm trạm). Dưới form ghi rõ mã và tên không sửa được sau khi thêm. Công đoạn mới ở trạng thái **Hoạt động**, nên từ đó file capacity **phải có cột** theo mã này (6.3) và trang Kết quả tính / Excel có thêm 1 cột trạm (5.7).
- **Menu ⋯** của mỗi dòng:
  - **Sửa giá** (`POST /Stations/EditCost`, form: `Id`, `StationCost`, `returnUrl`): **chỉ đổi giá**. Modal hiện Mã và Tên (chỉ đọc, không gửi lên server — gửi kèm cũng bị bỏ qua), **Giá hiện hành** ("6,598.58 — áp dụng từ dd/MM/yyyy HH:mm" hoặc "Chưa có giá") và ô **Giá mới** điền sẵn giá hiện hành đủ số lẻ (bắt buộc khi trạm đã có giá). Lưu:
    - Giá **khác** giá hiện hành → trong **một transaction**: dòng hiện hành về `is_activate = 0`, rồi thêm dòng mới `is_activate = 1`, `create_at` = lúc lưu, `create_by` = người sửa. Thông báo "Đã đổi giá công đoạn 'X', áp dụng từ dd/MM/yyyy HH:mm."
    - Giá **không đổi** (so theo giá trị: `1.5` = `1.50`) → không thêm dòng, thông báo "Giá công đoạn 'X' không thay đổi."
    - Trạm **đã có giá** mà ô giá trống → báo lỗi "Công đoạn 'X' đã có giá: không thể để trống giá.", chỉ đổi sang giá khác (kể cả 0). Trạm chưa có giá + ô trống → không đổi gì.
    - Hai lần đổi giá cùng trạm cùng lúc → unique index lọc (DATABASE.md 3.4) chặn lần sau, báo "Giá công đoạn 'X' vừa được cập nhật ở nơi khác. Vui lòng tải lại trang rồi thử lại.", không ghi gì. Không bao giờ có 2 giá hiện hành.
    - Giá mới áp dụng cho các lần Tính sau; kết quả đã lưu trong `results_cost` không đổi, trang kết quả vẫn hiện giá lúc tính (5.7).
  - **Lịch sử giá**: mở modal Lịch sử giá, chọn sẵn trạm này (xem dưới).
  - **Tạm dừng** / **Kích hoạt lại** (`POST /Stations/SetActive`, form: `id`, `active` = `false` \| `true`, `returnUrl`), có hộp xác nhận: đổi `isactive` = 0 / 1. Trạm tạm dừng: không thêm công đoạn mới vào item (5.3), file capacity không bắt buộc cột của trạm và báo lỗi nếu ô > 0 (6.3); công đoạn sẵn có của item ở trạm vẫn giữ và vẫn được tính giá. Không ảnh hưởng lịch sử giá.
- Giá: số 0 – 999,999,999,999, tối đa 16 chữ số thập phân (`station_cost_history.station_cost` DECIMAL(28,16)). **Lưu và tính đúng từng số lẻ** (vd. `6598.57879924141`), không làm tròn; chỉ phần **hiển thị** làm tròn 2 số lẻ (`6,598.58`) — rê chuột vào ô giá để xem giá đầy đủ, modal Sửa giá điền sẵn giá đầy đủ.
- Sau khi lưu (thành công hay báo lỗi) → quay lại đúng URL danh sách đang xem (sắp xếp, trang); `returnUrl` không phải URL nội bộ → về `/Stations`. Lỗi (trùng mã, thiếu tên, giá sai...) gộp thành một thông báo đỏ ở đầu trang; dữ liệu vừa nhập không được giữ lại.

**Lịch sử giá** (modal trên trang Stations, không có trang riêng) — xem các lần đổi giá của một công đoạn kèm thời gian áp dụng; chỉ xem, không sửa / xóa dòng lịch sử. Mỗi năm chỉ đổi giá 1–2 lần nên trang Stations tải sẵn lịch sử của mọi trạm, không lọc / sắp xếp / phân trang.

- Mở từ nút **Lịch sử giá** trên đầu trang (giữ công đoạn đang chọn, lần đầu là công đoạn đầu tiên theo mã) hoặc mục **Lịch sử giá** trong menu ⋯ (chọn sẵn công đoạn của dòng).
- Chỉ có ô chọn **Công đoạn** (mọi trạm theo mã, kể cả đang ngưng — ghi "(Ngưng)"); đổi là hiện bảng của trạm đó ngay.
- Bảng: **mới nhất trên cùng** (theo thứ tự thêm). Trạm chưa có lần đặt giá nào → "Chưa có lịch sử giá.".

| Cột | Dữ liệu |
|---|---|
| Giá công đoạn (VND/phút) | `station_cost` (2 số lẻ, rê chuột xem đủ) |
| Chênh lệch | So với giá liền trước của trạm, kèm %: "+1,234.57 (+5.25%)" — tăng chữ đỏ, giảm chữ xanh; giá trước = 0 → không có %; giá đầu tiên → trống |
| Áp dụng từ | `create_at` (giờ Việt Nam, `dd/MM/yyyy HH:mm`) |
| Áp dụng đến | `create_at` của dòng kế tiếp cùng trạm; dòng `is_activate = 1` → badge **Đang áp dụng** (cả dòng tô xanh) |
| Người sửa | `create_by` (tạm thời luôn `admin`) |

- **Thời gian áp dụng**: giá của một dòng được dùng cho các lần Tính trong khoảng [Áp dụng từ, Áp dụng đến). Giá có hiệu lực **ngay khi lưu**; chưa hỗ trợ đặt giá áp dụng từ một ngày trong tương lai (xem 11).
- Giá chuyển từ cột cũ `station.station_cost` khi nâng cấp DB và giá ban đầu do script ghi: Áp dụng từ = **ngày tạo trạm** (`station.create_at`, gần đúng, DATABASE.md 3.4).

### 5.5. Upload File — `/Import`

Một trang có 2 tab: **Capacity** và **BOM** (`/Import?type=capacity|bom` mở sẵn tab; đổi tab thì URL cập nhật theo). Mỗi tab có mô tả ngắn định dạng file, nút **Tải file mẫu (.xlsx)** (`GET /Import/Sample?type=...`; không có bản tải `.csv`) và ô chọn file `.xlsx` hoặc `.csv` (tối đa `Import:MaxFileSizeMB`, mặc định 5 MB) + nút **Kiểm tra file** (bị khóa sau khi bấm để tránh gửi 2 lần).

Luồng 2 bước:

```
[Chọn file] ──POST /Import/Preview──▶ [Trang Preview] ──POST /Import/Confirm──▶ [/Import + thông báo kết quả]
                                         │        └──POST /Import/Cancel──▶ [/Import] (bỏ file tạm)
                                         └── có lỗi: hiện bảng lỗi, không có nút Xác nhận
```

**Kiểm tra trước khi Preview** — có lỗi thì quay về `/Import?type=...` kèm thông báo lỗi, không mở trang Preview:

| Trường hợp | Thông báo |
|---|---|
| `type` không phải `capacity` / `bom` | "Loại file import không hợp lệ." |
| Chưa chọn file / file 0 byte | "Vui lòng chọn file .csv hoặc .xlsx có dữ liệu." |
| Đuôi file khác `.csv` / `.xlsx` | "Chỉ chấp nhận file .csv hoặc .xlsx (Excel)." |
| File `.xlsx` hỏng / không phải Excel | "Không đọc được file Excel: file hỏng hoặc không phải định dạng .xlsx." |
| File lớn hơn giới hạn | "File vượt quá N MB." — kiểm tra 3 lớp: JavaScript trước khi gửi; filter chặn request quá lớn trước bước antiforgery (vẫn quay về trang Upload, không ra trang lỗi 400/413); server kiểm tra kích thước file |

1. **Preview** (`POST /Import/Preview`, form có `type` và `file`):
   - Lưu file tạm `{Import:TempFolder}/{guid}.csv` hoặc `.xlsx` (giữ phần mở rộng để biết cách đọc), dọn các file tạm quá 1 giờ, chạy import ở chế độ **dryRun** (không ghi DB).
   - Trang kiểm tra **không hiện thông tin bảng database** (không có số liệu tạo / cập nhật / xóa theo bảng, không có tên bảng); bảng Xử lý item bên dưới tính theo item và dùng tên cột của file.
   - **Có lỗi** → thông báo đỏ "File không hợp lệ: X / N dòng dữ liệu không hợp lệ" (lỗi ở tiêu đề → "dòng tiêu đề (dòng 1) không hợp lệ", kèm danh sách lỗi tiêu đề dạng `cột: nội dung`). Chỉ có nút "Chọn file khác"; xóa file tạm.
   - **Không lỗi** → thông báo xanh "File hợp lệ: N dòng hợp lệ. Dữ liệu chưa được ghi cho đến khi bấm Xác nhận import".
   - **Bảng "Xử lý item"** (chỉ khi không lỗi, trên bảng nội dung file): mỗi mã item trong file một dòng, theo thứ tự trong file, so với **phiên bản mới nhất** của mã (6.6). Cột **Item**, **Xử lý** (badge: **Tạo mới** / **Cập nhật (chưa tính)** / **Bản mới** (mã đã tính → tạo bản mới) / **Không đổi**; không có cột phiên bản, không ghi số phiên bản), **Chi tiết** = các chỗ khác, ngăn bằng `; ` — vd. `dwg_no: "DWG-1" → "DWG-1B"; Metal002: bỏ (1.5 phút); Metal005: 2 → 3 phút; Metal006: thêm 0.25 phút`, `SKU-1: bom 2.5 → 3`, `SKU-2: thêm vật tư`, `SKU-2: weight (trống) → 0.5`; bản mới mà file không đổi gì so với bản trước → "Không thay đổi so với bản trước". Đầu bảng đếm theo cách xử lý ("Tạo mới: 2 · Không đổi: 1 · Bản mới: 1"); có bản mới → cảnh báo vàng nhắc upload file còn lại (6.6) — file capacity: "N item đã tính sẽ được tạo bản mới, chỉ gồm công đoạn theo file này (không lấy vật tư của bản cũ). Upload tiếp file BOM cho các item này rồi mới tính được. Bản cũ và kết quả đã tính giữ nguyên."; file BOM: tương tự, "chỉ gồm vật tư … (không lấy công đoạn của bản cũ). Upload tiếp file capacity …". Khung cuộn như bảng nội dung file.
   - **Bảng "Nội dung file"** (cả 2 trường hợp): xem trước file đúng theo cột của file, đọc bằng cùng `ImportService.ReadFileAsync` / cách đánh số dòng như bước kiểm tra (dòng 1 = tiêu đề, bỏ dòng trống).
     - Cột đầu: **Dòng**, trạng thái (✓ xanh = dòng hợp lệ, ✗ đỏ = dòng lỗi), **Lỗi** (chỉ khi có lỗi: các lỗi của dòng dạng `cột: nội dung`), rồi các cột của file.
     - Dòng lỗi nền đỏ; **ô sai** (cột ghi trong lỗi) đỏ đậm, rê chuột xem nội dung lỗi. Cột tiêu đề sai (vd. trạm không có) cũng tô đỏ.
     - Tiêu đề sai → dữ liệu chưa được kiểm tra, các dòng không có dấu ✓.
     - Công tắc **Chỉ hiện dòng lỗi**. Khung cuộn tối đa 65% chiều cao màn hình, header ghim trên cùng.
     - Hiện tối đa 500 dòng đầu + mọi dòng lỗi (`ImportPreviewViewModel.MaxPreviewRows`), có ghi chú khi bị cắt.
   - Hai nút khi không lỗi:
     - **Xác nhận import**: form ẩn `token`, `type`, `plan` (dấu SHA-256 của bảng Xử lý item: mã, cách xử lý, số phiên bản nội bộ — không hiện trên trang); nút bị khóa sau khi bấm.
     - **Hủy** (`POST /Import/Cancel`): xóa file tạm, quay về `/Import?type=...`.
2. **Confirm** (`POST /Import/Confirm`): mở file tạm theo `token` ở chế độ **độc quyền**; file tự bị xóa khi xử lý xong (thành công hay thất bại). Import thật kiểm tra lại toàn bộ file với dữ liệu hiện tại rồi ghi trong **một transaction**:
   - Thành công → về `/Import?type=...` kèm thông báo "Import Capacity / BOM thành công: N dòng hợp lệ." (không kèm số liệu theo bảng).
   - Dữ liệu đã thay đổi sau bước Preview làm file có lỗi (vd. trạm vừa bị tắt, item vừa bị xóa) → không ghi gì, báo "Import thất bại, không có dữ liệu nào được ghi." kèm tối đa 3 lỗi đầu và tổng số lỗi.
   - Cách xử lý item lúc ghi **khác bảng Xử lý item** đã xem (so `plan`; vd. item vừa được tính nên "Cập nhật" thành "Bản mới", vừa có bản mới từ lần upload khác; hoặc thiếu `plan`) → không ghi gì, báo "Dữ liệu đã thay đổi từ lúc kiểm tra file (cách xử lý item khác đi…), không có dữ liệu nào được ghi. Vui lòng upload lại để kiểm tra lại.".
   - Vi phạm UNIQUE do thao tác khác ghi đồng thời (vd. 2 lần upload cùng tạo một phiên bản mới) → rollback, báo "Dữ liệu vừa bị thay đổi bởi thao tác khác, không có dữ liệu nào được ghi...".

**File tạm**: `token` là guid 32 ký tự hex (giá trị khác bị từ chối). File có hiệu lực **1 giờ** và chỉ dùng được **một lần**: Confirm với token sai, quá 1 giờ, đã xác nhận hoặc đã hủy (kể cả bấm Xác nhận 2 lần / 2 request song song) → "File đã được xử lý hoặc đã hết hạn, vui lòng upload lại." File bị xóa ngay khi Preview có lỗi, bấm Hủy, hoặc sau Confirm; rời trang Preview bằng link "Quay lại" hay đóng trình duyệt thì file còn lại đến lần dọn tiếp theo (khi có lần upload sau).

**File mẫu** (`GET /Import/Sample?type=capacity|bom`): file `.xlsx` gồm tiêu đề + 1 dòng mẫu, lấy từ cấu hình `Import:Samples` trong `appsettings.json` (xem 6.5, mục 8); `type` khác hoặc chưa cấu hình → 404. Không có bản tải `.csv`; upload vẫn nhận cả `.xlsx` và `.csv`.

### 5.6. BOM — `/Bom`

Trang **Chi tiết BOM** (`GET /Bom?search=&page=&pageSize=&sortBy=&sortDir=`): mỗi dòng là **một bản ghi `material_item`**; `item` chỉ được JOIN vào để hiện ItemNo / DWGNo. Item có nhiều vật tư → nhiều dòng; item chưa có vật tư không hiện ở trang này. **Item đã tính** (đã có dòng trong `results_cost`) **không hiện nữa**: lọc bằng `NOT EXISTS` trên `results_cost.item_id` (unique index), không thêm cột cờ vào `item` (xem DATABASE.md 3.6). Xem lại kết quả ở **Lịch sử tính** (5.9). Muốn tính lại → upload lại **cả file capacity và BOM** có mã đó (kể cả không thay đổi) → hệ thống tạo **phiên bản mới** chưa tính, phiên bản đó hiện lại ở đây khi đã có vật tư (6.6). Mỗi mã có tối đa một phiên bản chưa tính nên trang này hiện tối đa một phiên bản mỗi mã.

| Cột | Dữ liệu | Ghi chú |
|---|---|---|
| (ô chọn) | | Checkbox chọn dòng để Tính, xem dưới |
| ItemNo | `item.Item_no` (chỉ mã, không ghi số phiên bản; mỗi mã tối đa 1 bản chưa tính, 6.6) | Link sang trang chi tiết Product (thêm / sửa vật tư ở đó) |
| DWGNo | `item.dwg_no` | |
| Material Item | `material_item.material_no` | |
| Material Name | `ProductName` của store `getPriceProduct`, khớp `SKU = material_no` | Không lưu trong DB, xem dưới |
| Khối lượng phôi | `material_item.weight` | Căn phải, bỏ số 0 thừa |
| BOM | `material_item.bom` | Căn phải, bỏ số 0 thừa |

- Bố cục kiểu DataTables, bảng có viền:
  - Trên bảng: **Hiển thị [N] dòng** (10 / 25 / 50 / 100, mặc định 10; đổi là tải lại ngay, về trang 1) và **Tìm kiếm:** theo ItemNo, DWGNo, Material Item (Enter để tìm; bấm dấu x trong ô khi đang lọc → bỏ lọc).
  - Dưới bảng: "Dòng x đến y trong tổng z dòng" và phân trang **Trước / 1 2 … / Sau** (vẫn hiện khi chỉ có 1 trang). Không có dòng nào → "Không có dữ liệu" (có tìm kiếm thì trong bảng ghi "Không tìm thấy dòng nào phù hợp.").
- Bấm tiêu đề cột để sắp xếp (xem 7.3). Mặc định theo thứ tự thêm item; vật tư của cùng item theo thứ tự thêm.

**Cột Material Name** (`BomService.FillMaterialNamesAsync`):

- Mỗi lần mở trang gọi store `QES.dbo.getPriceProduct` **một lần** (chỉ khi trang có dòng). Tên được điền cho các dòng của trang đang xem, sau khi lọc / sắp xếp / phân trang trong SQL.
- Khớp giống lúc Tính: `SKU = material_no`, bỏ khoảng trắng hai đầu, không phân biệt hoa thường.
- SKU có nhiều tên khác nhau (hiện chưa có) → ghi cả, ngăn bằng " / ".
- SKU không có trong store → chữ mờ "(không có trong bảng giá)" (bấm Tính item đó sẽ báo "chưa có giá"). SKU có mà tên trống → ô trống.
- Tên không có trong DB nên **không sắp xếp và không tìm kiếm** theo cột này.
- Không gọi được store → danh sách vẫn hiện, cột để trống, cảnh báo vàng "Không lấy được bảng giá (getPriceProduct): … Cột Material Name tạm để trống."

**Chọn dòng** (cột checkbox đầu bảng):

- **Chọn theo item**: tick 1 dòng thì mọi dòng cùng item (trên trang) được tick theo; bỏ tick 1 dòng thì bỏ cả nhóm. Dòng đang chọn được tô nền.
- Ô **chọn tất cả** ở tiêu đề cột: chọn / bỏ chọn mọi dòng trên **trang hiện tại**; ở trạng thái lửng khi mới chọn một phần.
- **Không giữ lựa chọn**: chuyển trang, đổi số dòng, sắp xếp, tìm kiếm hoặc quay lại trang (nút Back) → bỏ hết tick.
- Cạnh nút Tính hiện "Đã chọn X item (Y dòng)" / "Chưa chọn dòng nào" / "Không có dữ liệu để tính" (danh sách trống).

**Nút Tính** (đầu trang, bên phải tiêu đề; không có lựa chọn kèm theo — bấm là tính) — `POST /Bom/Calculate` gửi `itemIds` (Id các item đã tick, không trùng) và `returnUrl` = URL danh sách đang xem:

- Nút **bị khóa** khi danh sách không có dữ liệu (khóa sẵn từ server) hoặc chưa tick dòng nào (JS); server vẫn kiểm tra lại.
- Bấm Tính → **loading toàn màn hình** "Đang tính báo giá N item..." (chặn thao tác, nút bị khóa để không gửi 2 lần) cho đến khi sang trang kết quả / quay lại trang BOM kèm thông báo. Lớp loading dùng chung: `PageLoading.show(text)` / `hide()` trong `wwwroot/js/site.js` (tự ẩn khi quay lại trang bằng nút Back).
- Tối đa 100 item mỗi lần. Item không còn tồn tại hoặc chưa có vật tư (vd. bị xóa ở tab khác) → báo lỗi, **không ghi gì**.
- **Mỗi item (phiên bản) chỉ tính 1 lần, kết quả cố định** (không cập nhật, không xóa trên app; tính lại = phiên bản mới, 6.6). Item đã có kết quả (vd. tab cũ còn mở trang BOM) → báo "Item đã được tính trước đó: … (xem ở Lịch sử tính)", **không ghi gì**. Các thông báo chỉ ghi mã item, không ghi số phiên bản.
- Mỗi item được **tính riêng** từ **toàn bộ** `material_item` của nó (kể cả vật tư không hiện trên trang đang xem). Chỉ **item đủ cả 3 chi phí** mới được thêm vào `results_cost` (một transaction, cùng `create_at` cho cả lượt, `create_by` = người dùng hiện tại — tạm thời luôn `admin`, hằng số `CurrentUser.Name` trong `Models/Common.cs`). Item thiếu một chi phí (các trường hợp để trống bên dưới) → **không lưu**, vẫn ở trang BOM để tính lại sau khi bổ sung giá / thời gian; lý do hiện trong thông báo. Không item nào đủ → báo lỗi, ở lại trang BOM.
- **Chi phí NVL** (`material_cost`) = Σ trên các vật tư của item: `Price × bom`, làm tròn tổng đến hàng đơn vị (xem quy tắc làm tròn bên dưới). `Price` lấy từ store **`QES.dbo.getPriceProduct`** (không tham số; báo giá đã duyệt, `PriorityOrder = 1`, đọc từ `P2P`), khớp `SKU = material_no` (bỏ khoảng trắng hai đầu, không phân biệt hoa thường). Store được gọi **một lần** cho mỗi lần bấm Tính.
  - Item có vật tư **thiếu BOM**, **chưa có giá**, **giá không phải VND** (chưa quy đổi) hoặc **SKU có nhiều giá khác nhau** → Chi phí NVL của item đó trống → item không được lưu, các item khác vẫn tính; thông báo liệt kê item và lý do.
  - Không gọi được store (lỗi kết nối, store không tồn tại) → báo lỗi, **không ghi gì**.
- **Chi phí nhân công** (`labor_cost`) = tổng thời gian công đoạn của item (Σ `wo_config.time`, phút — bằng cột Total trên trang kết quả) × **giá nhân công** (VND/phút, `system_config.labor_rate` có hiệu lực lúc bấm Tính — ban đầu 1,916, sửa ở trang Cấu hình 5.10), làm tròn đến hàng đơn vị. Item chưa có thời gian công đoạn → để trống kèm cảnh báo.
- **Chi phí công đoạn** (`process_cost`) = Σ trên các trạm của item: `wo_config.time` (phút) × **giá công đoạn hiện hành** của trạm (dòng `station_cost_history` có `is_activate = 1`, VND / phút, đủ số lẻ), làm tròn tổng đến hàng đơn vị. Trạm có `time > 0` mà chưa có giá (không có dòng `is_activate = 1`, vd. Metal021) → để trống kèm cảnh báo liệt kê trạm. Giá 0 vẫn tính (= 0). Item chưa có thời gian công đoạn → nhân công và công đoạn đều để trống.
- **Quy tắc làm tròn** 3 chi phí trên: làm tròn **tổng** đến hàng đơn vị VND như `ROUND(x, 0)` của Excel, `.5` làm tròn ra xa số 0 (74,920.62 → 74,921; 74,920.5 → 74,921). Làm tròn trước khi lưu `results_cost` (hàm `BomService.RoundVnd`).
- Thành công → thông báo "Đã tính và lưu N item." (có item không lưu được thì thêm "Chưa lưu (thiếu chi phí, vẫn ở trang BOM): …") và chuyển sang trang kết quả `GET /Bom/Result?itemIds=...` của các item đã lưu (Post / Redirect / Get). Lỗi → quay lại đúng URL đang xem kèm thông báo lỗi. `returnUrl` không phải URL nội bộ → về `/Bom`.
- Hai lần Tính cùng lúc cho cùng item (vi phạm UNIQUE) → rollback, báo "Item vừa được tính ở thao tác khác...".
- **Lưu dữ liệu lúc tính** (`results_cost.calc_data`, JSON, cùng dòng kết quả): cấu hình (giá nhân công, tỉ giá USD, % cộng thêm) tại thời điểm bấm Tính; **mọi trạm** với mã, tên, giá công đoạn hiện hành (đủ số lẻ, `null` = chưa có giá) và thời gian của item tại trạm (0 = không đi qua); các vật tư với SKU, BOM, đơn giá VND, thành tiền. Định dạng: DATABASE.md 3.6. Trang kết quả / Excel đọc lại từ đây (5.7).

### 5.7. Kết quả tính — `/Bom/Result?itemIds=...`

Hiện kết quả đã lưu của các item theo `itemIds` trên URL (thứ tự như khi gửi, tối đa 100) — mở ngay sau khi Tính hoặc từ Lịch sử tính (5.9); F5 chỉ đọc lại, không tính lại. Item chưa có `results_cost` bị bỏ qua; không còn item nào → về `/Bom` kèm lỗi "Không có kết quả tính cho các item đã chọn.".

Đầu trang: tiêu đề, số item, thời điểm tính (giờ Việt Nam; các item tính ở nhiều lần khác nhau → "tính từ … đến …"), người tính; nút **Lịch sử tính** và **Quay lại BOM**.

**Xuất Excel** (nút trên đầu trang) — `GET /Bom/Export?itemIds=…` tải file `bang_tinh_gia_tkl_yyyyMMdd_HHmmss.xlsx` (giờ Việt Nam) gồm đúng các item đang xem, cùng bố cục bảng (`BomService.ExportExcel`, thư viện ClosedXML):
- Mỗi **bảng giá** (xem "Nhiều bảng giá" bên dưới) một sheet "Bảng tính giá"; nhiều bảng giá → "Bảng tính giá (1)", "Bảng tính giá (2)"…, mỗi sheet đúng mẫu với giá của bảng giá đó.
- Dòng 1 tiêu đề; nhiều bảng giá → dòng 2 (chữ đỏ) "Khác bảng giá #n-1: …" (sheet đầu để trống); dòng 4–5 header 2 dòng như trên web; dữ liệu từ dòng 6.
- Số ghi dạng **số** (tính toán được trong Excel): tiền `#,##0`, giá trạm `#,##0.00`, % dạng `0.00%`; viền mỏng; cố định header + cột Item khi cuộn. Không tô màu.
- Không có item hợp lệ → về Lịch sử tính kèm lỗi.
- Sheet thứ 2 **"Tỉ giá"**: mỗi item × mỗi mức Lot một dòng, cột `Item` (mã item như cột Item của sheet đầu, không ghi số phiên bản) · `Item Name` (= DWG No của item, `item.dwg_no`; trống thì để trống) · `Lot` (1, 2, 5, 10, 20) · `VND` (đơn giá mức đó, như cột 1PCS–20PCS) · `USD` = ROUND(VND / **tỉ giá** × (1 + **% cộng thêm** / 100), 2) (ban đầu 26,266 và 5% = Excel `=ROUND(E/$H$1*1.05,2)`), định dạng kế toán `$`. Tỉ giá và % cộng thêm là giá trị **lúc tính** của từng item (`calc_data`); nhiều bảng giá → thêm 2 cột `Tỉ giá (VND/USD)`, `Cộng thêm khi quy đổi USD (%)` cho từng dòng. Có AutoFilter, cố định dòng header.

**2 tab trên trang kết quả** (giống 2 sheet của file Excel): **Bảng tính giá** (bảng ở trên) và **Giá bán kinh doanh** (sheet "Tỉ giá") — cùng cột Item / Item Name (DWG No) / Lot / VND / USD, ngay trên bảng có dòng "Tỉ giá: 1 USD = 26,266 VND", header dòng trên chỉ ghi "+5%" trên cột USD; mỗi item ngăn cách bằng viền đậm. Tab đang xem lưu trên URL (`#pane-rate`) nên F5 vẫn giữ tab. Công thức USD dùng chung `PricingConfig.UsdOf` cho web và Excel.

**Dữ liệu lúc tính:** cấu hình, giá công đoạn, thời gian từng trạm và danh sách cột trạm trên trang kết quả / Excel lấy từ `results_cost.calc_data` của từng item (chụp lúc bấm Tính, 5.6), **không** theo dữ liệu hiện tại: sau đó đổi giá công đoạn, đổi cấu hình, import lại năng lực (`wo_config`) hay thêm trạm thì kết quả đã tính vẫn xem lại / xuất Excel lại đúng như lúc tính. Item tính với giá / cấu hình / danh sách trạm khác nhau → tách bảng theo bảng giá (xem "Nhiều bảng giá" bên dưới). Kết quả tính trước khi có `calc_data` (NULL): dựng lại giá / cấu hình theo thời điểm `results_cost.create_at` (lịch sử giá 5.4, cấu hình 5.10), thời gian theo `wo_config` hiện tại, danh sách trạm = các trạm hiện có.

**Cấu hình lúc tính:** giá nhân công ("Đơn giá …/phút"), tỉ giá và "+…%" trên trang kết quả / Excel là giá trị lúc tính (xem trên), nên đổi cấu hình sau đó không làm đổi báo giá cũ.

**Giá công đoạn lúc tính:** giá trên header mỗi cột Metal (web và Excel) là giá của trạm lúc tính (`calc_data`, xem trên), 2 số lẻ, rê chuột thấy đủ số lẻ. Trạm chưa có giá lúc tính → trống, khớp với chi phí công đoạn để trống lúc tính.

**Nhiều bảng giá:** **bảng giá** của một item = cấu hình (giá nhân công, tỉ giá, % cộng thêm) + mã, tên, giá của mọi trạm trong `calc_data` (so theo giá trị; thời gian và vật tư không tính vì đã hiện trên từng dòng). Các item đang xem được tính với bảng giá khác nhau (vd. mở từ Lịch sử các item tính trước / sau một lần đổi giá) → tách thành **mỗi bảng giá một bảng riêng**, header ghi đúng giá của bảng giá đó (`BomService.GetResultAsync`, `BomPriceGroup`):
- Trên cùng tab có cảnh báo "N item được tính với M bảng giá khác nhau…". Mỗi bảng có tiêu đề "Bảng giá #n" và (từ bảng thứ 2) dòng đỏ "Khác bảng giá #n-1: …" liệt kê chỗ khác: cấu hình (vd. "Giá nhân công (VND/phút): 1,916 → 2,000"), giá trạm ("Metal005: 6,598.58 → 7,000.00"; hai giá giống nhau ở 2 số lẻ thì ghi đủ số lẻ), trạm mới, trạm không có, đổi tên trạm.
- Thứ tự bảng giá theo thời điểm tính sớm nhất; trong mỗi bảng giá, item theo thứ tự `itemIds`. Cột trạm của mỗi bảng = các trạm trong bảng giá đó (trạm thêm sau không hiện với item tính trước đó).
- Tab **Giá bán kinh doanh** tách giống vậy, mỗi bảng giá có dòng "Tỉ giá: 1 USD = …" và "+…%" riêng.
- Chỉ một bảng giá (thường gặp) → trang và Excel không có cảnh báo / tiêu đề bảng giá, giống như trước.

> 3 chi phí, giá trạm, cấu hình và thời gian từng trạm đều là dữ liệu **lúc tính** (cố định), nên cột Metal / Total luôn khớp với chi phí đã lưu (trừ kết quả cũ chưa có `calc_data`: thời gian lấy theo `wo_config` hiện tại). Bảng có viền, cuộn ngang, cột Item được ghim bên trái khi cuộn.

Header có **2 dòng** (theo mẫu Excel). Dòng trên: "Giá gốc" trên cột Giá gốc; % trên 5 cột đơn giá; "Đơn giá 1,916/phút" trên Chi phí nhân công (giá nhân công lúc tính, xem trên); giá công đoạn lúc tính (2 số lẻ, trống nếu chưa có giá, xem trên) trên mỗi cột Metal; còn lại để trống. Dòng dưới là tên cột:

| Cột | Dữ liệu |
|---|---|
| Item | `item.Item_no` (link sang chi tiết Product); chỉ mã, không ghi số phiên bản, cả trên web và Excel |
| Mã bản vẽ | `item.dwg_no` |
| Giá gốc — Đơn giá sản xuất tại ADV(VND) (1PCS) | ROUND(NVL + nhân công + công đoạn, -2) — làm tròn trăm đồng, giống Excel `=ROUND(SUM($K:$M),-2)`; phía trên tiêu đề ghi "Giá gốc". Thiếu một trong 3 chi phí → để trống |
| Đơn giá sản xuất tại ADV(VND) (1PCS), (2PCS), (5PCS), (10PCS), (20PCS) | **Làm tròn theo trăm đồng** như `ROUND(x, -2)` của Excel (271,350 → 271,400): mỗi cột = ROUND(Giá gốc đã làm tròn × %, -2), giống Excel `=ROUND($I$8*$F2718,-2)`. Vd. N36691302: tổng 176,153 → Giá gốc 176,200 → 1PCS 176,200 → 97,5% 171,800 → 95% 167,400. Mặc định 100% / 97,50% / 97,50% / 95,00% / 95,00%, % hiện phía trên tiêu đề cột. Tính khi hiển thị (không lưu). Số cột và % khai báo ở `BomResultViewModel.PriceTiers` |
| Chi phí NVL (VND) | `results_cost.material_cost` (Σ giá × BOM, xem 5.6) |
| Chi phí nhân công (VND) | `results_cost.labor_cost` (Total × giá nhân công lúc tính, xem 5.6) |
| Chi phí công đoạn (VND) | `results_cost.process_cost` (Σ time × giá công đoạn trạm, xem 5.6) |
| Phân loại | Để trống — công thức bổ sung sau |
| Metal002 … Metal024 | Mỗi trạm trong bảng `station` (sắp theo `station_code`, kể cả trạm đang ngưng) là một cột: `wo_config.time` (phút) của item tại trạm; không có cấu hình → `0` |
| Total | Σ `time` các trạm của item (phút) |

Chi phí hiển thị có dấu phẩy phân cách hàng nghìn (vd. `1,234,567.5`), NULL → để trống.

### 5.8. Price Product — `/PriceProducts`

Master data **chỉ xem**: mỗi lần mở trang gọi thẳng store **`QES.dbo.getPriceProduct`** (không tham số, ~640 dòng) rồi lọc / sắp xếp / phân trang trong bộ nhớ. Không có bảng riêng trong QES, không thêm / sửa / xóa.

- Cột: SKU, Tên sản phẩm, Giá, Đơn vị tiền, Thuế, Lot. SKU có **nhiều giá khác nhau** trong store → badge "nhiều giá" (trang BOM không tính Chi phí NVL cho vật tư này, xem 5.6).
- "Hiển thị N dòng" (10 / 25 / 50 / 100, mặc định 25), lọc **Đơn vị tiền** (Tất cả + các đơn vị có trong store — đổi là lọc ngay), **Tìm kiếm** theo SKU / tên sản phẩm (không phân biệt hoa thường). Kiểu phân trang như trang BOM.
- Sắp xếp được: SKU (mặc định), Tên sản phẩm, Giá, Đơn vị tiền, Thuế, Lot; thứ tự phụ SKU rồi Giá.
- Không gọi được store → trang vẫn mở, hiện thông báo lỗi (kèm lỗi SQL) và bảng trống.

### 5.9. Lịch sử tính — `/History`

Tra cứu các item **đã tính** (`results_cost` JOIN `item`), chỉ xem. Mỗi dòng một item (mỗi phiên bản chỉ tính 1 lần): cùng mã tính lại qua bản mới (6.6) → mỗi lần tính một dòng, cột Item chỉ ghi mã (không ghi số phiên bản; phân biệt bằng ngày tính).

- Cột: (ô chọn), Item, Mã bản vẽ, Giá gốc (ROUND(tổng 3 chi phí, -2), như trang kết quả), Chi phí NVL, Chi phí nhân công, Chi phí công đoạn, Ngày tính (giờ Việt Nam), Người tính, link **Xem** (mở `/Bom/Result?itemIds={id}`).
- "Hiển thị N dòng" (10 / 25 / 50 / 100, mặc định 25); **Ngày tính từ … đến …** (ô ngày, đổi là lọc ngay; tính theo ngày giờ Việt Nam, cả 2 đầu: `[từ 00:00, đến + 1 ngày 00:00)` đổi sang UTC); **Tìm kiếm** theo Item / Mã bản vẽ; nút **Bỏ lọc** khi đang lọc. Kiểu phân trang như trang BOM; trang vượt quá → về trang cuối.
- Sắp xếp được mọi cột (trừ ô chọn / Xem); sắp theo Item = theo mã (cùng mã: mới tính nằm trên). Mặc định **mới tính nằm trên** (`create_at` giảm dần); thứ tự phụ `create_at` giảm dần rồi Item.
- **Xem nhiều item**: tick dòng (ô chọn tất cả cho trang hiện tại, trạng thái lửng khi chọn một phần) → nút **Xem kết quả** mở `/Bom/Result?itemIds=…`, nút **Xuất Excel** tải file Excel các item đã chọn (`/Bom/Export`, xem 5.7). Chặn khi chưa chọn dòng nào hoặc quá 100 item. Không giữ lựa chọn khi chuyển trang / quay lại.
- Không có nút sửa / xóa / tính lại (kết quả cố định).

### 5.10. Cấu hình — `/SystemConfig`

Sửa 3 giá trị dùng khi tính giá (bảng `system_config`, xem `DATABASE.md`):

| Cấu hình (`config_key`) | Ban đầu | Dùng ở | Ràng buộc |
|---|---|---|---|
| Giá nhân công, VND/phút (`labor_rate`) | 1,916 | Nút Tính: Chi phí nhân công = Total × giá (5.6); header "Đơn giá …/phút" (5.7) | > 0 |
| Tỉ giá, VND/USD (`usd_rate`) | 26,266 | Cột USD tab / sheet "Tỉ giá", dòng "1 USD = … VND" (5.7) | > 0 |
| Cộng thêm khi quy đổi USD, % (`usd_markup`) | 5 | USD = ROUND(VND / tỉ giá × (1 + % / 100), 2); header "+…%" (5.7) | 0 – 100 |

- Form 3 ô số, bắt buộc; sai / trống → báo lỗi tiếng Việt dưới ô (cả phía trình duyệt lẫn server), không ghi gì. Lưu: chỉ ghi **giá trị có thay đổi** → "Đã cập nhật N giá trị, áp dụng cho các lần Tính từ bây giờ."; không đổi gì → "Không có thay đổi." (Post / Redirect / Get).
- **Không sửa / xóa dòng:** mỗi lần đổi thêm 1 dòng mới (cùng thời điểm, người sửa = người dùng hiện tại, tạm `admin`). Giá trị hiện hành = dòng mới nhất của mỗi key. Nút Tính dùng giá trị hiện hành và chép vào `results_cost.calc_data` (5.6), nên báo giá cũ xem lại / xuất Excel lại vẫn ra đúng số đã gửi (kết quả cũ chưa có `calc_data`: dòng mới nhất có `create_at` ≤ `results_cost.create_at`; tính trước khi có bảng → giá trị ban đầu).
- Bảng **Lịch sử thay đổi** bên dưới form: Thời điểm (giờ VN), Cấu hình, Giá trị, Người sửa — mới nhất trên cùng.
- Tỉ lệ đơn giá theo Lot (100 / 97.5 / 97.5 / 95 / 95 %) **chưa** đưa vào cấu hình, vẫn khai báo ở `BomResultViewModel.PriceTiers`.
- Chưa có đăng nhập nên ai mở được app cũng sửa được (như trang Stations).

### 5.11. Đa ngôn ngữ (Tiếng Việt / 日本語)

- **Nút đổi ngôn ngữ** trên header, ngay trước thông tin người dùng: biểu tượng `bi-translate` + tên ngôn ngữ đang dùng, bấm mở danh sách **Tiếng Việt / 日本語**. Chọn → `POST /Home/SetLanguage` (form: `code`, `returnUrl`) ghi cookie `.AspNetCore.Culture` (1 năm) rồi quay lại đúng trang đang xem, kể cả tab đang mở (`#pane-rate`). Mã khác vi / ja → bỏ qua.
- Mặc định (chưa có cookie): **tiếng Việt**. Chỉ đổi ngôn ngữ giao diện (`UICulture`); định dạng số luôn en-US (dấu chấm thập phân, dấu phẩy hàng nghìn), giờ hiển thị vẫn giờ Việt Nam.
- **Bản dịch**: `Resources/Lang/vi.json` và `Resources/Lang/ja.json` — JSON chuẩn (không comment), **key tiếng Anh**, gom theo nhóm (object lồng nhau), cùng bộ key ở cả 2 file:

  ```json
  { "Common": { "Save": "Lưu" }, "Bom": { "Calculated": "Đã tính và lưu {0} item." } }
  ```

  - Trong code: view `@L["Common.Save"]` (`L` inject sẵn ở `_ViewImports.cshtml`); controller `L[...]` (`AppController`); service inject `IStringLocalizer<SharedResource>`; DataAnnotations: `[Display(Name = "Field.ItemNo")]`, `ErrorMessage = "Validation.Required"` là key; JS nhận câu đã dịch qua `@Json.Serialize(...)` và `formatText(câu, a, b)` (`site.js`).
  - `{0}`, `{1}`... là giá trị chèn lúc chạy, phải giữ trong bản dịch. Không đặt HTML trong bản dịch.
  - Nhóm dùng chung: `Layout`, `Menu`, `Common`, `Pager`, `Field` (tên cột / tên trường), `Validation`, `Error`; còn lại theo trang: `Bom`, `Result`, `History`, `PriceProduct`, `Config`, `Import`, `Product`, `Material`, `WoConfig`, `Station`.
  - Thiếu key ở `ja.json` → hiện tiếng Việt; thiếu ở cả 2 → hiện chính key. Môi trường Development ghi log cảnh báo key thiếu và, lúc khởi động, các key có ở file này mà file kia không có. File sai cú pháp / key lặp → app dừng lúc khởi động, báo rõ file.
  - File chỉ đọc lúc khởi động: **sửa bản dịch xong phải khởi động lại app** (IIS: recycle Application Pool).
- Được dịch: chữ trên giao diện, thông báo (TempData), lỗi validation, lỗi nghiệp vụ / lỗi import, tiêu đề và tên sheet file Excel xuất ra (theo ngôn ngữ lúc bấm Xuất). **Không dịch**: dữ liệu trong DB (tên trạm, tên vật tư...), mã (Metal002, SKU), tên cột file import (`item_no`...), nội dung file mẫu, tên file Excel.

## 6. Quy tắc nghiệp vụ

### 6.1. Ràng buộc dữ liệu

| Bảng | Ràng buộc |
|---|---|
| `item` | `Item_no` bắt buộc, ≤ 50 ký tự; `revision` ≥ 1 (mặc định 1); cặp (`Item_no`, `revision`) **duy nhất** — mỗi phiên bản một dòng (6.6); `dwg_no` ≤ 50; `description` ≤ 255. Item **đã tính** (có `results_cost`) chỉ đọc: không sửa / xóa item, không thêm / sửa / xóa `wo_config`, `material_item` của nó |
| `material_item` | Item phải tồn tại; `material_no` bắt buộc, ≤ 50 ký tự; cặp (`Item_id`, `material_no`) **duy nhất**; `weight`, `bom` để trống được, hoặc là số ≥ 0, tối đa 6 chữ số thập phân, ≤ 999999999999.999999 |
| `results_cost` | Chỉ ghi qua nút Tính ở trang BOM; item phải tồn tại, có vật tư và đủ cả 3 chi phí; `item_id` **duy nhất** — mỗi item (phiên bản) chỉ tính 1 lần, không cập nhật / xóa (không có `update_at`); tính lại = phiên bản mới (6.6); `create_by` = người tính (tạm thời `admin`); `calc_data` = JSON dữ liệu lúc tính (5.6), ghi cùng lúc, không sửa |
| `system_config` | Chỉ ghi qua trang Cấu hình (5.10): thêm dòng, không sửa / xóa; `labor_rate`, `usd_rate` > 0; `usd_markup` 0 – 100 (%); giá trị làm tròn 6 chữ số thập phân |
| `station` | `station_code` bắt buộc, ≤ 50, **duy nhất**, không đổi sau khi tạo; `station_name` bắt buộc, ≤ 100; `description` ≤ 255 |
| `station_cost_history` | Chỉ ghi qua trang Stations (Thêm có giá, Sửa đổi giá — 5.4); trạm phải tồn tại; `station_cost` bắt buộc, 0 – 999999999999, tối đa 16 chữ số thập phân (lưu đủ, không làm tròn); mỗi trạm **tối đa 1 dòng `is_activate = 1`**; không sửa giá trị / thời điểm, không xóa — chỉ đổi `is_activate` 1 → 0 khi có giá mới; `create_by` = người sửa (tạm thời `admin`) |
| `wo_config` | Item và station phải tồn tại; `time` > 0 và ≤ 999999.9999 (phút, tối đa 4 chữ số thập phân); cặp (`item_id`, `station_id`) **duy nhất**; không thêm công đoạn mới vào trạm đang ngưng. Công đoạn sẵn có ở trạm đang ngưng vẫn sửa Time / xóa được và vẫn tính vào Số trạm / Tổng thời gian |

- Database **không có FOREIGN KEY**; các ràng buộc tham chiếu ở trên do Service kiểm tra.
- Giá trị vượt số chữ số thập phân cho phép bị **từ chối**, không tự làm tròn.
- So khớp mã (Item No, Station Code, Material No) **không phân biệt hoa / thường** khi kiểm tra trùng.
- Chuỗi nhập vào được `Trim()` trước khi lưu; chuỗi rỗng ở trường không bắt buộc → lưu NULL.
- `create_at` tự gán khi thêm, `update_at` tự gán khi sửa (đều theo **UTC**). Bản ghi chưa sửa lần nào có `update_at` trống. Riêng `results_cost` không có `update_at`. Giao diện hiển thị theo giờ Việt Nam (UTC+7), định dạng `dd/MM/yyyy HH:mm`.
- Số hiển thị dùng dấu chấm thập phân, bỏ số 0 thừa (`17.2`, `0.81624`). Giờ quy đổi (phút ÷ 60) được làm tròn 4 chữ số khi hiển thị (vd. 13.7 phút → `0.2283 h`).
- Server bind số theo culture cố định `en-US` (dấu chấm), không phụ thuộc ngôn ngữ trình duyệt. Lỗi kiểu số báo bằng tiếng Việt (vd. "Weight phải là số.").

### 6.2. Xóa

| Xóa | Hành vi |
|---|---|
| `item` | Xóa luôn các `material_item` của item (cùng transaction). Item đã tính hoặc còn `wo_config` → báo lỗi, không xóa. Xóa phiên bản mới nhất (chưa tính) → phiên bản trước lại là phiên bản mới nhất; lần upload sau so với phiên bản đó (6.6) |
| `material_item`, `wo_config` | Xóa trực tiếp (item chưa tính) |
| `station` | Không xóa trên giao diện; dùng Tạm dừng (`isactive` = 0) |
| `station_cost_history` | Không xóa (giữ toàn bộ lịch sử giá) |

### 6.3. Import file capacity → `item`, `wo_config`

File mẫu: nút Tải file mẫu ở trang Upload (cấu hình `Import:Samples:capacity`, xem 6.5).

```
no,name,item_no,dwg_no,total_h,classify,Metal002,Metal003,...,Metal024
```

- **Header** phải **đủ các cột**: `item_no`, `dwg_no` và cột của **mọi trạm đang hoạt động** (Metal002 … Metal024 theo danh sách công đoạn). Tên cột được bỏ khoảng trắng hai đầu, so khớp không phân biệt hoa / thường. Cột cố định: `no`, `name`, `item_no`, `dwg_no`, `total_h`, `classify` (chỉ `item_no`, `dwg_no` bắt buộc). Cột có tiêu đề rỗng bị bỏ qua. **Mọi cột còn lại là mã trạm** (`station_code`). Lỗi file (dòng 1): thiếu cột (`Thiếu cột "dwg_no".`, `Thiếu cột trạm: "Metal005", "Metal006".`), mã không có trong bảng `station`, cột trạm lặp lại. Cột của trạm đang ngưng không bắt buộc. Có lỗi header thì dừng, chưa kiểm tra các dòng dữ liệu.
- **Mỗi dòng phải đủ giá trị**: `item_no` bắt buộc, ≤ 50 ký tự, không trùng trong cùng file; `dwg_no` **bắt buộc**, ≤ 50. So với **phiên bản mới nhất** của `item_no` (6.6): chưa có mã → tạo item (R1); phiên bản mới nhất chưa tính → cập nhật tại chỗ `dwg_no` và công đoạn theo file; đã tính → tạo phiên bản mới chỉ có `dwg_no` và công đoạn theo file (`description` chép từ phiên bản trước); **không** lấy công đoạn (kể cả ở trạm không có cột trong file) và vật tư của phiên bản trước — vật tư phải upload file BOM.
- **Ô giao giữa item và trạm**:
  - **Trống tại trạm đang hoạt động → lỗi dòng** ("không được để trống."; item không qua trạm thì nhập `0`). Trống tại trạm đang ngưng được chấp nhận (= 0).
  - `0` → item **không đi qua** trạm → xóa `wo_config` nếu đang có (kể cả ở trạm đang ngưng).
  - `> 0` → tạo / cập nhật `wo_config` với `time` = **đúng giá trị ô** (phút, không làm tròn, tối đa 999999.9999 và 4 chữ số thập phân).
  - Âm, không phải số, vượt giới hạn trên → lỗi dòng.
  - `> 0` tại trạm đang ngưng → lỗi dòng, kể cả khi bằng đúng time đang lưu (muốn import phải bật lại trạm hoặc để 0 / trống).
- Đồng bộ công đoạn tại các trạm **có cột trong file** (đã gồm mọi trạm đang hoạt động); công đoạn của item tại trạm đang ngưng không có cột trong file được giữ nguyên (phiên bản mới: không có).
- `no`, `name`, `total_h`, `classify` không lưu. `total_h` (giờ) = Σ time ÷ 60.

### 6.4. Import file BOM → `material_item`

File mẫu: nút Tải file mẫu ở trang Upload (cấu hình `Import:Samples:bom`, xem 6.5).

```
item_no,dwg_no,qty,material_item,material_name,material_information,weight,bom
24665802,AE17256-A-H01,1,SPCC-1.0,Thép tấm,,17.2,0.81624
```

- Header phải **đủ các cột** `item_no`, `dwg_no`, `material_item`, `weight`, `bom` (thiếu → `Thiếu cột "weight".`, lỗi file, dừng ngay).
- **Mỗi dòng phải đủ 4 giá trị** (ô trống → lỗi "không được để trống"):
  - `item_no`: item phải **đã có** (từ import capacity); import BOM không tạo mã item mới (chỉ tạo phiên bản mới của item đã tính, xem dưới).
  - `dwg_no`: phải khớp với mã bản vẽ của **phiên bản mới nhất** của item.
  - `material_item` → `material_no` (≤ 50 ký tự).
  - `bom`: lưu đúng giá trị (số ≥ 0, ≤ 6 chữ số thập phân, ≤ 999999999999.999999).
- Giá trị `weight` **không bắt buộc** (cột vẫn phải có): ô trống → khối lượng phôi để trống (vd. vật tư phụ như tán, ốc). Ô có giá trị thì vẫn phải là số hợp lệ như `bom` (không phải số / âm / quá giới hạn → lỗi dòng).
- So khớp `item_no`, `dwg_no`, `material_item` không phân biệt hoa / thường, kể cả khi kiểm tra lặp. Vật tư chỉ khác hoa / thường so với dữ liệu đang có được coi là cùng vật tư: `material_no` được đổi theo file và tính là "cập nhật".
- Với mỗi item có trong file, so với **phiên bản mới nhất** (6.6):
  - Chưa tính → cập nhật tại chỗ: vật tư mới → tạo; đã có → cập nhật nếu khác; vật tư cũ **không còn trong file → xóa**.
  - Đã tính → tạo phiên bản mới chỉ có vật tư theo file (`dwg_no`, `description` như phiên bản trước — `dwg_no` trong file phải khớp); **không** lấy công đoạn của phiên bản trước — công đoạn phải upload file capacity.
- Cùng item mà `material_item` lặp lại → lỗi dòng. `qty`, `material_name`, `material_information` chưa lưu.

### 6.5. Quy tắc chung khi import

- File **`.xlsx` (Excel)** hoặc **`.csv`** — cùng cột, cùng quy tắc; đọc thành các dòng ô chữ bằng `ImportService.ReadFileAsync`, rồi phần import capacity / BOM và bảng xem trước dùng chung các dòng đó.
  - `.xlsx`: đọc **sheet đầu tiên**, từ A1 đến dòng / cột cuối có dữ liệu; dòng 1 = tiêu đề, **số dòng = số dòng Excel** (dòng trống giữa file vẫn giữ chỗ, bị bỏ qua khi kiểm tra). Số lấy theo **giá trị thật** của ô, không theo định dạng hiển thị (vd. ô hiện `1.50` → `1.5`; mã dạng số `36729401` → `"36729401"`), qua decimal 15 chữ số có nghĩa để bỏ sai số nhị phân (`=0.1+0.2` → `0.3`). Ô công thức lấy giá trị Excel đã tính; file không lưu sẵn kết quả thì tự tính, tính không được → giữ nguyên công thức để bị báo lỗi "không phải số" (không im lặng thành ô trống). Ô lỗi (`#NAME?`, `#DIV/0!`...) → báo lỗi "không phải số". Lưu ý: công thức ra nhiều số lẻ (vd. `=1/3`) bị báo vượt số chữ số thập phân cho phép → dùng `ROUND`.
  - `.csv`: UTF-8 (có / không BOM), dấu phẩy phân cách, số thập phân dùng dấu chấm. Ô có thể đặt trong ngoặc kép theo RFC 4180 (`""` để viết dấu ngoặc kép; cho phép dấu phẩy / xuống dòng trong ô).
- **File mẫu** tải về (`GET /Import/Sample?type=capacity|bom`, chỉ `.xlsx`; không có bản tải `.csv`): **dòng tiêu đề + 1 dòng mẫu**, lấy từ cấu hình `Import:Samples:capacity` / `Import:Samples:bom` trong `appsettings.json` (mục 8; `ImportService.BuildSample`), không đọc thư mục `docs/`. Cấu hình được đọc lại mỗi lần tải: sửa là áp dụng ngay, không cần build / khởi động lại. Tiêu đề in đậm, ghim dòng 1; cột mã / tên (`name`, `item_no`, `dwg_no`, `classify`, `material_*`) định dạng Text để Excel không đổi mã thành số, các cột còn lại ghi dạng số.
- Kiểm tra **toàn bộ file trước**; có **bất kỳ lỗi nào** → không ghi gì, hiện danh sách lỗi (số dòng tính cả header là dòng 1).
- **Cách viết thông báo lỗi**: mỗi lỗi gắn với cột (`ImportError.Column`), trang kiểm tra hiện dạng `cột: nội dung` nên nội dung **không lặp lại tên cột**, giá trị đặt trong **ngoặc kép**: `item_no: "N36691503" trùng với dòng 3.`, `Metal003: "abc" không phải số.`, `dwg_no: không được để trống.`. Các lỗi cùng nội dung trong một dòng được gom: `dwg_no, Metal005, Metal006: không được để trống.`. Lỗi không gắn với cột nào (thiếu cột, file rỗng) viết thành câu đầy đủ.
- Dòng mà mọi ô đều trống được bỏ qua (không tính là dòng dữ liệu, nhưng vẫn được đếm khi đánh số dòng).
- File không có nội dung → "File rỗng.". File chỉ có header (hoặc header + dòng trống) → "File không có dòng dữ liệu nào (chỉ có dòng tiêu đề)." ở dòng 1.
- Không lỗi → ghi tất cả trong **một transaction**.
- File là nguồn dữ liệu chuẩn cho các item có trong file; item không có trong file không bị ảnh hưởng.
- Trang kiểm tra liệt kê cách xử lý từng item (bảng **Xử lý item**, 5.5): Tạo mới / Cập nhật / Bản mới / Không đổi, kèm các chỗ thay đổi ("Cập nhật" chỉ khi giá trị thật sự thay đổi). Thông báo sau khi import chỉ ghi số dòng hợp lệ.

### 6.6. Phiên bản item

Một mã item (`Item_no`) có thể có **nhiều phiên bản** (`item.revision` = 1, 2, 3…). Mỗi phiên bản là **một dòng `item` riêng** (Id riêng) với công đoạn (`wo_config`), vật tư (`material_item`) và kết quả tính (`results_cost`) riêng. Mục đích: item đã tính mà cần tính lại (đổi năng lực, đổi BOM, hoặc chỉ để tính theo giá hiện tại) thì báo giá cũ vẫn giữ nguyên.

- **Đã tính = khóa**: phiên bản có dòng `results_cost` không hiện ở trang BOM nữa (5.6), chỉ xem ở Products (5.3), xem kết quả ở Lịch sử tính (5.9).
- **Muốn tính lại** → upload lại **cả 2 file** capacity và BOM có mã đó, **kể cả không thay đổi gì**, thứ tự tùy ý: file đầu tạo phiên bản mới chưa tính, file sau cập nhật tại chỗ phiên bản đó (vì chưa tính). Đủ công đoạn và vật tư thì Tính được.
- Upload so với **phiên bản mới nhất** của mã (`revision` lớn nhất):

| Phiên bản mới nhất | File so với phiên bản đó | Xử lý (bảng Xử lý item, 5.5) |
|---|---|---|
| Chưa có mã | — | **Tạo mới** R1 (chỉ import capacity; import BOM báo lỗi item không tồn tại) |
| Chưa tính | Có thay đổi | **Cập nhật (chưa tính)**: sửa tại chỗ, không tạo phiên bản |
| Chưa tính | Không đổi | **Không đổi**: không ghi gì |
| Đã tính | Có hoặc không thay đổi | **Bản mới**: tạo phiên bản R(n+1) (số chỉ dùng nội bộ); Rn và kết quả của nó giữ nguyên |

- Dữ liệu của phiên bản mới R(n+1): **chỉ có phần của file tạo ra nó, không lấy công đoạn / vật tư của Rn**:

| | Tạo bằng import capacity | Tạo bằng import BOM |
|---|---|---|
| `dwg_no` | Theo file | Như Rn (`dwg_no` trong file phải khớp) |
| `description` | Chép từ Rn | Chép từ Rn |
| `wo_config` | Theo file (`0` / trống → không có công đoạn; trạm không có cột trong file → không có) | **Không có** → upload file capacity |
| `material_item` | **Không có** → upload file BOM | Theo file |

- Phiên bản mới mới có một nửa dữ liệu thì chưa tính được: chỉ có công đoạn (chưa có vật tư) → chưa hiện ở trang BOM; chỉ có vật tư (chưa có công đoạn) → hiện ở trang BOM nhưng bấm Tính báo "chưa có thời gian công đoạn", không lưu (5.6).

- Mỗi mã có **tối đa một phiên bản chưa tính** và đó luôn là phiên bản mới nhất, nên trang BOM hiện tối đa một phiên bản mỗi mã.
- **Hiển thị**: **không hiện số phiên bản ở bất cứ đâu** — Products (danh sách, chi tiết, sửa), BOM (Chờ tính báo giá), kết quả + Excel, Lịch sử tính và thông báo chỉ ghi mã (`ABC-001`); bảng Xử lý item ở trang kiểm tra upload không có cột phiên bản, chỉ ghi **Bản mới**. `item.revision` chỉ dùng nội bộ (so với bản mới nhất, dấu `plan`, Item No chỉ đọc, thứ tự ở Products). Products liệt kê mọi phiên bản (bản đã tính có badge Đã tính); trang BOM chỉ có bản chưa tính (tối đa 1 bản mỗi mã); Lịch sử tính phân biệt các lần tính bằng ngày tính.
- **Item No** chỉ sửa được ở R1 (khi R1 chưa tính thì chưa có phiên bản nào khác); từ R2 giữ chung mã với các phiên bản trước.
- **Xóa** phiên bản mới nhất (chưa tính, 6.2) → phiên bản trước thành mới nhất; lần upload sau so với phiên bản đó (đã tính → lại tạo R(n+1), số phiên bản được dùng lại).
- **Xác nhận import**: cách xử lý từng item được chụp ở bước kiểm tra (`plan`, 5.5); lúc ghi phân loại lại, khác đi (vd. item vừa được tính ở tab khác) → không ghi gì, phải upload lại. Hai lần upload cùng tạo một phiên bản → UNIQUE (`Item_no`, `revision`) chặn, rollback.

## 7. Quy ước MVC

### 7.1. Route

Dùng route mặc định `{controller=Bom}/{action=Index}/{id?}` (`/` = trang BOM).

| Method | URL | Mục đích |
|---|---|---|
| GET | `/Items`, `/Stations` | Danh sách (query: `search`, `page`, `pageSize`, `sortBy`, `sortDir`; Stations thêm `isActive`) |
| GET | `/Items/Edit/{id}` | Form sửa item |
| POST | `/Items/Edit/{id}` | Lưu sửa item |
| POST | `/Items/Delete/{id}` | Xóa item (form: `returnUrl`) |
| GET | `/Items/Details/{id}` | Chi tiết item |
| POST | `/Items/AddWoConfig`, `/Items/EditWoConfig`, `/Items/DeleteWoConfig/{id}` | Công đoạn của item (xóa: `id` trên URL, `itemId` trong form) |
| POST | `/Items/AddMaterial`, `/Items/EditMaterial`, `/Items/DeleteMaterial/{id}` | Vật tư của item (xóa: `id` trên URL, `itemId` trong form) |
| POST | `/Stations/Create` | Thêm công đoạn (form: `StationCode`, `StationName`, `StationCost`, `returnUrl`) |
| POST | `/Stations/EditCost` | Sửa giá công đoạn (chỉ giá; mã, tên giữ nguyên), giá đổi → thêm 1 dòng lịch sử giá (form: `Id`, `StationCost`, `returnUrl`) |
| POST | `/Stations/SetActive` | Tạm dừng / kích hoạt lại (form: `id`, `active`, `returnUrl`) |
| GET | `/Import?type=capacity\|bom` | Trang Upload File, mở sẵn tab theo `type` (mặc định capacity) |
| GET | `/Import/Sample?type=capacity\|bom` | Tải file mẫu `.xlsx` (tiêu đề + 1 dòng mẫu, cấu hình `Import:Samples`) |
| POST | `/Import/Preview`, `/Import/Confirm` | Import 2 bước (Confirm form: `token`, `type`, `plan`) |
| POST | `/Import/Cancel` | Hủy sau bước Preview: xóa file tạm |
| GET | `/Bom` | Chi tiết BOM (query: `search`, `page`, `pageSize`, `sortBy`, `sortDir`) |
| POST | `/Bom/Calculate` | Nút Tính (form: `itemIds`, `returnUrl`): thêm `results_cost` cho item đủ chi phí (mỗi item 1 lần) rồi chuyển sang trang kết quả |
| GET | `/Bom/Result?itemIds=1&itemIds=2` | Trang kết quả tính của các item. Thêm `&from=history` (link từ Lịch sử tính) → sidebar vẫn sáng "Lịch sử tính", lỗi thì quay về Lịch sử |
| GET | `/Bom/Export?itemIds=1&itemIds=2` | Tải bảng kết quả ra Excel `bang_tinh_gia_tkl_yyyyMMdd_HHmmss.xlsx` |
| GET | `/PriceProducts` | Tra cứu bảng giá (query: `search`, `currency`, `page`, `pageSize`, `sortBy`, `sortDir`) |
| GET | `/History` | Lịch sử tính (query: `search`, `from`, `to` (yyyy-MM-dd, giờ VN), `page`, `pageSize`, `sortBy`, `sortDir`) |
| GET | `/SystemConfig` | Trang Cấu hình: giá trị hiện hành + lịch sử thay đổi |
| POST | `/SystemConfig` | Lưu cấu hình (form: `Form.LaborRate`, `Form.UsdRate`, `Form.UsdMarkupPercent`) — chỉ thêm dòng cho giá trị có đổi |
| POST | `/Home/SetLanguage` | Đổi ngôn ngữ (form: `code` = `vi` \| `ja`, `returnUrl`): ghi cookie rồi quay lại trang đang xem (5.11) |
| GET | `/Home/Error?code=` | Trang lỗi (cả 404) |

Các action POST của Stations, Delete của Items và Calculate của BOM nhận thêm `returnUrl` (xem 5.3, 5.4, 5.6).

### 7.2. Form & xử lý

- Mọi thao tác thay đổi dữ liệu dùng **POST** + `[ValidateAntiForgeryToken]` (tag helper `<form>` tự thêm token). POST thiếu token → 400.
- **Post / Redirect / Get**: lưu thành công → redirect + `TempData["Success"]`, tránh gửi lại form khi F5.
- Lỗi validation hoặc lỗi nghiệp vụ trên form Sửa item (trùng mã...) → `ModelState.AddModelError` và trả lại View cùng dữ liệu đã nhập.
- Lỗi khi xóa / thêm, sửa giá, tạm dừng công đoạn (modal trên Stations) / thao tác nhanh trên trang chi tiết / chọn file import / bấm Tính → `TempData["Error"]` rồi redirect.
- `returnUrl` chỉ được dùng khi là URL nội bộ (`Url.IsLocalUrl`), ngược lại về trang danh sách.
- `NotFoundException` khi mở trang (GET Details / Edit) hoặc khi lưu form Sửa → trang 404. Với Xóa, các thao tác trên Stations và trên trang chi tiết item: bản ghi không còn → `TempData["Error"]` rồi redirect (item không còn → về danh sách Products).
- Lỗi không lường trước → `/Home/Error` (môi trường Production), trang lỗi chi tiết (Development).

### 7.3. Phân trang, tìm kiếm, sắp xếp

- `page` mặc định 1 (giới hạn 1 – 1.000.000); `pageSize` mặc định 20, trang BOM mặc định 10, Stations và Price Product mặc định 25 (giới hạn 1 – 100, chỉ ghi lên URL khi khác mặc định của trang). `page` lớn hơn số trang (vd. vừa xóa dòng cuối của trang cuối) → hiển thị trang cuối.
- `sortDir` = `desc` → giảm dần, giá trị khác → tăng dần. Không có hoặc sai `sortBy` → sắp theo Id tăng dần (thứ tự tạo).
- Bấm tiêu đề cột: lần đầu tăng dần, bấm lại cột đang tăng dần → giảm dần; luôn về trang 1. Cột sắp xếp được:
  - Products: Item No, Dwg No, Số trạm, Tổng thời gian, Số vật tư.
  - Stations: Station Code, Station Name, Giá công đoạn, Áp dụng từ, Ngày tạo.
  - BOM: ItemNo, DWGNo, Material Item, Khối lượng phôi, BOM (ô trống đứng đầu khi tăng dần). Giá trị trùng nhau → sắp tiếp theo item rồi vật tư (thứ tự thêm) để phân trang ổn định.
- Form tìm kiếm / lọc dùng `GET` để URL giữ nguyên bộ lọc (có thể bookmark / F5); gửi form về trang 1, giữ sắp xếp và `pageSize`.
- Link phân trang và tiêu đề cột giữ lại các tham số đang dùng.

## 8. Cấu hình

`appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=QES;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "Import": {
    "MaxFileSizeMB": 5,
    "TempFolder": "App_Data/uploads",
    "Samples": {
      "capacity": [
        { "Column": "no",       "Sample": "3905" },
        { "Column": "item_no",  "Sample": "36729401" },
        { "Column": "Metal002", "Sample": "0.5" }
      ],
      "bom": [
        { "Column": "item_no",  "Sample": "36729401" },
        { "Column": "bom",      "Sample": "0.02438" }
      ]
    }
  },
  "Logging": { "LogLevel": { "Default": "Information", "Microsoft.AspNetCore": "Warning" } },
  "AllowedHosts": "*"
}
```

- `Import:MaxFileSizeMB`: thiếu hoặc ≤ 0 → 5. `Import:TempFolder`: tính từ thư mục gốc ứng dụng; thiếu → `App_Data/uploads`.
- `Import:Samples:capacity`, `Import:Samples:bom`: file mẫu tải ở trang Upload (6.5) — danh sách cột **theo thứ tự cột của file**, mỗi cột `Column` (tên ở dòng tiêu đề) + `Sample` (giá trị ở dòng mẫu; ví dụ trên rút gọn, bản đầy đủ: capacity 29 cột `no` … `Metal024`, BOM 8 cột). Đọc lại mỗi lần tải nên sửa là áp dụng ngay. Thiếu cấu hình một loại → nút tải loại đó trả 404. Thêm / tạm dừng trạm thì sửa danh sách cột capacity cho khớp (import bắt buộc có cột của mọi trạm đang hoạt động, 6.3).
- `appsettings.Development.json` ghi đè connection string cho máy local (`localhost\SQLEXPRESS`).

`Program.cs` (rút gọn):

```csharp
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
// Mỗi màn hình một service, class cụ thể (không interface)
builder.Services.AddScoped<BomService>();   // + History, Import, Item, PriceProduct, Station, SystemConfig
// Đa ngôn ngữ: bản dịch Resources/Lang/{vi,ja}.json (Helpers/Localization.cs), xem 5.11
builder.Services.AddSingleton<IStringLocalizerFactory, JsonStringLocalizerFactory>();
builder.Services.AddLocalization();
builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All)); // chữ Việt / Nhật ra chữ thật, không thành &#x...;
builder.Services.AddControllersWithViews()
    .AddDataAnnotationsLocalization(/* Display.Name, ErrorMessage là key bản dịch */);
// Thông báo lỗi binding (giá trị không phải số...) theo ngôn ngữ đang chọn: MvcOptions.ModelBindingMessageProvider

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");
// Culture (số) cố định en-US: số thập phân dùng dấu chấm khi binding form và khi hiển thị.
// UICulture = vi (mặc định) / ja, đọc từ cookie .AspNetCore.Culture (CookieRequestCultureProvider)
app.UseRequestLocalization(/* DefaultRequestCulture = en-US / vi, SupportedUICultures = vi, ja */);
app.UseStaticFiles();
app.UseRouting();
app.MapControllerRoute("default", "{controller=Bom}/{action=Index}/{id?}");
app.Run();
```

## 9. Database

- **Migration duy nhất**: [`database/QES_create_tables.sql`](../database/QES_create_tables.sql) — tạo bảng, ràng buộc và dữ liệu ban đầu (23 trạm, giá ban đầu của trạm trong `station_cost_history`, 3 giá trị cấu hình). Viết kiểu `IF NOT EXISTS` nên **chạy lại nhiều lần an toàn**, dùng cho cả DB mới lẫn DB đang chạy.
- **Không dùng EF Core Migrations** (không có thư mục `Migrations`, không cài `dotnet-ef`); app **không** tự tạo / sửa bảng lúc khởi động.
- **Đổi cấu trúc bảng**: ghi thêm vào cuối script (vẫn kiểu `IF NOT EXISTS` / `IF COL_LENGTH(...) IS NULL`), sửa entity trong `Models/Entities.cs` và `Data/AppDbContext.cs` cho khớp, rồi chạy script trên DB **trước** khi chép code mới.
- **Chạy script trước khi deploy bản có trang Cấu hình**: trang kết quả, Xuất Excel, nút Tính và trang Cấu hình đều đọc bảng `system_config` (thiếu bảng → lỗi; thiếu key → báo "Chưa có cấu hình …").
- **Chạy script khi deploy bản có Lịch sử giá**: script chép giá từ cột cũ `station.station_cost` sang `station_cost_history` rồi **xóa cột cũ**, nên bản code cũ (còn đọc `station.station_cost`) lỗi ngay sau khi chạy script. Thứ tự: dừng app → backup DB → chạy script → chép code mới → bật lại app.
- Store `dbo.getPriceProduct` (đọc bảng giá P2P) nằm ngoài script, app chỉ gọi `EXEC dbo.getPriceProduct`.

## 10. Chạy & triển khai

```bash
dotnet run
# mở http://localhost:5221
```

Triển khai IIS:

1. Cài **ASP.NET Core 8.0 Hosting Bundle**.
2. Chạy `database/QES_create_tables.sql` trên DB đích (mục 9) **trước** khi chép code mới.
3. `dotnet publish -c Release -o ./publish`. File mẫu nằm trong `appsettings.json` (`Import:Samples`, mục 8): server giữ `appsettings.json` riêng (không chép đè khi deploy) thì phải thêm mục này vào file đó.
4. Tạo site trên IIS trỏ tới `publish`, Application Pool **No Managed Code**.
5. Connection string qua `appsettings.Production.json` hoặc biến môi trường `ConnectionStrings__DefaultConnection`.
6. Cấp quyền tài khoản Application Pool: truy cập SQL Server và **ghi** vào thư mục `App_Data/uploads`.
7. Server cần truy cập được `cdn.jsdelivr.net` để hiển thị icon, hoặc chép Bootstrap Icons vào `wwwroot/lib` (xem mục 2).

## 11. Ngoài phạm vi / Hướng phát triển

- Màn hình QuoteEstimate (tính giá thành từ thời gian công đoạn và vật tư).
- Công thức cột Phân loại trên trang kết quả tính BOM.
- Đăng nhập & phân quyền (Windows Authentication hoặc tài khoản riêng). Khi có: thay hằng số `CurrentUser.Name` (`Models/Common.cs`) bằng người đăng nhập để `results_cost.create_by`, `system_config.create_by`, `station_cost_history.create_by` lấy đúng người.
- Hiện chi tiết vật tư lúc tính (`calc_data.materials`: SKU, BOM, đơn giá, thành tiền) trên trang kết quả nếu cần — hiện chỉ lưu, chưa hiển thị.
- Đặt giá công đoạn áp dụng từ một ngày trong tương lai (hiện giá mới áp dụng ngay khi lưu): cần thêm cột ngày áp dụng, và "giá hiện hành" không còn đơn giản là dòng `is_activate = 1`.
- Khi cần nhiều trạng thái cho kết quả (đang duyệt / đã báo giá...): thêm cột `status` vào `results_cost` (hoặc bảng báo giá), không đặt cờ vào `item`.
- Tìm kiếm `LIKE '%x%'` ở BOM / Lịch sử không dùng được index; dữ liệu rất lớn mà chậm thì chuyển sang tìm theo tiền tố hoặc Full-Text Search.
- Lưu thêm `qty`, `material_name`, `material_information` từ file BOM (cột Material Name trên trang BOM hiện lấy từ store giá, xem 5.6).
- Xuất Excel danh sách Products / Stations.
- Lịch sử import (ai import, lúc nào, kết quả).
- Đưa Bootstrap Icons vào `wwwroot/lib` để chạy được không cần Internet.
