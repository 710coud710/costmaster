# QES – Specification (ASP.NET Core MVC)

## 1. Tổng quan

**QES (Quote Estimation System)** là ứng dụng web **ASP.NET Core MVC**: server render HTML (Razor Views), người dùng thao tác trực tiếp trên trình duyệt — xem, thêm, sửa, xóa dữ liệu và import file CSV. Không còn tách riêng Web API + frontend.

Dữ liệu quản lý (chi tiết bảng xem [`DATABASE.md`](./DATABASE.md)):

| Màn hình | Bảng | Mô tả |
|---|---|---|
| Products | `item` | Sản phẩm / chi tiết (mã hàng, số bản vẽ) |
| Products → chi tiết | `material_item` | Vật tư cấu thành item (BOM) |
| Products → chi tiết | `wo_config` | Thời gian gia công (phút) của item tại từng trạm |
| Stations | `station` | Danh mục trạm sản xuất |
| Upload File | `item`, `wo_config`, `material_item` | Import file capacity và file BOM |

Phạm vi phiên bản hiện tại:

- CRUD 4 bảng qua giao diện web.
- Import CSV có bước **xem trước** (preview) trước khi ghi.
- Danh sách có phân trang, tìm kiếm, sắp xếp.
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
Microsoft.EntityFrameworkCore.Design         8.*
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
│  Views (Razor .cshtml)   │  Render HTML theo ViewModel
├──────────────────────────┤
│  Services                │  Nghiệp vụ, kiểm tra ràng buộc, import CSV
├──────────────────────────┤
│  Data (AppDbContext)     │  EF Core → SQL Server
└──────────────────────────┘
```

- **Controller** không dùng `AppDbContext` trực tiếp, chỉ gọi Service. Mọi controller kế thừa `AppController` (`Success()` / `Error()` ghi thông báo vào `TempData`).
- **View** chỉ nhận **ViewModel**, không nhận Entity. Service nhận / trả **DTO** (`DTOs/`); controller chuyển giữa ViewModel và DTO.
- Service báo lỗi nghiệp vụ bằng exception (`NotFoundException`, `ConflictException`, `BadRequestException`); controller bắt và chuyển thành lỗi trên form hoặc thông báo (xem mục 7).
- Riêng import: Service **không ném exception** mà trả danh sách lỗi trong kết quả; `ImportController` bắt thêm `DbUpdateException` khi Confirm (ghi đồng thời).

## 4. Cấu trúc thư mục

```
costmaster/
├── Controllers/
│   ├── AppController.cs             # Controller cơ sở: Success() / Error() ghi TempData
│   ├── HomeController.cs            # Dashboard, Error (cả 404)
│   ├── ItemsController.cs           # Products + vật tư + công đoạn của item
│   ├── StationsController.cs
│   └── ImportController.cs          # Upload File (capacity, BOM)
├── Views/
│   ├── _ViewImports.cshtml
│   ├── _ViewStart.cshtml
│   ├── Shared/
│   │   ├── _Layout.cshtml           # Header + sidebar + footer (từ QES)
│   │   ├── _Layout.cshtml.css       # CSS riêng của layout (bundle ~/costmaster.styles.css)
│   │   ├── _Alerts.cshtml           # Hiển thị TempData success / error
│   │   ├── _Pager.cshtml            # Phân trang dùng chung
│   │   ├── _ValidationScriptsPartial.cshtml
│   │   └── Error.cshtml
│   ├── Home/Index.cshtml            # Dashboard
│   ├── Items/        Index, Create, Edit, Details, _Form
│   ├── Stations/     Index, Create, Edit, _Form
│   └── Import/       Index, Preview
├── ViewModels/                       # Model cho View: form, danh sách, preview import, dashboard, ListState (phân trang / sắp xếp)
├── DTOs/                             # Dữ liệu vào / ra của Services: Common (QueryParams, PagedResult), Items, MaterialItems, Stations, WoConfigs, Import
├── Services/                         # Item, MaterialItem, Station, WoConfig, CapacityImport, BomImport, CsvParser, Dashboard; Interfaces/ (I*Service)
├── Helpers/                          # Fmt (giờ Việt Nam, định dạng số), HtmlHelpers (SortHeader, ActiveIf), ImportFileStore (file tạm import)
├── Data/AppDbContext.cs
├── Entities/
├── Exceptions/
├── Models/ErrorViewModel.cs
├── wwwroot/                          # css/site.css, js/site.js, lib/ (bootstrap, jquery, jquery-validation)
├── database/QES_create_tables.sql    # Tạo bảng + dữ liệu trạm ban đầu
├── docs/                             # File CSV mẫu: capacity.csv, bom.csv (được copy khi publish)
└── Program.cs
```

## 5. Giao diện

### 5.1. Layout chung

Lấy từ project mẫu QES (`Views/Shared/_Layout.cshtml`, `wwwroot/css/site.css`):

- **Header** cố định: nút thu gọn sidebar, logo "Q QES", thông tin người dùng (tĩnh), nút Logout (tĩnh).
- **Sidebar** nền xanh đậm `#172b4d`, thu gọn còn icon trên desktop, trượt ẩn trên mobile (≤ 768px).
- **Footer**: "©2026 Innovation - Adtec Plasma Technology Vietnam".
- Link đang mở được đánh dấu `active` theo controller hiện tại.

