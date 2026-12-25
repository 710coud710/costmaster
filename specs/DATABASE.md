# Mô tả Database

## 1. Tổng quan

Database gồm 7 bảng, quản lý **sản phẩm (item)**, **vật tư cấu thành (material_item)**, **trạm sản xuất (station)**, **lịch sử giá công đoạn (station_cost_history)**, **cấu hình công đoạn / thời gian sản xuất (wo_config)**, **kết quả tính chi phí (results_cost)** và **cấu hình tính giá (system_config)**.

| Bảng | Mô tả |
|---|---|
| `item` | Danh mục sản phẩm / chi tiết (mã hàng, số bản vẽ); một mã hàng có thể có nhiều phiên bản (`revision`) |
| `material_item` | Vật tư / nguyên liệu cấu thành nên một item (BOM) |
| `station` | Danh mục trạm / công đoạn sản xuất |
| `station_cost_history` | Giá công đoạn của từng trạm, lưu cả lịch sử thay đổi; dòng `is_activate = 1` là giá đang áp dụng |
| `wo_config` | Cấu hình thời gian gia công của một item tại một station |
| `results_cost` | Kết quả tính chi phí của một item (trang BOM → nút Tính), mỗi item (phiên bản) chỉ tính 1 lần, kết quả cố định |
| `system_config` | Cấu hình tính giá (giá nhân công, tỉ giá USD, % cộng thêm khi quy đổi USD), lưu cả lịch sử thay đổi |

## 2. Sơ đồ quan hệ (ERD)

```mermaid
erDiagram
    item ||..o{ material_item : "có vật tư"
    item ||..o{ wo_config : "được cấu hình"
    station ||..o{ wo_config : "được cấu hình"
    station ||..o{ station_cost_history : "lịch sử giá"
    item ||..o| results_cost : "kết quả tính"

    item {
        int Id PK
        nvarchar Item_no
        int revision
        nvarchar dwg_no
        nvarchar description
        datetime update_at
        datetime create_at
    }

    material_item {
        int Id PK
        int Item_id
        nvarchar material_no
        decimal weight
        decimal bom
        datetime update_at
        datetime create_at
    }

    station {
        int Id PK
        nvarchar station_code
        nvarchar station_name
        nvarchar description
        bit isactive
        datetime create_at
        datetime update_at
    }

    station_cost_history {
        int Id PK
        int station_id
        decimal station_cost
        bit is_activate
        datetime create_at
        nvarchar create_by
    }

    wo_config {
        int Id PK
        int item_id
        int station_id
        decimal time
        datetime create_at
        datetime update_at
    }

    results_cost {
        int Id PK
        int item_id
        decimal material_cost
        decimal labor_cost
        decimal process_cost
        datetime create_at
        nvarchar create_by
        nvarchar calc_data
    }

    system_config {
        int Id PK
        nvarchar config_key
        decimal config_value
        datetime create_at
        nvarchar create_by
    }
```

> `system_config` không có quan hệ qua cột ID. Giá trị lúc tính (cấu hình, giá công đoạn, thời gian từng trạm, đơn giá vật tư) được chép vào `results_cost.calc_data` (JSON) khi bấm Tính, xem 3.6. Chỉ kết quả tính trước khi có cột này mới tra lại **theo thời điểm** trong `system_config` / `station_cost_history` (3.7, 3.4).

## 3. Chi tiết các bảng

> Kiểu dữ liệu dưới đây là kiểu **thực tế** trong [`database/QES_create_tables.sql`](../database/QES_create_tables.sql) (SQL Server). Cột `create_at` của mọi bảng có mặc định `GETUTCDATE()` (lưu UTC).
>
> **Không dùng ràng buộc khóa ngoại (FK).** Mỗi bảng chỉ có khóa chính `Id` (INT IDENTITY); các cột `*_id` chỉ lưu giá trị `Id` của bảng liên quan, việc đảm bảo tính hợp lệ do tầng ứng dụng xử lý.

