# Backend Specification

## 1. Tổng quan

Backend cung cấp REST API để **CRUD** (Create – Read – Update – Delete) 4 bảng trong database:

| Resource | Bảng | Mô tả |
|---|---|---|
| Items | `item` | Sản phẩm / chi tiết |
| Material Items | `material_item` | Vật tư cấu thành item (BOM) |
| Stations | `station` | Trạm sản xuất |
| WO Configs | `wo_config` | Thời gian gia công của item tại trạm |

Phạm vi phiên bản hiện tại:

- CRUD đầy đủ cho cả 4 bảng.
- Có phân trang, tìm kiếm, sắp xếp cho các API danh sách.
- **Chưa có authentication / authorization** (mọi API đều public).

Chi tiết từng endpoint xem tại [`api.md`](./api.md). Cấu trúc bảng xem tại [`DATABASE.md`](./DATABASE.md).

## 2. Công nghệ

| Thành phần | Lựa chọn |
|---|---|
| Framework | ASP.NET Core Web API **.NET 8.0** (LTS) |
| Ngôn ngữ | C# 12 |
| ORM | Entity Framework Core 8 |
| Database | SQL Server (2019+ / Express / LocalDB khi dev) |
| Validation | Data Annotations (hoặc FluentValidation) |
| API docs | Swagger / OpenAPI (Swashbuckle) |
| Logging | `ILogger` mặc định (có thể thay bằng Serilog) |
| Hosting | IIS (ASP.NET Core Hosting Bundle 8.0) hoặc Kestrel |

NuGet packages chính:

```
Microsoft.EntityFrameworkCore.SqlServer      8.*
Microsoft.EntityFrameworkCore.Tools          8.*
Microsoft.EntityFrameworkCore.Design         8.*
Swashbuckle.AspNetCore                       6.*
```

## 3. Kiến trúc

Kiến trúc phân lớp đơn giản trong **một project** Web API:

```
Client (HTML/JS, Postman...)
        │  HTTP/JSON
        ▼
┌──────────────────────┐
│  Controllers         │  Nhận request, validate, trả response
├──────────────────────┤
│  Services            │  Nghiệp vụ, kiểm tra ràng buộc, map Entity ⇄ DTO
├──────────────────────┤
│  Data (DbContext)    │  EF Core, truy cập SQL Server
└──────────────────────┘
        │
        ▼
    SQL Server
```

- **Controller** không truy cập `DbContext` trực tiếp, chỉ gọi Service.
- **Service** trả về DTO, không trả Entity ra ngoài.
- Không dùng Repository pattern riêng — `DbContext` của EF Core đã đóng vai trò Unit of Work / Repository.

## 4. Cấu trúc thư mục

```
ProductionApi/
├── Controllers/
│   ├── ItemsController.cs
│   ├── MaterialItemsController.cs
│   ├── StationsController.cs
│   └── WoConfigsController.cs
├── Services/
│   ├── Interfaces/
│   │   ├── IItemService.cs
│   │   ├── IMaterialItemService.cs
│   │   ├── IStationService.cs
│   │   └── IWoConfigService.cs
│   ├── ItemService.cs
│   ├── MaterialItemService.cs
│   ├── StationService.cs
│   └── WoConfigService.cs
├── Data/
│   ├── AppDbContext.cs
│   └── Configurations/          # IEntityTypeConfiguration<T> cho từng bảng
├── Entities/
│   ├── BaseEntity.cs
│   ├── Item.cs
│   ├── MaterialItem.cs
│   ├── Station.cs
│   └── WoConfig.cs
├── DTOs/
│   ├── Common/                  # PagedResult<T>, QueryParams
│   ├── Items/                   # ItemDto, CreateItemRequest, UpdateItemRequest
│   ├── MaterialItems/
│   ├── Stations/
│   └── WoConfigs/
├── Exceptions/
│   ├── NotFoundException.cs
│   └── ConflictException.cs
├── Middleware/
│   └── ExceptionHandlingMiddleware.cs
├── Migrations/
├── appsettings.json
├── appsettings.Development.json
└── Program.cs
```