Menu sidebar:

| Nhóm | Mục | Icon | Đường dẫn |
|---|---|---|---|
| MAIN MENU | Dashboard | `bi-house-door` | `/` |
| MAIN MENU | Upload File | `bi-cloud-upload` | `/Import` |
| MAIN MENU | QuoteEstimate | `bi-file-earmark-text` | `#` (chưa làm, hiển thị mờ) |
| MASTER DATA | Products | `bi-box-seam` | `/Items` |
| MASTER DATA | Stations | `bi-diagram-3` | `/Stations` |

Thành phần dùng chung:

- **Thông báo**: sau khi thêm / sửa / xóa / import thành công hoặc thất bại, hiển thị alert Bootstrap ở đầu trang (dùng `TempData["Success"]`, `TempData["Error"]`).
- **Xác nhận xóa**: nút Xóa nằm trong `<form method="post">`, có `confirm()` trước khi gửi.
- **Bảng danh sách**: `table table-hover`, ô tìm kiếm + nút Tìm phía trên, phân trang phía dưới ("Hiển thị x–y / tổng"). Bấm tiêu đề cột để sắp xếp (các cột sắp xếp được xem 7.3).
- **Ô nhập số** (Time, Weight, BOM): `type="number"`, dùng dấu chấm thập phân, có placeholder ví dụ (`vd. 17.2`). Gõ hoặc dán dấu phẩy sẽ tự đổi thành dấu chấm (`wwwroot/js/site.js`) để trình duyệt không hiểu `17,2` thành `172`.

### 5.2. Dashboard — `/`

- Thẻ thống kê: số Products, số Stations (đang hoạt động / tổng), số cấu hình công đoạn, số vật tư. Bấm thẻ Products / Stations để mở danh sách tương ứng.
- Lối tắt: Upload File, danh sách Products, Thêm Product, danh sách Stations.
- Khối **Cần bổ sung dữ liệu**: số Products chưa có công đoạn, số Products chưa có vật tư (badge vàng nếu > 0, xanh nếu = 0), số Stations đang ngưng hoạt động.

### 5.3. Products — `/Items`

**Danh sách** (`GET /Items?search=&page=&sortBy=&sortDir=`)

| Cột | Ghi chú |
|---|---|
| Item No | Link sang trang chi tiết |
| Dwg No | |
| Description | |
| Số trạm | Số `wo_config` của item |
| Tổng thời gian | Σ `time` (phút) và quy đổi giờ, vd. `13.7 phút · 0.2283 h` |
| Số vật tư | Số `material_item` |
| Thao tác | Sửa, Xóa |