### 3.1. `item` — Sản phẩm

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `Item_no` | NVARCHAR(50) | UNIQUE (`Item_no`, `revision`) | Không | Mã sản phẩm |
| `revision` | INT | | Không | Phiên bản của mã sản phẩm: 1, 2, ... Mặc định 1. Chỉ dùng nội bộ, giao diện không hiện |
| `dwg_no` | NVARCHAR(50) | | Có | Số bản vẽ (drawing number) |
| `description` | NVARCHAR(255) | | Có | Mô tả sản phẩm |
| `update_at` | DATETIME | | Có | Thời gian cập nhật |
| `create_at` | DATETIME | | Không | Thời gian tạo |

> **Nhiều phiên bản cho một mã** (`spec.md` 6.6): mỗi phiên bản là **một dòng `item` riêng** (Id riêng), có vật tư (`material_item`), công đoạn (`wo_config`) và kết quả tính (`results_cost`) riêng. Phiên bản đã tính (có dòng `results_cost`) **cố định**: không sửa / xóa trên app. Upload lại file capacity / BOM có mã đó → so với **phiên bản mới nhất**: chưa tính thì sửa tại chỗ (nếu khác), đã tính thì thêm phiên bản `revision + 1` (kể cả khi file không đổi gì, để tính lại theo giá hiện tại). Phiên bản mới chỉ có phần của file tạo ra nó (công đoạn hoặc vật tư), không chép công đoạn / vật tư của phiên bản cũ: phải upload cả 2 file. Nên mỗi mã có tối đa **1 phiên bản chưa tính**, và đó là phiên bản mới nhất. Không có cột cờ "đã tính" hay "mới nhất": tra bằng `results_cost` và `MAX(revision)`. Số phiên bản chỉ dùng nội bộ: giao diện chỉ ghi mã, trang kiểm tra upload ghi "Bản mới".
>
> Ràng buộc `UQ_item_Item_no_revision` (`Item_no`, `revision`): hai lần upload cùng lúc cùng tạo một phiên bản mới thì một lần bị chặn (rollback, không ghi gì).
>
> **Nâng cấp DB cũ (script):** thêm cột `revision` (mặc định 1 → mọi item đang có là phiên bản 1), thêm `UQ_item_Item_no_revision`, rồi bỏ ràng buộc / unique index cũ chỉ trên `Item_no` (`UQ_item_Item_no`, hay `IX_item_Item_no` nếu DB tạo theo kiểu EF). Code mới đọc cột `revision` nên phải chạy script trước khi chép code mới; code cũ vẫn chạy được trên DB đã nâng cấp cho đến khi có phiên bản 2.

### 3.2. `material_item` — Vật tư của sản phẩm

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `Item_id` | INT | | Không | `Id` của sản phẩm sử dụng vật tư này (tham chiếu `item.Id`, không đặt FK) |
| `material_no` | NVARCHAR(50) | UNIQUE (`Item_id`, `material_no`) | Không | Mã vật tư (cột `material_item` trong file BOM) |
| `weight` | DECIMAL(18,6) | | Có | Khối lượng, ≥ 0 (ví dụ `17.2`) |
| `bom` | DECIMAL(18,6) | | Có | Định mức BOM, ≥ 0 (ví dụ `0.81624`) |
| `update_at` | DATETIME | | Có | Thời gian cập nhật |
| `create_at` | DATETIME | | Không | Thời gian tạo |

### 3.3. `station` — Trạm sản xuất

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `station_code` | NVARCHAR(50) | UNIQUE | Không | Mã trạm |
| `station_name` | NVARCHAR(100) | | Không | Tên trạm |
| `description` | NVARCHAR(255) | | Có | Mô tả trạm |
| `isactive` | BIT | | Không | Trạng thái hoạt động (1 = đang dùng, 0 = ngưng), mặc định 1 |
| `create_at` | DATETIME | | Không | Thời gian tạo |
| `update_at` | DATETIME | | Có | Thời gian cập nhật |

> **Station không được trùng nhau:** mỗi trạm chỉ có một bản ghi, `station_code` là **UNIQUE** (ràng buộc `UQ_station_station_code`). Màn hình Stations báo lỗi khi thêm trùng mã (không phân biệt hoa / thường), mã và tên không đổi sau khi tạo (giao diện chỉ sửa giá); script tạo dữ liệu ban đầu chỉ thêm các mã chưa có.
>
> **Giá công đoạn không nằm trong bảng này** (đã bỏ cột `station_cost`): giá hiện hành và lịch sử giá ở `station_cost_history` (3.4).

