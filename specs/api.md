# API Reference

Base URL: `/api` — Định dạng: JSON (camelCase) — **Chưa yêu cầu xác thực.**

Quy ước chung, định dạng lỗi và hành vi xóa xem tại [`spec.md`](./spec.md).

## Mục lục

- [Quy ước chung](#quy-ước-chung)
- [1. Items](#1-items)
- [2. Material Items](#2-material-items)
- [3. Stations](#3-stations)
- [4. WO Configs](#4-wo-configs)
- [5. Import capacity (CSV)](#5-import-capacity-csv)
- [6. Import BOM (CSV)](#6-import-bom-csv)
- [Tổng hợp endpoint](#tổng-hợp-endpoint)

---

## Quy ước chung

### Query params cho API danh sách

| Tham số | Kiểu | Mặc định | Mô tả |
|---|---|---|---|
| `page` | int | 1 | Trang hiện tại (≥ 1) |
| `pageSize` | int | 20 | Số bản ghi mỗi trang (1–100) |
| `search` | string | — | Tìm gần đúng (cột tìm kiếm ghi ở từng resource) |
| `sortBy` | string | `id` | Tên field để sắp xếp |
| `sortDir` | string | `asc` | `asc` hoặc `desc` |

### Response danh sách (phân trang)

```json
{
  "items": [ /* ... */ ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 135,
  "totalPages": 7
}
```

### Response lỗi (ProblemDetails)

```json
{
  "title": "Not Found",
  "status": 404,
  "detail": "Item với id = 99 không tồn tại.",
  "traceId": "00-abc123..."
}
```

| Mã | Ý nghĩa |
|---|---|
| 200 | OK |
| 201 | Đã tạo |
| 204 | Đã xóa (không có body) |
| 400 | Dữ liệu không hợp lệ |
| 404 | Không tìm thấy |
| 409 | Trùng dữ liệu / đang được tham chiếu |
| 500 | Lỗi server |

> `id`, `createAt`, `updateAt` do server tự sinh, **không gửi** trong body khi tạo / cập nhật.

---

## 1. Items

Resource: `/api/items`

### Object `Item`

| Field | Kiểu | Mô tả |
|---|---|---|
| `id` | int | Khóa chính |
| `itemNo` | string | Mã sản phẩm (duy nhất) |
| `dwgNo` | string \| null | Số bản vẽ |
| `description` | string \| null | Mô tả |
| `createAt` | datetime | Thời gian tạo |
| `updateAt` | datetime \| null | Thời gian cập nhật |

### 1.1. Lấy danh sách item

`GET /api/items`

- `search` tìm theo: `itemNo`, `dwgNo`, `description`
- `sortBy`: `id`, `itemNo`, `dwgNo`, `createAt`, `updateAt`

**Ví dụ:** `GET /api/items?search=ITM&page=1&pageSize=10&sortBy=itemNo&sortDir=asc`

**200 OK**

```json
{
  "items": [
    {
      "id": 1,
      "itemNo": "ITM-001",
      "dwgNo": "DWG-1001",
      "description": "Khung thép A",
      "createAt": "2026-12-15T02:00:00Z",
      "updateAt": null
    }
  ],
  "page": 1,
  "pageSize": 10,
  "totalCount": 1,
  "totalPages": 1
}
```

### 1.2. Lấy chi tiết item

`GET /api/items/{id}`

**200 OK** — trả về object `Item`.
**404** — không tìm thấy.

### 1.3. Tạo item

`POST /api/items`

| Field | Bắt buộc | Ràng buộc |
|---|---|---|
| `itemNo` | ✔ | 1–50 ký tự, duy nhất |
| `dwgNo` | | ≤ 50 ký tự |
| `description` | | ≤ 255 ký tự |

**Request**

```json
{
  "itemNo": "ITM-001",
  "dwgNo": "DWG-1001",
  "description": "Khung thép A"
}
```

**201 Created** — header `Location: /api/items/1`, body là object `Item`.
**400** — thiếu / sai dữ liệu. **409** — `itemNo` đã tồn tại.

### 1.4. Cập nhật item

`PUT /api/items/{id}`

Body giống khi tạo (gửi đầy đủ các field).

**200 OK** — object `Item` sau cập nhật.
**400** / **404** / **409** (trùng `itemNo` với item khác).

### 1.5. Xóa item

`DELETE /api/items/{id}`

- Tự động xóa các `material_item` thuộc item này.
- Nếu item còn `wo_config` → **409 Conflict**.

**204 No Content** / **404** / **409**

### 1.6. Lấy vật tư của item

`GET /api/items/{id}/material-items`

**200 OK** — mảng `MaterialItem` (không phân trang). **404** nếu item không tồn tại.

### 1.7. Lấy cấu hình công đoạn của item

`GET /api/items/{id}/wo-configs`

**200 OK** — mảng `WoConfig` (kèm `stationCode`, `stationName`). **404** nếu item không tồn tại.

---

## 2. Material Items

Resource: `/api/material-items`

### Object `MaterialItem`

| Field | Kiểu | Mô tả |
|---|---|---|
| `id` | int | Khóa chính |
| `itemId` | int | Id của item |
| `itemNo` | string | Mã item (chỉ đọc, để hiển thị) |
| `materialNo` | string | Mã vật tư |
| `weight` | decimal \| null | Khối lượng (ví dụ `17.2`) |
| `bom` | decimal \| null | Định mức BOM (ví dụ `0.81624`) |
| `createAt` | datetime | Thời gian tạo |
| `updateAt` | datetime \| null | Thời gian cập nhật |

### 2.1. Lấy danh sách

`GET /api/material-items`

| Tham số thêm | Kiểu | Mô tả |
|---|---|---|
| `itemId` | int | Lọc theo item |

- `search` tìm theo: `materialNo`, `itemNo`
- `sortBy`: `id`, `itemNo`, `materialNo`, `weight`, `bom`, `createAt`, `updateAt`

**Ví dụ:** `GET /api/material-items?itemId=1&sortBy=materialNo`

**200 OK**

```json
{
  "items": [
    {
      "id": 10,
      "itemId": 1,
      "itemNo": "ITM-001",
      "materialNo": "MAT-STEEL-02",
      "weight": 17.2,
      "bom": 0.81624,
      "createAt": "2026-12-15T02:10:00Z",
      "updateAt": null
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1
}
```

### 2.2. Lấy chi tiết

`GET /api/material-items/{id}` → **200** / **404**

### 2.3. Tạo

`POST /api/material-items`

| Field | Bắt buộc | Ràng buộc |
|---|---|---|
| `itemId` | ✔ | Item phải tồn tại |
| `materialNo` | ✔ | 1–50 ký tự, không trùng trong cùng item |
| `weight` | | Số ≥ 0, tối đa 6 chữ số thập phân |
| `bom` | | Số ≥ 0, tối đa 6 chữ số thập phân |

**Request**

```json
{
  "itemId": 1,
  "materialNo": "MAT-STEEL-02",
  "weight": 17.2,
  "bom": 0.81624
}
```

**201 Created** / **400** / **404** (`itemId` không tồn tại) / **409** (item đã có vật tư `materialNo` này)

### 2.4. Cập nhật

`PUT /api/material-items/{id}` — body giống khi tạo.

**200** / **400** / **404** / **409**

### 2.5. Xóa

`DELETE /api/material-items/{id}` → **204** / **404**

---

## 3. Stations

Resource: `/api/stations`

### Object `Station`

| Field | Kiểu | Mô tả |
|---|---|---|
| `id` | int | Khóa chính |
| `stationCode` | string | Mã trạm (duy nhất) |
| `stationName` | string | Tên trạm |
| `description` | string \| null | Mô tả |
| `isActive` | bool | Đang hoạt động |
| `createAt` | datetime | Thời gian tạo |
| `updateAt` | datetime \| null | Thời gian cập nhật |

### 3.1. Lấy danh sách

`GET /api/stations`

| Tham số thêm | Kiểu | Mô tả |
|---|---|---|
| `isActive` | bool | Lọc theo trạng thái (bỏ trống = tất cả) |

- `search` tìm theo: `stationCode`, `stationName`, `description`
- `sortBy`: `id`, `stationCode`, `stationName`, `createAt`, `updateAt`

**Ví dụ:** `GET /api/stations?isActive=true&search=CUT`

**200 OK**

```json
{
  "items": [
    {
      "id": 3,
      "stationCode": "ST-CUT",
      "stationName": "Trạm cắt",
      "description": "Cắt phôi laser",
      "isActive": true,
      "createAt": "2026-12-15T02:20:00Z",
      "updateAt": null
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1
}
```

### 3.2. Lấy chi tiết

`GET /api/stations/{id}` → **200** / **404**

### 3.3. Tạo

`POST /api/stations`

| Field | Bắt buộc | Ràng buộc |
|---|---|---|
| `stationCode` | ✔ | 1–50 ký tự, duy nhất |
| `stationName` | ✔ | 1–100 ký tự |
| `description` | | ≤ 255 ký tự |
| `isActive` | | Mặc định `true` |

**Request**

```json
{
  "stationCode": "ST-CUT",
  "stationName": "Trạm cắt",
  "description": "Cắt phôi laser",
  "isActive": true
}
```

**201 Created** / **400** / **409** (`stationCode` đã tồn tại)

### 3.4. Cập nhật

`PUT /api/stations/{id}` — body giống khi tạo.

**200** / **400** / **404** / **409**

### 3.5. Bật / tắt trạng thái

`PATCH /api/stations/{id}/active`

**Request**

```json
{ "isActive": false }
```

**200 OK** — object `Station` sau cập nhật. **404**

### 3.6. Xóa

`DELETE /api/stations/{id}`

Nếu station còn `wo_config` → **409 Conflict** (khuyến nghị dùng 3.5 để ngưng hoạt động thay vì xóa).

**204** / **404** / **409**

### 3.7. Lấy cấu hình công đoạn của station

`GET /api/stations/{id}/wo-configs`

**200 OK** — mảng `WoConfig` (kèm `itemNo`). **404** nếu station không tồn tại.

---

## 4. WO Configs

Resource: `/api/wo-configs`

### Object `WoConfig`

| Field | Kiểu | Mô tả |
|---|---|---|
| `id` | int | Khóa chính |
| `itemId` | int | Id item |
| `itemNo` | string | Mã item (chỉ đọc) |
| `stationId` | int | Id station |
| `stationCode` | string | Mã trạm (chỉ đọc) |
| `stationName` | string | Tên trạm (chỉ đọc) |
| `time` | decimal | Thời gian gia công của item tại trạm, đơn vị **phút** |
| `createAt` | datetime | Thời gian tạo |
| `updateAt` | datetime \| null | Thời gian cập nhật |

### 4.1. Lấy danh sách

`GET /api/wo-configs`

| Tham số thêm | Kiểu | Mô tả |
|---|---|---|
| `itemId` | int | Lọc theo item |
| `stationId` | int | Lọc theo station |

- `search` tìm theo: `itemNo`, `stationCode`, `stationName`
- `sortBy`: `id`, `itemNo`, `stationCode`, `time`, `createAt`, `updateAt`

**Ví dụ:** `GET /api/wo-configs?itemId=1`

**200 OK**

```json
{
  "items": [
    {
      "id": 7,
      "itemId": 1,
      "itemNo": "ITM-001",
      "stationId": 3,
      "stationCode": "ST-CUT",
      "stationName": "Trạm cắt",
      "time": 15.5,
      "createAt": "2026-12-15T02:30:00Z",
      "updateAt": null
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1
}
```

### 4.2. Lấy chi tiết

`GET /api/wo-configs/{id}` → **200** / **404**

### 4.3. Tạo

`POST /api/wo-configs`

| Field | Bắt buộc | Ràng buộc |
|---|---|---|
| `itemId` | ✔ | Item phải tồn tại |
| `stationId` | ✔ | Station phải tồn tại và `isActive = true` |
| `time` | ✔ | > 0 |

Cặp (`itemId`, `stationId`) phải duy nhất.

**Request**

```json
{
  "itemId": 1,
  "stationId": 3,
  "time": 15.5
}
```

**201 Created**
**400** — `time` ≤ 0, hoặc station đang ngưng hoạt động.
**404** — `itemId` / `stationId` không tồn tại.
**409** — đã có cấu hình cho cặp item + station này.

### 4.4. Cập nhật

`PUT /api/wo-configs/{id}` — body giống khi tạo.

**200** / **400** / **404** / **409**

### 4.5. Xóa

`DELETE /api/wo-configs/{id}` → **204** / **404**

---

## 5. Import capacity (CSV)

Resource: `/api/import/capacity`

Nhập hàng loạt **item** và **cấu hình công đoạn (`wo_config`)** từ file capacity. Mẫu file: [`docs/capacity.csv`](../docs/capacity.csv).

### 5.1. Định dạng file

- File `.csv`, mã hóa **UTF-8** (có hoặc không có BOM), phân cách bằng dấu phẩy.
- Dòng đầu tiên là **header**. Các cột cố định `no`, `name`, `item_no`, `dwg_no`, `total_h`, `classify` được nhận theo **tên** (không phân biệt hoa thường). **Mọi cột còn lại** (có tên) là một trạm, tên cột chính là `station_code`. Bắt buộc có `item_no` và `dwg_no`.

```
no,name,item_no,dwg_no,total_h,classify,Metal002,Metal003,...,Metal024
1,DANH SÁCH MÁY ADK,24665802,AE17256-A-H01,0.228333333,Bending,0.5,0.2,0,...,
```

| Cột | Lưu vào | Ghi chú |
|---|---|---|
| `no` | — | Số thứ tự, bỏ qua |
| `name` | — | Bỏ qua |
| `item_no` | `item.Item_no` | **Bắt buộc**, là khóa để tìm item |
| `dwg_no` | `item.dwg_no` | Số bản vẽ |
| `total_h` | — | Tổng thời gian (giờ) = tổng các cột trạm ÷ 60. Chỉ để tham khảo, **không lưu** |
| `classify` | — | Bỏ qua |
| `Metal002` … `Metal024` | `wo_config.time` | Thời gian gia công (phút) của item tại trạm có `station_code` = tên cột |

### 5.2. Quy tắc xử lý

**Header (cột trạm)**

- Mỗi cột trạm phải khớp với một `station.station_code` đang có. Có cột không khớp → **400**, không ghi gì.
- Header không được có 2 cột trạm trùng tên → **400**.

**Item** (mỗi dòng dữ liệu)

- Tìm item theo `item_no` (đã `Trim()`):
  - Chưa có → **tạo mới** item với `item_no`, `dwg_no`.
  - Đã có → **cập nhật** `dwg_no` (nếu khác giá trị cũ). `dwg_no` rỗng → lưu `NULL`.
- Dòng trống hoàn toàn được bỏ qua.
- `item_no` rỗng, hoặc trùng với một dòng khác trong cùng file → lỗi dòng.

**WO config** (mỗi ô giao giữa dòng item và cột trạm)

| Giá trị ô | Ý nghĩa | Hành động |
|---|---|---|
| Rỗng hoặc `0` | Item **không đi qua** trạm này | Nếu đang có `wo_config` cho cặp (item, station) → **xóa** |
| `> 0` | Item **có đi qua** trạm này | Chưa có `wo_config` → **tạo**; đã có → **cập nhật** `time` |
| `< 0` hoặc không phải số | Không hợp lệ | Lỗi dòng |

- `time` được ghi **đúng giá trị trong file**, không làm tròn và không đổi đơn vị. Tối đa `999999.9999` và 4 chữ số thập phân (`DECIMAL(10,4)`); vượt quá → lỗi dòng. Ví dụ `Metal002 = 0.5` → `wo_config.time = 0.5` (phút).
- Số thập phân dùng dấu chấm `.` (`0.75`, không dùng `0,75`).
- Ô `> 0` tại trạm đang `isactive = 0` → lỗi dòng.
- File là **nguồn dữ liệu chuẩn** cho các item có trong file: sau khi import, `wo_config` của item đó tại các trạm có trong header khớp đúng với file. `wo_config` tại các trạm **không có** trong header được giữ nguyên. Item không có trong file không bị ảnh hưởng.

**Giao dịch**

- Kiểm tra toàn bộ file trước. Nếu có **bất kỳ lỗi nào** → **400**, kèm danh sách lỗi, **không ghi gì** vào database.
- Không có lỗi → ghi tất cả trong **một transaction**.
- `dryRun=true` → chỉ kiểm tra và trả về kết quả dự kiến, không ghi database.

### 5.3. Request

`POST /api/import/capacity` — `Content-Type: multipart/form-data`

| Tham số | Vị trí | Kiểu | Bắt buộc | Mô tả |
|---|---|---|---|---|
| `file` | form-data | file | ✔ | File `.csv`, tối đa 5 MB |
| `dryRun` | query | bool | | Mặc định `false` |

**Ví dụ:**

```bash
curl -X POST "http://localhost:5221/api/import/capacity?dryRun=true" \
     -F "file=@docs/capacity.csv"
```

### 5.4. Response

**200 OK** — import thành công (hoặc `dryRun` hợp lệ)

```json
{
  "dryRun": false,
  "totalRows": 33,
  "stations": ["Metal002", "Metal003", "...", "Metal024"],
  "items": { "created": 30, "updated": 2, "unchanged": 1 },
  "woConfigs": { "created": 210, "updated": 12, "deleted": 4, "unchanged": 5 },
  "errors": []
}
```

**400 Bad Request** — file sai định dạng, cột trạm không tồn tại, hoặc có lỗi dòng. Không có gì được ghi.

```json
{
  "title": "Import thất bại",
  "status": 400,
  "detail": "File có 2 lỗi, không có dữ liệu nào được ghi.",
  "errors": [
    { "row": 5, "column": "item_no", "message": "item_no bị trống." },
    { "row": 12, "column": "Metal007", "message": "Giá trị 'abc' không phải số." }
  ]
}
```

- `row` là số dòng trong file (header là dòng 1).
- `updated` chỉ tính khi giá trị thật sự thay đổi; giữ nguyên thì tính vào `unchanged`.
- Lỗi ở header có `row = 1`.

| Mã | Khi nào |
|---|---|
| 200 | Thành công |
| 400 | Thiếu file, không phải CSV, header thiếu cột bắt buộc (`item_no`, `dwg_no`), cột trạm không tồn tại, hoặc có lỗi dòng |
| 413 | File vượt quá kích thước cho phép |

---

## 6. Import BOM (CSV)

Resource: `/api/import/bom`

Nhập **vật tư của item (`material_item`)** từ file BOM. Mẫu file: [`docs/bom.csv`](../docs/bom.csv).

> Item phải **đã có** trong database (tạo từ [import capacity](#5-import-capacity-csv)). Import BOM **không tạo item mới**.

### 6.1. Định dạng file

- File `.csv`, mã hóa **UTF-8**, phân cách bằng dấu phẩy. Dòng đầu là header, cột được nhận theo **tên** (không phân biệt hoa thường).
- Mỗi dòng là **một vật tư** của một item; một item có thể có nhiều dòng.

```
item_no,dwg_no,qty,material_item,material_name,material_information,weight,bom
24665802,AE17256-A-H01,1,SPCC-1.0,Thép tấm,1.0 x 1219 x 2438,17.2,0.81624
```

| Cột | Bắt buộc có cột | Lưu vào | Ghi chú |
|---|---|---|---|
| `item_no` | ✔ | — | Tra cứu `item.Item_no`. Bắt buộc có giá trị |
| `dwg_no` | ✔ | — | Đối chiếu `item.dwg_no`. Rỗng → chỉ tra theo `item_no` |
| `material_item` | ✔ | `material_item.material_no` | Bắt buộc có giá trị, ≤ 50 ký tự |
| `weight` | ✔ | `material_item.weight` | Số ≥ 0, tối đa 6 chữ số thập phân. Rỗng → `NULL` |
| `bom` | ✔ | `material_item.bom` | Số ≥ 0, tối đa 6 chữ số thập phân. Rỗng → `NULL` |
| `qty`, `material_name`, `material_information` | | — | **Chưa lưu** |

Ví dụ giá trị thực tế: `weight = 17.2`, `bom = 0.81624`. Số thập phân dùng dấu chấm `.`; giá trị được lưu đúng như file, không làm tròn.

### 6.2. Quy tắc xử lý

**Tra cứu item**

- Tìm item theo `item_no`. Không có → lỗi dòng *"Item chưa có, hãy import capacity trước"*.
- `dwg_no` có giá trị nhưng khác `item.dwg_no` → lỗi dòng.

**Vật tư** — khóa là cặp (`item`, `material_item`)

| Trường hợp | Hành động |
|---|---|
| Cặp (item, `material_item`) chưa có | **Tạo** `material_item` |
| Đã có | **Cập nhật** `weight`, `bom` (nếu khác) |
| Item có trong file, nhưng vật tư đang có trong DB **không còn** trong file | **Xóa** vật tư đó |

- File là **nguồn dữ liệu chuẩn** cho các item có trong file: sau khi import, danh sách vật tư của item khớp đúng với file. Item không có trong file không bị ảnh hưởng.
- Cùng một item mà `material_item` lặp lại (không phân biệt hoa thường) → lỗi dòng.
- Số âm, không phải số, quá 6 chữ số thập phân → lỗi dòng.

**Giao dịch:** giống import capacity — có lỗi bất kỳ → **400**, không ghi gì; không lỗi → ghi trong một transaction. Hỗ trợ `dryRun=true`.

### 6.3. Request

`POST /api/import/bom` — `Content-Type: multipart/form-data`

| Tham số | Vị trí | Kiểu | Bắt buộc | Mô tả |
|---|---|---|---|---|
| `file` | form-data | file | ✔ | File `.csv`, tối đa 5 MB |
| `dryRun` | query | bool | | Mặc định `false` |

```bash
curl -X POST "http://localhost:5221/api/import/bom?dryRun=true" -F "file=@docs/bom.csv"
```

### 6.4. Response

**200 OK**

```json
{
  "dryRun": false,
  "totalRows": 3,
  "items": 2,
  "materialItems": { "created": 3, "updated": 0, "deleted": 0, "unchanged": 0 },
  "errors": []
}
```

- `items`: số item khác nhau có trong file.

**400 Bad Request** — cùng định dạng với import capacity:

```json
{
  "title": "Import thất bại",
  "status": 400,
  "detail": "File có 2 lỗi, không có dữ liệu nào được ghi.",
  "errors": [
    { "row": 2, "column": "item_no", "message": "Item '99999999' chưa có, hãy import capacity trước." },
    { "row": 3, "column": "dwg_no", "message": "dwg_no 'WRONG' không khớp với item '24665802' (đang là 'AE17256-A-H01')." }
  ]
}
```

| Mã | Khi nào |
|---|---|
| 200 | Thành công |
| 400 | Thiếu file, không phải CSV, header thiếu cột bắt buộc, hoặc có lỗi dòng |
| 413 | File vượt quá 5 MB |

---

## Tổng hợp endpoint

| Method | Endpoint | Mô tả |
|---|---|---|
| GET | `/api/items` | Danh sách item |
| GET | `/api/items/{id}` | Chi tiết item |
| POST | `/api/items` | Tạo item |
| PUT | `/api/items/{id}` | Cập nhật item |
| DELETE | `/api/items/{id}` | Xóa item |
| GET | `/api/items/{id}/material-items` | Vật tư của item |
| GET | `/api/items/{id}/wo-configs` | Cấu hình công đoạn của item |
| GET | `/api/material-items` | Danh sách vật tư |
| GET | `/api/material-items/{id}` | Chi tiết vật tư |
| POST | `/api/material-items` | Tạo vật tư |
| PUT | `/api/material-items/{id}` | Cập nhật vật tư |
| DELETE | `/api/material-items/{id}` | Xóa vật tư |
| GET | `/api/stations` | Danh sách trạm |
| GET | `/api/stations/{id}` | Chi tiết trạm |
| POST | `/api/stations` | Tạo trạm |
| PUT | `/api/stations/{id}` | Cập nhật trạm |
| PATCH | `/api/stations/{id}/active` | Bật / tắt trạm |
| DELETE | `/api/stations/{id}` | Xóa trạm |
| GET | `/api/stations/{id}/wo-configs` | Cấu hình công đoạn của trạm |
| GET | `/api/wo-configs` | Danh sách cấu hình |
| GET | `/api/wo-configs/{id}` | Chi tiết cấu hình |
| POST | `/api/wo-configs` | Tạo cấu hình |
| PUT | `/api/wo-configs/{id}` | Cập nhật cấu hình |
| DELETE | `/api/wo-configs/{id}` | Xóa cấu hình |
| POST | `/api/import/capacity` | Import item + cấu hình công đoạn từ CSV |
| POST | `/api/import/bom` | Import vật tư (material_item) từ CSV |