- Tìm theo Item No, Dwg No, Description. 20 dòng / trang.
- Nút **Thêm Product**.

**Thêm / Sửa** (`/Items/Create`, `/Items/Edit/{id}`): form `Item No` (bắt buộc, ≤ 50, không trùng — lỗi trùng hiện ngay dưới ô), `Dwg No` (≤ 50), `Description` (≤ 255). Lưu thành công → chuyển tới **trang chi tiết** của product kèm thông báo. Nút Hủy / Quay lại: trang Thêm → danh sách; trang Sửa → trang chi tiết.

**Chi tiết** (`/Items/Details/{id}`): đầu trang có nút Sửa / Xóa / Quay lại; thông tin item (Item No, Dwg No, Description, Tạo lúc, Cập nhật lúc) và tóm tắt Số trạm / Tổng thời gian / Số vật tư. Hai khu vực:

1. **Công đoạn (wo_config)** — bảng các trạm item đi qua: Station Code, Station Name, Time (phút), thao tác Sửa / Xóa. Công đoạn ở trạm đang ngưng vẫn hiển thị (chữ mờ + badge "Ngưng"). Dòng cuối là tổng thời gian (phút và giờ). Form thêm nhanh ngay dưới bảng: chọn trạm (chỉ trạm đang hoạt động và item chưa có), nhập Time. Hết trạm để thêm → thay form bằng dòng thông báo.
2. **Vật tư (material_item)** — bảng: Material No, Weight, BOM, thao tác Sửa / Xóa. Form thêm nhanh: Material No, Weight, BOM.

Sửa một dòng bằng **modal Bootstrap**:

- Công đoạn: chỉ sửa **Time** (trạm hiển thị chỉ đọc; muốn đổi trạm thì xóa rồi thêm lại). Vẫn sửa / xóa được công đoạn ở trạm đang ngưng.
- Vật tư: sửa Material No, Weight, BOM.

Các thao tác trên trang chi tiết (thêm nhanh, sửa bằng modal, xóa công đoạn / vật tư) luôn quay về **đầu trang** `Details/{id}` kèm thông báo:

- Lỗi (trùng trạm / vật tư, quá số chữ số thập phân, trạm vừa bị ngưng, dữ liệu không hợp lệ...) được gộp thành một thông báo lỗi; dữ liệu vừa nhập không được giữ lại.
- Item không còn tồn tại (vd. bị xóa ở tab khác) → về danh sách Products kèm thông báo lỗi.
- Bản ghi công đoạn / vật tư không thuộc item đang xem → báo lỗi, không thay đổi gì.

**Xóa item** (`POST /Items/Delete/{id}`): nút Xóa có ở danh sách và ở đầu trang chi tiết, form gửi kèm `returnUrl`. Tự xóa vật tư của item trong cùng một transaction; nếu item còn công đoạn → báo lỗi, không xóa. Sau khi xử lý:

- Xóa từ danh sách → quay lại đúng URL danh sách đang xem (giữ tìm kiếm / sắp xếp / trang).
- Xóa từ trang chi tiết → về danh sách Products nếu đã xóa (hoặc item không còn); ở lại trang chi tiết nếu bị chặn.
- `returnUrl` không phải URL nội bộ → về `/Items`.

### 5.4. Stations — `/Stations`