### 3.4. `station_cost_history` — Lịch sử giá công đoạn

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `station_id` | INT | INDEX (`station_id`, `create_at`) | Không | `Id` của trạm (tham chiếu `station.Id`, không đặt FK) |
| `station_cost` | DECIMAL(28,16) | | Không | Giá công đoạn (VND / phút), 0 – 999,999,999,999, lưu đủ số lẻ (vd. `6598.57879924141`), không làm tròn |
| `is_activate` | BIT | UNIQUE lọc (`station_id`) WHERE `is_activate = 1` | Không | `1` = giá đang áp dụng (mới nhất của trạm), `0` = giá cũ. Mặc định 1 |
| `create_at` | DATETIME | | Không | Thời điểm **bắt đầu áp dụng** giá (UTC) |
| `create_by` | NVARCHAR(100) | | Không | Người đổi giá, mặc định `'admin'` (chưa có đăng nhập) |

> **Giá hiện hành** của một trạm = dòng `is_activate = 1` của trạm đó. Mỗi trạm có **tối đa 1** dòng như vậy (unique index lọc `UQ_station_cost_history_active`). Không có dòng nào → trạm **chưa có giá** (vd. Metal021). Mọi chỗ đọc giá (trang Stations, nút Tính, trang kết quả, Excel) đều qua bảng này.
>
> **Đổi giá** (trang Stations → Sửa giá, `spec.md` 5.4; chỉ đổi giá, mã và tên trạm không sửa được), trong **một transaction**: dòng đang áp dụng → `is_activate = 0`, rồi thêm dòng mới `is_activate = 1`, `create_at` = lúc lưu, `create_by` = người sửa. Giá không đổi → không thêm dòng. Thêm trạm có giá → dòng đầu tiên của trạm (`create_at` = `station.create_at`). Không sửa giá trị / thời điểm, không xóa dòng: dòng cũ chỉ đổi cờ `is_activate` 1 → 0. Trạm đã có giá thì không bỏ trống được, chỉ đổi sang giá khác (kể cả 0).
>
> **Thời gian áp dụng** của một dòng: từ `create_at` của nó đến `create_at` của dòng kế tiếp cùng trạm; dòng `is_activate = 1` áp dụng đến nay. Không có cột ngày kết thúc riêng.
>
> **Giá lúc tính:** nút Tính dùng giá hiện hành (`is_activate = 1`) và chép giá của mọi trạm vào `results_cost.calc_data` (3.6); trang kết quả / Excel đọc giá từ đó, nên đổi giá không làm đổi báo giá cũ. Kết quả tính trước khi có `calc_data` (NULL): tra giá có hiệu lực tại `results_cost.create_at` — dòng mới nhất của trạm có `create_at` ≤ `results_cost.create_at` (kể cả dòng đã về `is_activate = 0`); không có dòng nào như vậy (trạm chưa có giá lúc tính) → trống.
>
> **Xem lịch sử** (`spec.md` 5.4, modal Lịch sử giá): các dòng của một trạm, mới nhất trước. Chênh lệch / "Áp dụng đến" tính từ dòng liền trước / kế tiếp cùng trạm theo `Id` (cùng thứ tự với `create_at`, vì dòng chỉ được thêm).
>
> **Nâng cấp DB cũ (script):** giá trong cột cũ `station.station_cost` (khác NULL) được chép thành dòng đầu tiên của trạm (`is_activate = 1`, `create_at` = `station.create_at`, `create_by` = `'admin'`), rồi xóa cột `station.station_cost`; cả hai bước trong một transaction. Giá ban đầu của 23 trạm (dữ liệu mẫu) chỉ ghi cho trạm vừa thêm, hoặc cho mọi trạm khi bảng còn trống (DB mới / DB cũ chưa từng có giá); `create_at` = `station.create_at`. Không biết giá cũ áp dụng từ lúc nào nên lấy ngày tạo trạm (gần đúng): mọi kết quả tính sau khi có trạm đều tìm được giá.