## 5. Entities

### 5.1. BaseEntity

Mọi bảng đều có `Id`, `create_at`, `update_at` → gom vào lớp cha:

```csharp
public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UpdateAt { get; set; }
}
```

`CreateAt` / `UpdateAt` được **tự động gán** trong `AppDbContext.SaveChangesAsync()` (override), client không gửi lên.

### 5.2. Các entity

```csharp
public class Item : BaseEntity
{
    public string ItemNo { get; set; } = null!;
    public string? DwgNo { get; set; }
    public string? Description { get; set; }

    public ICollection<MaterialItem> MaterialItems { get; set; } = new List<MaterialItem>();
    public ICollection<WoConfig> WoConfigs { get; set; } = new List<WoConfig>();
}

public class MaterialItem : BaseEntity
{
    public int ItemId { get; set; }
    public string MaterialNo { get; set; } = null!;
    public decimal? Weight { get; set; }   // DECIMAL(18,6)
    public decimal? Bom { get; set; }      // DECIMAL(18,6), định mức BOM

    public Item Item { get; set; } = null!;
}

public class Station : BaseEntity
{
    public string StationCode { get; set; } = null!;
    public string StationName { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<WoConfig> WoConfigs { get; set; } = new List<WoConfig>();
}

public class WoConfig : BaseEntity
{
    public int ItemId { get; set; }
    public int StationId { get; set; }
    public decimal Time { get; set; }

    public Item Item { get; set; } = null!;
    public Station Station { get; set; } = null!;
}
```

> Cột `Item 3` trong sơ đồ gốc chưa rõ ý nghĩa nên **chưa đưa vào entity**. Bổ sung khi đã xác định.

### 5.3. Mapping tên cột

Entity dùng PascalCase theo chuẩn C#, map sang tên cột trong DB bằng Fluent API, ví dụ:

```csharp
builder.ToTable("item");
builder.Property(x => x.ItemNo).HasColumnName("Item_no").HasMaxLength(50).IsRequired();
builder.Property(x => x.CreateAt).HasColumnName("create_at");
builder.HasIndex(x => x.ItemNo).IsUnique();
```

## 6. Ràng buộc dữ liệu & quy tắc nghiệp vụ

### 6.1. Ràng buộc

| Bảng | Ràng buộc |
|---|---|
| `item` | `Item_no` bắt buộc, tối đa 50 ký tự, **duy nhất** |
| `material_item` | `Item_id` phải tồn tại; `material_no` bắt buộc; cặp (`Item_id`, `material_no`) **duy nhất**; `weight`, `bom` là số ≥ 0 |
| `station` | `station_code` bắt buộc, **duy nhất**; `station_name` bắt buộc |
| `wo_config` | `item_id`, `station_id` phải tồn tại; `time` > 0; cặp (`item_id`, `station_id`) **duy nhất** |

### 6.2. Hành vi khi xóa

| Xóa | Hành vi |
|---|---|
| `item` | **Cascade** xóa các `material_item` của item đó. Nếu item còn `wo_config` → trả **409 Conflict** (phải xóa `wo_config` trước). |
| `station` | Nếu station còn `wo_config` → trả **409 Conflict**. Khuyến nghị dùng `isactive = false` thay vì xóa. |
| `material_item` | Xóa trực tiếp. |
| `wo_config` | Xóa trực tiếp. |

Tất cả là **hard delete** (xóa vật lý). Riêng `station` có cờ `isactive` để ngưng sử dụng mà không mất dữ liệu.

### 6.3. Quy tắc khác

- Không cho tạo `wo_config` với station đang `isactive = false` → **400 Bad Request**.
- Chuỗi đầu vào được `Trim()` trước khi lưu.
- Thời gian lưu theo **UTC** (`DateTime.UtcNow`), client tự đổi sang giờ địa phương.

## 7. Quy ước API