- **Danh sách**: Station Code, Station Name, Description, Trạng thái (badge Hoạt động / Ngưng), Số item (số công đoạn dùng trạm), Ngày tạo (giờ Việt Nam), thao tác Sửa / Bật-Tắt / Xóa. Lọc theo trạng thái (Tất cả / Hoạt động / Ngưng — đổi lựa chọn là lọc ngay), tìm theo mã / tên / mô tả.
- **Thêm / Sửa**: `Station Code` (bắt buộc, ≤ 50, không trùng — lỗi trùng hiện dưới ô), `Station Name` (bắt buộc, ≤ 100), `Description` (≤ 255, để trống → lưu NULL), `Hoạt động` (checkbox, mặc định bật).
- **Bật / Tắt** (`POST /Stations/ToggleActive/{id}`): đổi `isactive`.
- **Xóa** (`POST /Stations/Delete/{id}`): nếu trạm còn công đoạn → báo lỗi, gợi ý dùng Tắt thay vì xóa.
- **Giữ trạng thái danh sách**: các nút Thêm / Sửa / Bật-Tắt / Xóa gửi kèm `returnUrl` = URL danh sách đang xem (tìm kiếm, trạng thái, sắp xếp, trang). Sau khi lưu, bật-tắt hoặc xóa (thành công hay báo lỗi), và khi bấm Hủy / Danh sách trên form → quay lại đúng URL đó. `returnUrl` không phải URL nội bộ → về `/Stations`.

### 5.5. Upload File — `/Import`

Một trang có 2 tab: **Capacity** và **BOM** (`/Import?type=capacity|bom` mở sẵn tab; đổi tab thì URL cập nhật theo). Mỗi tab có mô tả ngắn định dạng file, nút **Tải file mẫu** (`GET /Import/Sample?type=...`) và ô chọn file `.csv` (tối đa `Import:MaxFileSizeMB`, mặc định 5 MB) + nút **Kiểm tra file** (bị khóa sau khi bấm để tránh gửi 2 lần).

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
| Chưa chọn file / file 0 byte | "Vui lòng chọn file .csv có dữ liệu." |
| Đuôi file khác `.csv` | "Chỉ chấp nhận file .csv." |
| File lớn hơn giới hạn | "File vượt quá N MB." — kiểm tra 3 lớp: JavaScript trước khi gửi; filter chặn request quá lớn trước bước antiforgery (vẫn quay về trang Upload, không ra trang lỗi 400/413); server kiểm tra kích thước file |

1. **Preview** (`POST /Import/Preview`, form có `type` và `file`):
   - Lưu file tạm `{Import:TempFolder}/{guid}.csv`, dọn các file tạm quá 1 giờ, chạy import ở chế độ **dryRun** (không ghi DB).
   - **Có lỗi** → bảng lỗi (Dòng, Cột, Nội dung), tối đa 500 lỗi đầu (kèm ghi chú "Chỉ hiển thị 500 / N lỗi đầu tiên"). Chỉ có nút "Chọn file khác"; xóa file tạm.
   - **Không lỗi** → tổng quan (số dòng dữ liệu; capacity: danh sách trạm trong file; BOM: số item trong file) và số liệu dự kiến tạo / cập nhật / xóa / không đổi. Số "Xóa" > 0 được tô vàng kèm cảnh báo. Không có thay đổi nào → ghi "Không có thay đổi nào so với dữ liệu hiện tại" (vẫn cho xác nhận). Hai nút:
     - **Xác nhận import**: form ẩn `token`, `type`; nút bị khóa sau khi bấm.
     - **Hủy** (`POST /Import/Cancel`): xóa file tạm, quay về `/Import?type=...`.
2. **Confirm** (`POST /Import/Confirm`): mở file tạm theo `token` ở chế độ **độc quyền**; file tự bị xóa khi xử lý xong (thành công hay thất bại). Import thật kiểm tra lại toàn bộ file với dữ liệu hiện tại rồi ghi trong **một transaction**:
   - Thành công → về `/Import?type=...` kèm thông báo tóm tắt số liệu.
   - Dữ liệu đã thay đổi sau bước Preview làm file có lỗi (vd. trạm vừa bị tắt, item vừa bị xóa) → không ghi gì, báo "Import thất bại, không có dữ liệu nào được ghi." kèm tối đa 3 lỗi đầu và tổng số lỗi.
   - Vi phạm UNIQUE do thao tác khác ghi đồng thời → rollback, báo "Dữ liệu vừa bị thay đổi bởi thao tác khác, không có dữ liệu nào được ghi...".

