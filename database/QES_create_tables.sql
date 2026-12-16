-- Tạo bảng cho database QES (không có FOREIGN KEY, chỉ có khóa chính Id IDENTITY)
IF DB_ID('QES') IS NULL CREATE DATABASE QES;
GO
USE QES;
GO

IF OBJECT_ID('dbo.item') IS NULL
CREATE TABLE dbo.item (
    Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_item PRIMARY KEY,
    Item_no     NVARCHAR(50)  NOT NULL,
    dwg_no      NVARCHAR(50)  NULL,
    description NVARCHAR(255) NULL,
    create_at   DATETIME      NOT NULL CONSTRAINT DF_item_create_at DEFAULT GETUTCDATE(),
    update_at   DATETIME      NULL,
    CONSTRAINT UQ_item_Item_no UNIQUE (Item_no)
);
GO

IF OBJECT_ID('dbo.material_item') IS NULL
CREATE TABLE dbo.material_item (
    Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_material_item PRIMARY KEY,
    Item_id     INT            NOT NULL,   -- Id của item (không FK)
    material_no NVARCHAR(50)   NOT NULL,
    weight      DECIMAL(18,6)  NULL,
    bom         DECIMAL(18,6)  NULL,     -- định mức BOM (số)
    create_at   DATETIME       NOT NULL CONSTRAINT DF_material_item_create_at DEFAULT GETUTCDATE(),
    update_at   DATETIME       NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_material_item_Item_id' AND object_id = OBJECT_ID('dbo.material_item'))
    CREATE INDEX IX_material_item_Item_id ON dbo.material_item (Item_id);
GO

IF OBJECT_ID('dbo.station') IS NULL
CREATE TABLE dbo.station (
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_station PRIMARY KEY,
    station_code NVARCHAR(50)  NOT NULL,
    station_name NVARCHAR(100) NOT NULL,
    description  NVARCHAR(255) NULL,
    isactive     BIT           NOT NULL CONSTRAINT DF_station_isactive DEFAULT 1,
    create_at    DATETIME      NOT NULL CONSTRAINT DF_station_create_at DEFAULT GETUTCDATE(),
    update_at    DATETIME      NULL,
    CONSTRAINT UQ_station_station_code UNIQUE (station_code)
);
GO

IF OBJECT_ID('dbo.wo_config') IS NULL
CREATE TABLE dbo.wo_config (
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_wo_config PRIMARY KEY,
    item_id    INT           NOT NULL,     -- Id của item (không FK)
    station_id INT           NOT NULL,     -- Id của station (không FK)
    time       DECIMAL(10,4) NOT NULL,     -- phút
    create_at  DATETIME      NOT NULL CONSTRAINT DF_wo_config_create_at DEFAULT GETUTCDATE(),
    update_at  DATETIME      NULL,
    CONSTRAINT UQ_wo_config_item_station UNIQUE (item_id, station_id)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_wo_config_station_id' AND object_id = OBJECT_ID('dbo.wo_config'))
    CREATE INDEX IX_wo_config_station_id ON dbo.wo_config (station_id);
GO

-- Kết quả tính chi phí theo item (trang BOM → Tính). Mỗi item 1 dòng, tính lại thì cập nhật.
IF OBJECT_ID('dbo.results_cost') IS NULL
CREATE TABLE dbo.results_cost (
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_results_cost PRIMARY KEY,
    item_id       INT           NOT NULL,   -- Id của item (không FK)
    material_cost DECIMAL(18,2) NULL,       -- Chi phí NVL (VND)
    labor_cost    DECIMAL(18,2) NULL,       -- Chi phí nhân công (VND)
    process_cost  DECIMAL(18,2) NULL,       -- Chi phí công đoạn (VND)
    create_at     DATETIME      NOT NULL CONSTRAINT DF_results_cost_create_at DEFAULT GETUTCDATE(),
    update_at     DATETIME      NULL,
    CONSTRAINT UQ_results_cost_item UNIQUE (item_id)
);
GO

-- Nâng cấp DB cũ: material_item.weight DECIMAL(18,4) -> DECIMAL(18,6)
IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('dbo.material_item') AND name = 'weight' AND scale <> 6)
    ALTER TABLE dbo.material_item ALTER COLUMN weight DECIMAL(18,6) NULL;
GO

-- Nâng cấp DB cũ: material_item.bom NVARCHAR(100) -> DECIMAL(18,6)
IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id
           WHERE c.object_id = OBJECT_ID('dbo.material_item') AND c.name = 'bom' AND t.name <> 'decimal')
    ALTER TABLE dbo.material_item ALTER COLUMN bom DECIMAL(18,6) NULL;
GO

-- Một item không có 2 dòng cùng material_no
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_material_item_item_material' AND object_id = OBJECT_ID('dbo.material_item'))
    CREATE UNIQUE INDEX UQ_material_item_item_material ON dbo.material_item (Item_id, material_no);
GO

-- Nâng cấp DB cũ: wo_config.time DECIMAL(10,2) -> DECIMAL(10,4)
IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('dbo.wo_config') AND name = 'time' AND scale <> 4)
    ALTER TABLE dbo.wo_config ALTER COLUMN time DECIMAL(10,4) NOT NULL;
GO

-- ============================================================
-- Dữ liệu ban đầu: danh sách trạm sản xuất
-- station_code là duy nhất: chỉ thêm những mã chưa có,
-- nên chạy lại script nhiều lần cũng không bị trùng.
-- ============================================================
INSERT INTO dbo.station (station_code, station_name)
SELECT v.station_code, v.station_name
FROM (VALUES
    (N'Metal002', N'Laser Cutting'),
    (N'Metal003', N'Au-Debu'),
    (N'Metal004', N'MAN-Debu'),
    (N'Metal005', N'PEM 1'),
    (N'Metal006', N'Robot Bending'),
    (N'Metal007', N'HG5020 Bending'),
    (N'Metal008', N'EG4010 Bending'),
    (N'Metal009', N'PEM 2'),
    (N'Metal010', N'GunDrill Hole'),
    (N'Metal011', N'Beside Hole'),
    (N'Metal012', N'CNCPS105-02'),
    (N'Metal013', N'CNCPS105-01'),
    (N'Metal014', N'Shiage'),
    (N'Metal015', N'QC 1'),
    (N'Metal016', N'Washing'),
    (N'Metal017', N'Palcoat 3796'),
    (N'Metal018', N'QC 2'),
    (N'Metal019', N'Ware House'),
    (N'Metal020', N'Coil'),
    (N'Metal021', N'Silvering'),
    (N'Metal022', N'Silk Screen Printing'),
    (N'Metal023', N'Fiber Laser'),
    (N'Metal024', N'CNC SLIM5N')
) AS v (station_code, station_name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.station s WHERE s.station_code = v.station_code);
GO
