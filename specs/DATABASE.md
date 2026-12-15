# Mô tả Database

## 1. Tổng quan

Database gồm 4 bảng, quản lý **sản phẩm (item)**, **vật tư cấu thành (material_item)**, **trạm sản xuất (station)** và **cấu hình công đoạn / thời gian sản xuất (wo_config)**.

| Bảng | Mô tả |
|---|---|
| `item` | Danh mục sản phẩm / chi tiết (mã hàng, số bản vẽ) |
| `material_item` | Vật tư / nguyên liệu cấu thành nên một item (BOM) |
| `station` | Danh mục trạm / công đoạn sản xuất |
| `wo_config` | Cấu hình thời gian gia công của một item tại một station |

## 2. Sơ đồ quan hệ (ERD)

```mermaid
erDiagram
    item ||..o{ material_item : "có vật tư"
    item ||..o{ wo_config : "được cấu hình"
    station ||..o{ wo_config : "được cấu hình"

    item {
        int Id PK
        nvarchar Item_no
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
        nvarchar bom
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

    wo_config {
        int Id PK
        int item_id
        int station_id
        decimal time
        datetime create_at
        datetime update_at
    }
```

## 3. Chi tiết các bảng

> Kiểu dữ liệu dưới đây là **đề xuất** (theo SQL Server), vì sơ đồ gốc chưa ghi kiểu dữ liệu.
>
> **Không dùng ràng buộc khóa ngoại (FK).** Mỗi bảng chỉ có khóa chính `Id` (INT IDENTITY); các cột `*_id` chỉ lưu giá trị `Id` của bảng liên quan, việc đảm bảo tính hợp lệ do tầng ứng dụng xử lý.

### 3.1. `item` — Sản phẩm

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `Item_no` | NVARCHAR(50) | UNIQUE | Không | Mã sản phẩm |
| `dwg_no` | NVARCHAR(50) | | Có | Số bản vẽ (drawing number) |
| `description` | NVARCHAR(255) | | Có | Mô tả sản phẩm |
| `Item 3` | — | | — | ⚠️ Cột chưa đặt tên (placeholder), cần xác định lại hoặc xóa |
| `update_at` | DATETIME | | Có | Thời gian cập nhật |
| `create_at` | DATETIME | | Không | Thời gian tạo |

### 3.2. `material_item` — Vật tư của sản phẩm

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `Item_id` | INT | | Không | `Id` của sản phẩm sử dụng vật tư này (tham chiếu `item.Id`, không đặt FK) |
| `material_no` | NVARCHAR(50) | | Không | Mã vật tư |
| `weight` | DECIMAL(18,4) | | Có | Khối lượng |
| `bom` | NVARCHAR(100) | | Có | Thông tin BOM (Bill of Materials) |
| `update_at` | DATETIME | | Có | Thời gian cập nhật |
| `create_at` | DATETIME | | Không | Thời gian tạo |

### 3.3. `station` — Trạm sản xuất

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `station_code` | NVARCHAR(50) | UNIQUE | Không | Mã trạm |
| `station_name` | NVARCHAR(100) | | Không | Tên trạm |
| `description` | NVARCHAR(255) | | Có | Mô tả trạm |
| `isactive` | BIT | | Không | Trạng thái hoạt động (1 = đang dùng, 0 = ngưng) |
| `create_at` | DATETIME | | Không | Thời gian tạo |
| `update_at` | DATETIME | | Có | Thời gian cập nhật |

> **Station không được trùng nhau:** mỗi trạm chỉ có một bản ghi, `station_code` là **UNIQUE** (ràng buộc `UQ_station_station_code`). API trả **409 Conflict** khi tạo / sửa trùng mã; script import dữ liệu ban đầu chỉ thêm các mã chưa có.

### 3.4. `wo_config` — Cấu hình công đoạn

| Cột | Kiểu dữ liệu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `Id` | INT IDENTITY | PK | Không | Khóa chính |
| `item_id` | INT | | Không | `Id` của sản phẩm (tham chiếu `item.Id`, không đặt FK) |
| `station_id` | INT | | Không | `Id` của trạm sản xuất (tham chiếu `station.Id`, không đặt FK) |
| `time` | DECIMAL(10,2) | | Không | Thời gian gia công của item tại trạm (cần thống nhất đơn vị: phút/giây) |
| `create_at` | DATETIME | | Không | Thời gian tạo |
| `update_at` | DATETIME | | Có | Thời gian cập nhật |

## 4. Quan hệ giữa các bảng (logic, không có ràng buộc FK)

| Quan hệ | Loại | Mô tả |
|---|---|---|
| `item.Id` → `material_item.Item_id` | 1 – N | Một item có nhiều vật tư |
| `item.Id` → `wo_config.item_id` | 1 – N | Một item được cấu hình tại nhiều trạm |
| `station.Id` → `wo_config.station_id` | 1 – N | Một trạm được cấu hình cho nhiều item |

`wo_config` đóng vai trò **bảng trung gian** cho quan hệ N – N giữa `item` và `station`, kèm thêm thông tin `time`.

Các quan hệ trên chỉ là quan hệ **logic** thông qua cột ID; database không khai báo FOREIGN KEY. Khi xóa `item` / `station`, ứng dụng cần tự kiểm tra hoặc xóa các bản ghi liên quan trong `material_item` / `wo_config`.

## 5. Ghi chú / Đề xuất

- Cột `Item 3` trong bảng `item` có vẻ là cột mặc định chưa đổi tên, cần làm rõ.
- Nên đặt **UNIQUE (`item_id`, `station_id`)** trên `wo_config` để tránh cấu hình trùng một item tại cùng một trạm.
- Nên thống nhất cách đặt tên cột (hiện có cả `Item_id` và `item_id`, `Id` và `Item_no`) — ví dụ dùng toàn bộ snake_case chữ thường.
- `create_at` / `update_at` nên đổi thành `created_at` / `updated_at` cho đúng chuẩn, đặt mặc định `create_at = GETDATE()`.
- Cân nhắc đánh index cho các cột ID tham chiếu (`material_item.Item_id`, `wo_config.item_id`, `wo_config.station_id`) để tăng tốc truy vấn JOIN.