**File tạm**: `token` là guid 32 ký tự hex (giá trị khác bị từ chối). File có hiệu lực **1 giờ** và chỉ dùng được **một lần**: Confirm với token sai, quá 1 giờ, đã xác nhận hoặc đã hủy (kể cả bấm Xác nhận 2 lần / 2 request song song) → "File đã được xử lý hoặc đã hết hạn, vui lòng upload lại." File bị xóa ngay khi Preview có lỗi, bấm Hủy, hoặc sau Confirm; rời trang Preview bằng link "Quay lại" hay đóng trình duyệt thì file còn lại đến lần dọn tiếp theo (khi có lần upload sau).

**File mẫu** (`GET /Import/Sample?type=capacity|bom`): chỉ trả 2 file cố định `docs/capacity.csv`, `docs/bom.csv` (`text/csv`); `type` khác → 404.

## 6. Quy tắc nghiệp vụ

### 6.1. Ràng buộc dữ liệu

| Bảng | Ràng buộc |
|---|---|
| `item` | `Item_no` bắt buộc, ≤ 50 ký tự, **duy nhất**; `dwg_no` ≤ 50; `description` ≤ 255 |
| `material_item` | Item phải tồn tại; `material_no` bắt buộc, ≤ 50 ký tự; cặp (`Item_id`, `material_no`) **duy nhất**; `weight`, `bom` để trống được, hoặc là số ≥ 0, tối đa 6 chữ số thập phân, ≤ 999999999999.999999 |
| `station` | `station_code` bắt buộc, ≤ 50, **duy nhất**; `station_name` bắt buộc, ≤ 100; `description` ≤ 255 |
| `wo_config` | Item và station phải tồn tại; `time` > 0 và ≤ 999999.9999 (phút, tối đa 4 chữ số thập phân); cặp (`item_id`, `station_id`) **duy nhất**; không thêm công đoạn mới vào trạm đang ngưng. Công đoạn sẵn có ở trạm đang ngưng vẫn sửa Time / xóa được và vẫn tính vào Số trạm / Tổng thời gian |

- Database **không có FOREIGN KEY**; các ràng buộc tham chiếu ở trên do Service kiểm tra.
- Giá trị vượt số chữ số thập phân cho phép bị **từ chối**, không tự làm tròn.
- So khớp mã (Item No, Station Code, Material No) **không phân biệt hoa / thường** khi kiểm tra trùng.
- Chuỗi nhập vào được `Trim()` trước khi lưu; chuỗi rỗng ở trường không bắt buộc → lưu NULL.
- `create_at` tự gán khi thêm, `update_at` tự gán khi sửa (đều theo **UTC**). Bản ghi chưa sửa lần nào có `update_at` trống. Giao diện hiển thị theo giờ Việt Nam (UTC+7), định dạng `dd/MM/yyyy HH:mm`.
- Số hiển thị dùng dấu chấm thập phân, bỏ số 0 thừa (`17.2`, `0.81624`). Giờ quy đổi (phút ÷ 60) được làm tròn 4 chữ số khi hiển thị (vd. 13.7 phút → `0.2283 h`).
- Server bind số theo culture cố định `en-US` (dấu chấm), không phụ thuộc ngôn ngữ trình duyệt. Lỗi kiểu số báo bằng tiếng Việt (vd. "Weight phải là số.").

### 6.2. Xóa

| Xóa | Hành vi |
|---|---|
| `item` | Xóa luôn các `material_item` của item (cùng transaction). Còn `wo_config` → báo lỗi, không xóa |
| `station` | Còn `wo_config` → báo lỗi, không xóa (nên dùng Tắt) |
| `material_item`, `wo_config` | Xóa trực tiếp |

### 6.3. Import file capacity → `item`, `wo_config`

Mẫu: [`docs/capacity.csv`](../docs/capacity.csv)