| Quy ước | Giá trị |
|---|---|
| Base URL | `/api` |
| Định dạng | JSON, UTF-8 |
| Đặt tên JSON | camelCase (`itemNo`, `stationCode`) |
| Đặt tên route | kebab-case, số nhiều (`/api/material-items`) |
| Ngày giờ | ISO 8601 UTC (`2026-12-15T09:30:00Z`) |
| Phân trang | `page` (mặc định 1), `pageSize` (mặc định 20, tối đa 100) |
| Sắp xếp | `sortBy`, `sortDir` (`asc` / `desc`) |
| Tìm kiếm | `search` (tìm gần đúng theo các cột text chính) |

### 7.1. HTTP methods

| Method | Mục đích | Thành công |
|---|---|---|
| `GET /resource` | Danh sách (phân trang) | 200 |
| `GET /resource/{id}` | Chi tiết | 200 |
| `POST /resource` | Tạo mới | 201 + header `Location` |
| `PUT /resource/{id}` | Cập nhật toàn bộ | 200 |
| `DELETE /resource/{id}` | Xóa | 204 |

### 7.2. Định dạng lỗi

Dùng chuẩn **ProblemDetails (RFC 7807)** có sẵn trong ASP.NET Core:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "Item_no 'ITM-001' đã tồn tại.",
  "traceId": "00-abc123..."
}
```

Lỗi validation (400) có thêm `errors`:

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "ItemNo": ["The ItemNo field is required."]
  }
}
```

| Mã | Khi nào |
|---|---|
| 400 | Dữ liệu không hợp lệ / sai nghiệp vụ |
| 404 | Không tìm thấy bản ghi theo `id`, hoặc khóa ngoại không tồn tại |
| 409 | Trùng giá trị unique, hoặc xóa bản ghi đang được tham chiếu |
| 500 | Lỗi hệ thống không lường trước |

`ExceptionHandlingMiddleware` bắt `NotFoundException` → 404, `ConflictException` → 409, `DbUpdateException` vi phạm unique → 409, còn lại → 500 (không lộ stack trace ở môi trường Production).

## 8. Cấu hình

### 8.1. appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=ProductionDb;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "Cors": {
    "AllowedOrigins": [ "http://localhost:5500" ]
  },
  "Logging": {
    "LogLevel": { "Default": "Information", "Microsoft.AspNetCore": "Warning" }
  },
  "AllowedHosts": "*"
}
```

### 8.2. Program.cs (rút gọn)

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<IMaterialItemService, MaterialItemService>();
builder.Services.AddScoped<IStationService, StationService>();
builder.Services.AddScoped<IWoConfigService, WoConfigService>();

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.MapControllers();
app.Run();
```

## 9. Database migration

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate
dotnet ef database update
```

- Nếu database **đã có sẵn**, có thể dùng `dotnet ef dbcontext scaffold` để sinh entity từ DB, hoặc tạo migration rỗng làm baseline.
- Index cần tạo: unique `item.Item_no`, unique `station.station_code`, unique (`wo_config.item_id`, `wo_config.station_id`), và index trên các cột khóa ngoại.

## 10. Chạy & triển khai

**Chạy local:**

```bash
dotnet restore
dotnet run
# Swagger: https://localhost:<port>/swagger
```

**Triển khai IIS:**

1. Cài **ASP.NET Core 8.0 Hosting Bundle** trên server.
2. `dotnet publish -c Release -o ./publish`
3. Tạo site / application trên IIS trỏ tới thư mục `publish`, Application Pool đặt **No Managed Code**.
4. Cấu hình connection string qua `appsettings.Production.json` hoặc biến môi trường `ConnectionStrings__DefaultConnection`.
5. Cấp quyền cho tài khoản Application Pool truy cập SQL Server.

## 11. Ngoài phạm vi / Hướng phát triển

- Authentication & Authorization (JWT / Windows Authentication).
- Soft delete chung cho mọi bảng, audit log (ai tạo / ai sửa).
- Import / export Excel cho item và material_item.
- Unit test (xUnit) và integration test (WebApplicationFactory + DB test).
- Docker hóa, health check (`/health`), rate limiting.