### 3.5. `wo_config` — Cấu hình công đoạn

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `item_id` | INT | UNIQUE (`item_id`, `station_id`) | Không | `Id` của sản phẩm (tham chiếu `item.Id`, không đặt FK) |
| `station_id` | INT | INDEX | Không | `Id` của trạm sản xuất (tham chiếu `station.Id`, không đặt FK) |
| `time` | DECIMAL(10,4) | | Không | Thời gian gia công của item tại trạm, đơn vị **phút**, > 0. Lưu đúng giá trị từ file import, không làm tròn |
| `create_at` | DATETIME | | Không | Thời gian tạo |
| `update_at` | DATETIME | | Có | Thời gian cập nhật |

### 3.6. `results_cost` — Kết quả tính chi phí

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `item_id` | INT | UNIQUE | Không | `Id` của sản phẩm (tham chiếu `item.Id`, không đặt FK). Mỗi item 1 dòng |
| `material_cost` | DECIMAL(18,2) | | Có | Chi phí NVL (VND) |
| `labor_cost` | DECIMAL(18,2) | | Có | Chi phí nhân công (VND) |
| `process_cost` | DECIMAL(18,2) | | Có | Chi phí công đoạn (VND) |
| `create_at` | DATETIME | INDEX | Không | Thời điểm tính (UTC). Index `IX_results_cost_create_at` cho Lịch sử tính |
| `create_by` | NVARCHAR(100) | | Không | Người tính, mặc định `'admin'` (chưa có đăng nhập) |
| `calc_data` | NVARCHAR(MAX) | | Có | Dữ liệu dùng để tính, chụp lại lúc bấm Tính (JSON, xem dưới). NULL = tính trước khi có cột |

> Ghi bởi nút **Tính** trên trang BOM (`spec.md` mục 5.6, 5.7). **Mỗi item chỉ tính 1 lần, kết quả cố định**: không có `update_at`, không sửa / xóa trên app. Chỉ lưu item đủ cả 3 chi phí, nên các cột chi phí thực tế luôn có giá trị (cột vẫn cho NULL để giữ tương thích).
>
> **`calc_data` — dữ liệu lúc tính (JSON, tên thuộc tính camelCase):** ghi cùng lúc với dòng kết quả, không sửa sau đó. Trang kết quả / Excel / Lịch sử tính đọc cấu hình, giá công đoạn, thời gian và danh sách cột trạm từ đây, nên sau này đổi giá công đoạn, cấu hình, import lại năng lực (`wo_config`) hay bảng giá vật tư thì kết quả đã tính vẫn xem lại đúng như lúc tính. Khoảng 2–3 KB / item.
>
> ```json
> {
>   "config":    { "laborRate": 1916.000000, "usdRate": 26266.000000, "usdMarkupPercent": 5.000000 },
>   "stations":  [ { "id": 1, "code": "Metal002", "name": "Laser Cutting", "cost": 39079.0139200000000000, "time": 4.5083 }, … ],
>   "materials": [ { "materialNo": "SKU-1", "bom": 2.5, "price": 12345.6789, "cost": 30864.19725 }, … ]
> }
> ```
>
> - `config`: giá nhân công (VND / phút), tỉ giá (VND / 1 USD), % cộng thêm khi quy đổi USD có hiệu lực lúc tính (`system_config`, 3.7).
> - `stations`: **mọi trạm** lúc tính (kể cả tạm dừng), sắp theo mã: `cost` = giá công đoạn hiện hành lúc tính (đủ số lẻ, `null` = chưa có giá), `time` = thời gian của item tại trạm (phút, `0` = không đi qua).
> - `materials`: các vật tư của item: `materialNo` (SKU), `bom`, `price` = đơn giá VND từ `getPriceProduct`, `cost` = `price` × `bom` (chưa làm tròn; `material_cost` = tổng làm tròn).
> - Đọc bằng SQL khi cần: `JSON_VALUE(calc_data, '$.config.laborRate')`, `OPENJSON(calc_data, '$.stations')`.
> - Dòng `calc_data` NULL (tính trước khi có cột): trang kết quả dựng lại từ lịch sử giá (3.4) / cấu hình (3.7) tại `create_at` và thời gian `wo_config` hiện tại.
>
> **Đánh dấu "đã tính" không dùng cột trong `item`:** trang BOM ẩn item đã tính bằng `NOT EXISTS (SELECT 1 FROM results_cost WHERE item_id = …)`, dùng unique index `UQ_results_cost_item` (index seek cho mỗi dòng). Cách này nhanh tương đương một cột cờ trong `item` kể cả khi dữ liệu lớn, mà không phải ghi 2 nơi và không lo cờ lệch với dữ liệu thật. Cùng cách tra đó dùng để **khóa** item đã tính (trang Products chỉ xem) và để upload lại tạo phiên bản mới (3.1).
>
> Nâng cấp DB cũ (script): xóa cột `update_at`, thêm `create_by` (dòng cũ nhận `'admin'`), thêm `IX_results_cost_create_at`, thêm `calc_data` (dòng cũ để NULL).