```
no,name,item_no,dwg_no,total_h,classify,Metal002,Metal003,...,Metal024
```

- **Header**: tên cột được bỏ khoảng trắng hai đầu, so khớp không phân biệt hoa / thường. Cột cố định: `no`, `name`, `item_no`, `dwg_no`, `total_h`, `classify`; bắt buộc có `item_no`, `dwg_no`. Cột có tiêu đề rỗng bị bỏ qua. **Mọi cột còn lại là mã trạm** (`station_code`). Mã không có trong bảng `station` hoặc lặp lại trong header → lỗi file (dòng 1). Có lỗi header thì dừng, chưa kiểm tra các dòng dữ liệu.
- **Mỗi dòng**: `item_no` bắt buộc, ≤ 50 ký tự, không trùng trong cùng file; `dwg_no` ≤ 50. Tìm item theo `item_no`: chưa có thì tạo, có rồi thì cập nhật `dwg_no` theo file (ô `dwg_no` rỗng → `dwg_no` của item để trống).
- **Ô giao giữa item và trạm**:
  - Rỗng hoặc `0` → item **không đi qua** trạm → xóa `wo_config` nếu đang có (kể cả ở trạm đang ngưng).
  - `> 0` → tạo / cập nhật `wo_config` với `time` = **đúng giá trị ô** (phút, không làm tròn, tối đa 999999.9999 và 4 chữ số thập phân).
  - Âm, không phải số, vượt giới hạn trên → lỗi dòng.
  - `> 0` tại trạm đang ngưng → lỗi dòng, kể cả khi bằng đúng time đang lưu (muốn import phải bật lại trạm hoặc để trống ô).
- Chỉ đồng bộ công đoạn tại các trạm **có cột trong file**: công đoạn của item tại trạm không có cột trong header được giữ nguyên (không xóa, không tính vào số liệu).
- `no`, `name`, `total_h`, `classify` không lưu. `total_h` (giờ) = Σ time ÷ 60.

### 6.4. Import file BOM → `material_item`

Mẫu: [`docs/bom.csv`](../docs/bom.csv) — file mẫu **chỉ gồm dòng header** (khung để điền dữ liệu); dòng thứ 2 dưới đây chỉ là ví dụ, không có trong file. Upload nguyên file mẫu sẽ báo lỗi "File không có dòng dữ liệu nào".

```
item_no,dwg_no,qty,material_item,material_name,material_information,weight,bom
24665802,AE17256-A-H01,1,SPCC-1.0,Thép tấm,,17.2,0.81624
```

- Bắt buộc có cột `item_no`, `dwg_no`, `material_item`, `weight`, `bom` (thiếu → lỗi file, dừng ngay).
- `item_no` bắt buộc. Item phải **đã có** (từ import capacity); import BOM không tạo item. `dwg_no` có giá trị thì phải khớp với item.
- `material_item` → `material_no` (bắt buộc, ≤ 50 ký tự); `weight`, `bom` lưu đúng giá trị (số ≥ 0, ≤ 6 chữ số thập phân, ≤ 999999999999.999999; rỗng → để trống).
- So khớp `item_no`, `dwg_no`, `material_item` không phân biệt hoa / thường, kể cả khi kiểm tra lặp. Vật tư chỉ khác hoa / thường so với dữ liệu đang có được coi là cùng vật tư: `material_no` được đổi theo file và tính là "cập nhật".
- Với mỗi item có trong file: vật tư mới → tạo; đã có → cập nhật nếu khác; vật tư cũ **không còn trong file → xóa**.
- Cùng item mà `material_item` lặp lại → lỗi dòng. `qty`, `material_name`, `material_information` chưa lưu.

### 6.5. Quy tắc chung khi import

