# API Reference

Base URL: `/api` — Định dạng: JSON (camelCase) — **Chưa yêu cầu xác thực.**

Quy ước chung, định dạng lỗi và hành vi xóa xem tại [`spec.md`](./spec.md).

## Mục lục

- [Quy ước chung](#quy-ước-chung)
- [1. Items](#1-items)
- [2. Material Items](#2-material-items)
- [3. Stations](#3-stations)
- [4. WO Configs](#4-wo-configs)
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
| `weight` | decimal \| null | Khối lượng |
| `bom` | string \| null | Thông tin BOM |
| `createAt` | datetime | Thời gian tạo |
| `updateAt` | datetime \| null | Thời gian cập nhật |

### 2.1. Lấy danh sách

`GET /api/material-items`

| Tham số thêm | Kiểu | Mô tả |
|---|---|---|
| `itemId` | int | Lọc theo item |

- `search` tìm theo: `materialNo`, `bom`
- `sortBy`: `id`, `materialNo`, `weight`, `createAt`, `updateAt`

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
      "weight": 12.5,
      "bom": "BOM-A1",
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
| `materialNo` | ✔ | 1–50 ký tự |
| `weight` | | ≥ 0 |
| `bom` | | ≤ 100 ký tự |

**Request**

```json
{
  "itemId": 1,
  "materialNo": "MAT-STEEL-02",
  "weight": 12.5,
  "bom": "BOM-A1"
}
```

**201 Created** / **400** / **404** (`itemId` không tồn tại)

### 2.4. Cập nhật

`PUT /api/material-items/{id}` — body giống khi tạo.

**200** / **400** / **404**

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
| `time` | decimal | Thời gian gia công (đơn vị cần thống nhất, ví dụ phút) |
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