### 3.7. `system_config` — Cấu hình tính giá

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `config_key` | NVARCHAR(50) | INDEX (`config_key`, `create_at`) | Không | Tên cấu hình: `labor_rate` (giá nhân công, VND / phút), `usd_rate` (tỉ giá, VND / 1 USD), `usd_markup` (% cộng thêm khi quy đổi USD) |
| `config_value` | DECIMAL(18,6) | | Không | Giá trị. `labor_rate`, `usd_rate` > 0; `usd_markup` 0 – 100 |
| `create_at` | DATETIME | | Không | Thời điểm bắt đầu áp dụng (UTC) |
| `create_by` | NVARCHAR(100) | | Không | Người sửa, mặc định `'admin'` (chưa có đăng nhập) |

> **Không sửa / xóa dòng:** mỗi lần đổi giá trị trên trang Cấu hình (`spec.md` mục 5.10) thêm 1 dòng mới, chỉ cho key có thay đổi. Giá trị **hiện hành** = dòng mới nhất của mỗi `config_key` (cùng `create_at` thì `Id` lớn hơn).
>
> **Giá trị lúc tính:** nút Tính dùng giá trị hiện hành và chép vào `results_cost.calc_data` (3.6), nên đổi cấu hình không làm đổi báo giá cũ. Kết quả tính trước khi có `calc_data` (NULL) tra dòng mới nhất có `create_at` ≤ `results_cost.create_at`; tính trước dòng đầu tiên (trước khi có bảng) → dòng đầu tiên (giá trị ban đầu).
>
> Script tạo bảng kèm 3 dòng ban đầu: `labor_rate` = 1916, `usd_rate` = 26266, `usd_markup` = 5 (chỉ thêm key chưa có, chạy lại không ghi thêm).

## 4. Quan hệ giữa các bảng (logic, không có ràng buộc FK)

| Quan hệ | Loại | Mô tả |
|---|---|---|
| `item.Id` → `material_item.Item_id` | 1 – N | Một item có nhiều vật tư |
| `item.Id` → `wo_config.item_id` | 1 – N | Một item được cấu hình tại nhiều trạm |
| `station.Id` → `wo_config.station_id` | 1 – N | Một trạm được cấu hình cho nhiều item |
| `station.Id` → `station_cost_history.station_id` | 1 – N | Một trạm có nhiều lần đổi giá, tối đa 1 dòng đang áp dụng (`is_activate = 1`) |
| `item.Id` → `results_cost.item_id` | 1 – 0..1 | Một item có tối đa một kết quả tính |

`item.Id` là một **phiên bản** của mã hàng (3.1): vật tư, công đoạn, kết quả tính gắn với phiên bản, không gắn với mã. Phiên bản mới chỉ có công đoạn (tạo bằng file capacity) hoặc vật tư (tạo bằng file BOM), không chép từ phiên bản trước; file còn lại upload sau sẽ bổ sung (sửa tại chỗ vì phiên bản mới chưa tính).

`wo_config` đóng vai trò **bảng trung gian** cho quan hệ N – N giữa `item` và `station`, kèm thêm thông tin `time`.