- File `.csv`, UTF-8 (có / không BOM), dấu phẩy phân cách, số thập phân dùng dấu chấm. Ô có thể đặt trong ngoặc kép theo RFC 4180 (`""` để viết dấu ngoặc kép; cho phép dấu phẩy / xuống dòng trong ô).
- Kiểm tra **toàn bộ file trước**; có **bất kỳ lỗi nào** → không ghi gì, hiện danh sách lỗi (số dòng tính cả header là dòng 1).
- Dòng mà mọi ô đều trống được bỏ qua (không tính là dòng dữ liệu, nhưng vẫn được đếm khi đánh số dòng).
- File không có nội dung → "File rỗng.". File chỉ có header (hoặc header + dòng trống) → "File không có dòng dữ liệu nào (chỉ có dòng header)." ở dòng 1.
- Không lỗi → ghi tất cả trong **một transaction**.
- File là nguồn dữ liệu chuẩn cho các item có trong file (file capacity: trong phạm vi các trạm có cột trong file); item không có trong file không bị ảnh hưởng.
- Kết quả: số tạo mới / cập nhật / xóa / không đổi ("cập nhật" chỉ tính khi giá trị thật sự thay đổi).

## 7. Quy ước MVC

### 7.1. Route

Dùng route mặc định `{controller=Home}/{action=Index}/{id?}`.

| Method | URL | Mục đích |
|---|---|---|
| GET | `/Items`, `/Stations` | Danh sách (query: `search`, `page`, `pageSize`, `sortBy`, `sortDir`; Stations thêm `isActive`) |
| GET | `/{Controller}/Create` | Form thêm |
| POST | `/{Controller}/Create` | Lưu thêm |
| GET | `/{Controller}/Edit/{id}` | Form sửa |
| POST | `/{Controller}/Edit/{id}` | Lưu sửa |
| POST | `/{Controller}/Delete/{id}` | Xóa |
| GET | `/Items/Details/{id}` | Chi tiết item |
| POST | `/Items/AddWoConfig`, `/Items/EditWoConfig`, `/Items/DeleteWoConfig/{id}` | Công đoạn của item (xóa: `id` trên URL, `itemId` trong form) |
| POST | `/Items/AddMaterial`, `/Items/EditMaterial`, `/Items/DeleteMaterial/{id}` | Vật tư của item (xóa: `id` trên URL, `itemId` trong form) |
| POST | `/Stations/ToggleActive/{id}` | Bật / tắt trạm |
| GET | `/Import?type=capacity\|bom` | Trang Upload File, mở sẵn tab theo `type` (mặc định capacity) |
| GET | `/Import/Sample?type=capacity\|bom` | Tải file mẫu |
| POST | `/Import/Preview`, `/Import/Confirm` | Import 2 bước |
| POST | `/Import/Cancel` | Hủy sau bước Preview: xóa file tạm |

Các action Create / Edit / ToggleActive / Delete của Stations và Delete của Items nhận thêm `returnUrl` (xem 5.3, 5.4).

### 7.2. Form & xử lý

- Mọi thao tác thay đổi dữ liệu dùng **POST** + `[ValidateAntiForgeryToken]` (tag helper `<form>` tự thêm token). POST thiếu token → 400.
- **Post / Redirect / Get**: lưu thành công → redirect + `TempData["Success"]`, tránh gửi lại form khi F5.
- Lỗi validation hoặc lỗi nghiệp vụ trên form Thêm / Sửa (trùng mã...) → `ModelState.AddModelError` và trả lại View cùng dữ liệu đã nhập.
- Lỗi khi xóa / bật tắt / thao tác nhanh trên trang chi tiết / chọn file import → `TempData["Error"]` rồi redirect.
- `returnUrl` chỉ được dùng khi là URL nội bộ (`Url.IsLocalUrl`), ngược lại về trang danh sách.
- `NotFoundException` khi mở trang (GET Details / Edit) hoặc khi lưu form Sửa → trang 404. Với Xóa, Bật / Tắt và các thao tác trên trang chi tiết item: bản ghi không còn → `TempData["Error"]` rồi redirect (item không còn → về danh sách Products).
- Lỗi không lường trước → `/Home/Error` (môi trường Production), trang lỗi chi tiết (Development).

### 7.3. Phân trang, tìm kiếm, sắp xếp

- `page` mặc định 1 (giới hạn 1 – 1.000.000); `pageSize` mặc định 20 (giới hạn 1 – 100, chỉ ghi lên URL khi khác 20). `page` lớn hơn số trang (vd. vừa xóa dòng cuối của trang cuối) → hiển thị trang cuối.
- `sortDir` = `desc` → giảm dần, giá trị khác → tăng dần. Không có hoặc sai `sortBy` → sắp theo Id tăng dần (thứ tự tạo).
- Bấm tiêu đề cột: lần đầu tăng dần, bấm lại cột đang tăng dần → giảm dần; luôn về trang 1. Cột sắp xếp được:
  - Products: Item No, Dwg No, Số trạm, Tổng thời gian, Số vật tư.
  - Stations: Station Code, Station Name, Số item, Ngày tạo.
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
    "TempFolder": "App_Data/uploads"
  },
  "Logging": { "LogLevel": { "Default": "Information", "Microsoft.AspNetCore": "Warning" } },
  "AllowedHosts": "*"
}
```

- `Import:MaxFileSizeMB`: thiếu hoặc ≤ 0 → 5. `Import:TempFolder`: tính từ thư mục gốc ứng dụng; thiếu → `App_Data/uploads`.
- `appsettings.Development.json` ghi đè connection string cho máy local (`localhost\SQLEXPRESS`).

`Program.cs` (rút gọn):

```csharp
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
// Services: Item, MaterialItem, Station, WoConfig, CapacityImport, BomImport, Dashboard (AddScoped)
builder.Services.AddControllersWithViews(o =>
{
    // Thông báo lỗi binding (giá trị không phải số...) bằng tiếng Việt qua o.ModelBindingMessageProvider
});

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");
// Culture cố định en-US, không đọc culture từ request: số thập phân dùng dấu chấm khi binding form và khi hiển thị
app.UseRequestLocalization(/* DefaultRequestCulture = en-US, RequestCultureProviders = [] */);
app.UseStaticFiles();
app.UseRouting();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
```

## 9. Database

- Tạo bảng và dữ liệu trạm ban đầu: chạy [`database/QES_create_tables.sql`](../database/QES_create_tables.sql) (chạy lại nhiều lần an toàn).
- Không dùng EF migrations; thay đổi cấu trúc bảng được ghi thêm vào script này.

## 10. Chạy & triển khai

```bash
dotnet run
# mở http://localhost:5221
```

Triển khai IIS:

1. Cài **ASP.NET Core 8.0 Hosting Bundle**.
2. `dotnet publish -c Release -o ./publish` (file mẫu `docs/*.csv` được copy theo).
3. Tạo site trên IIS trỏ tới `publish`, Application Pool **No Managed Code**.
4. Connection string qua `appsettings.Production.json` hoặc biến môi trường `ConnectionStrings__DefaultConnection`.
5. Cấp quyền tài khoản Application Pool: truy cập SQL Server và **ghi** vào thư mục `App_Data/uploads`.
6. Server cần truy cập được `cdn.jsdelivr.net` để hiển thị icon, hoặc chép Bootstrap Icons vào `wwwroot/lib` (xem mục 2).

## 11. Ngoài phạm vi / Hướng phát triển

- Màn hình QuoteEstimate (tính giá thành từ thời gian công đoạn và vật tư).
- Đăng nhập & phân quyền (Windows Authentication hoặc tài khoản riêng).
- Lưu thêm `qty`, `material_name`, `material_information` từ file BOM.
- Xuất Excel danh sách Products / Stations.
- Lịch sử import (ai import, lúc nào, kết quả).
- Đưa Bootstrap Icons vào `wwwroot/lib` để chạy được không cần Internet.