- Item **có đi qua** trạm ⇔ có bản ghi `wo_config` cho cặp (`item_id`, `station_id`) với `time > 0`.
- Item **không đi qua** trạm ⇔ không có bản ghi. Không lưu bản ghi có `time = 0`.

Các quan hệ trên chỉ là quan hệ **logic** thông qua cột ID; database không khai báo FOREIGN KEY. Khi xóa `item` / `station`, ứng dụng cần tự kiểm tra hoặc xóa các bản ghi liên quan trong `material_item` / `wo_config`.

## 5. Nguồn dữ liệu import

### 5.1. File capacity → `item`, `wo_config`

Dữ liệu `item` và `wo_config` được nhập từ file capacity (file mẫu tải ở trang Upload, cấu hình `Import:Samples`). Quy tắc import xem [`spec.md` – mục 6.3](./spec.md#63-import-file-capacity--item-wo_config).

| Cột trong file | Cột trong database |
|---|---|
| `item_no` | `item.Item_no` (khóa để tìm phiên bản mới nhất / tạo item / tạo phiên bản mới, xem 3.1) |
| `dwg_no` | `item.dwg_no` |
| Mỗi cột trạm (`Metal002` … `Metal024`) | Tên cột = `station.station_code`; giá trị ô = `wo_config.time` (phút) |
| `no`, `name`, `total_h`, `classify` | Không lưu |

- Ô rỗng hoặc `0` → không có `wo_config` (không có kết nối item – trạm).
- Ô `> 0` → có `wo_config`, `time` = giá trị ô.
- `total_h` (giờ) = Σ `wo_config.time` của item ÷ 60, tính được khi cần nên không lưu.

### 5.2. File BOM → `material_item`

File mẫu tải ở trang Upload (cấu hình `Import:Samples`). Quy tắc import xem [`spec.md` – mục 6.4](./spec.md#64-import-file-bom--material_item). Item phải đã có (từ file capacity).

| Cột trong file | Cột trong database |
|---|---|
| `item_no` (+ `dwg_no` để đối chiếu) | Tra phiên bản mới nhất của mã → `material_item.Item_id` (phiên bản đó đã tính → phiên bản mới, xem 3.1) |
| `material_item` | `material_item.material_no` |
| `weight` | `material_item.weight` |
| `bom` | `material_item.bom` |
| `qty`, `material_name`, `material_information` | Chưa lưu |

## 6. Ghi chú

- Đã có: UNIQUE `UQ_item_Item_no_revision` (`Item_no`, `revision`) — mỗi mã hàng không có 2 dòng cùng phiên bản (thay cho `UQ_item_Item_no` cũ); UNIQUE `UQ_wo_config_item_station` (`item_id`, `station_id`) — mỗi item chỉ có một cấu hình tại một trạm; UNIQUE `UQ_material_item_item_material` (`Item_id`, `material_no`); UNIQUE `UQ_results_cost_item` (`item_id`) — mỗi item một kết quả tính (đồng thời dùng để lọc item chưa tính ở trang BOM); INDEX `IX_results_cost_create_at` cho Lịch sử tính.
- `station_cost_history`: UNIQUE lọc `UQ_station_cost_history_active` (`station_id`) WHERE `is_activate = 1` — mỗi trạm tối đa 1 giá đang áp dụng, hai lần đổi giá cùng lúc thì một lần bị chặn; INDEX `IX_station_cost_history_station_create_at` (`station_id`, `create_at`) cho tra giá lúc tính và modal Lịch sử giá.
- Nên thống nhất cách đặt tên cột (hiện có cả `Item_id` và `item_id`, `Id` và `Item_no`) — ví dụ dùng toàn bộ snake_case chữ thường.
- Đã có index cho các cột ID tham chiếu: `IX_material_item_Item_id`, `IX_wo_config_station_id`; `wo_config.item_id` dùng index của ràng buộc `UQ_wo_config_item_station`.
- `create_at` / `update_at` có thể đổi tên thành `created_at` / `updated_at` cho đúng chuẩn; nếu đổi vẫn giữ mặc định `GETUTCDATE()` (UTC).
