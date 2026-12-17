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
    station_cost DECIMAL(18,6) NULL,       -- giá công đoạn (VND / phút)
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

-- Kết quả tính chi phí theo item (trang BOM → Tính). Mỗi item chỉ tính 1 lần, kết quả cố định (không cập nhật).
IF OBJECT_ID('dbo.results_cost') IS NULL
CREATE TABLE dbo.results_cost (
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_results_cost PRIMARY KEY,
    item_id       INT           NOT NULL,   -- Id của item (không FK)
    material_cost DECIMAL(18,2) NULL,       -- Chi phí NVL (VND)
    labor_cost    DECIMAL(18,2) NULL,       -- Chi phí nhân công (VND)
    process_cost  DECIMAL(18,2) NULL,       -- Chi phí công đoạn (VND)
    create_at     DATETIME      NOT NULL CONSTRAINT DF_results_cost_create_at DEFAULT GETUTCDATE(),
    create_by     NVARCHAR(100) NOT NULL CONSTRAINT DF_results_cost_create_by DEFAULT N'admin', -- người tính
    CONSTRAINT UQ_results_cost_item UNIQUE (item_id)
);
GO

-- Nâng cấp DB cũ: results_cost chỉ tính 1 lần → bỏ update_at, thêm create_by (dòng cũ nhận 'admin').
IF COL_LENGTH('dbo.results_cost', 'update_at') IS NOT NULL
    ALTER TABLE dbo.results_cost DROP COLUMN update_at;
GO
IF COL_LENGTH('dbo.results_cost', 'create_by') IS NULL
    ALTER TABLE dbo.results_cost ADD create_by NVARCHAR(100) NOT NULL
        CONSTRAINT DF_results_cost_create_by DEFAULT N'admin';
GO
-- Lịch sử tính sắp xếp / lọc theo ngày tính.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_results_cost_create_at' AND object_id = OBJECT_ID('dbo.results_cost'))
    CREATE INDEX IX_results_cost_create_at ON dbo.results_cost (create_at);
GO

-- Cấu hình tính giá: giá nhân công, tỉ giá USD, % cộng thêm khi quy đổi USD (trang Cấu hình).
-- Không sửa / xóa dòng: mỗi lần đổi giá trị thêm 1 dòng mới. Giá trị hiện hành = dòng mới nhất của config_key;
-- kết quả tính dùng dòng mới nhất có create_at <= results_cost.create_at (giá trị lúc tính).
IF OBJECT_ID('dbo.system_config') IS NULL
CREATE TABLE dbo.system_config (
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_system_config PRIMARY KEY,
    config_key   NVARCHAR(50)  NOT NULL,   -- labor_rate | usd_rate | usd_markup
    config_value DECIMAL(18,6) NOT NULL,
    create_at    DATETIME      NOT NULL CONSTRAINT DF_system_config_create_at DEFAULT GETUTCDATE(), -- bắt đầu áp dụng (UTC)
    create_by    NVARCHAR(100) NOT NULL CONSTRAINT DF_system_config_create_by DEFAULT N'admin'
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_system_config_key_create_at' AND object_id = OBJECT_ID('dbo.system_config'))
    CREATE INDEX IX_system_config_key_create_at ON dbo.system_config (config_key, create_at);
GO
-- Giá trị ban đầu (đang dùng trước khi có bảng này). Chỉ thêm key chưa có → chạy lại script không ghi thêm.
INSERT INTO dbo.system_config (config_key, config_value)
SELECT v.config_key, v.config_value
FROM (VALUES
    (N'labor_rate', 1916),    -- giá nhân công (VND / phút)
    (N'usd_rate',   26266),   -- tỉ giá (VND / 1 USD)
    (N'usd_markup', 5)        -- % cộng thêm khi quy đổi USD: USD = ROUND(VND / usd_rate × (1 + 5/100), 2)
) AS v (config_key, config_value)
WHERE NOT EXISTS (SELECT 1 FROM dbo.system_config c WHERE c.config_key = v.config_key);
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

-- Nâng cấp DB cũ: thêm station.station_cost (giá công đoạn, VND / phút) và điền giá ban đầu.
-- Chỉ điền giá đúng lần thêm cột → chạy lại script không ghi đè giá đã sửa trên app.
IF COL_LENGTH('dbo.station', 'station_cost') IS NULL
BEGIN
    ALTER TABLE dbo.station ADD station_cost DECIMAL(18,6) NULL;
    EXEC (N'
    UPDATE s SET station_cost = v.cost
    FROM dbo.station s JOIN (VALUES
        (N''Metal002'', 39079.01392), (N''Metal003'', 8192.604105), (N''Metal004'', 0),
        (N''Metal005'', 6598.578799), (N''Metal006'', 27465.31847), (N''Metal007'', 9378.278994),
        (N''Metal008'', 8356.529949), (N''Metal009'', 5982.42528),  (N''Metal010'', 30484.09768),
        (N''Metal011'', 5281.079382), (N''Metal012'', 18200.98003), (N''Metal013'', 15587.11842),
        (N''Metal014'', 7980.979364), (N''Metal015'', 4328.37653),  (N''Metal016'', 5950.464247),
        (N''Metal017'', 22508.86219), (N''Metal018'', 5158.197146), (N''Metal019'', 0),
        (N''Metal020'', 13487.86293), (N''Metal021'', NULL),        (N''Metal022'', 1887.286851),
        (N''Metal023'', 8168.044527), (N''Metal024'', 9733.244332)
    ) AS v (station_code, cost) ON v.station_code = s.station_code;');
END
GO

-- ============================================================
-- Dữ liệu ban đầu: danh sách trạm sản xuất
-- station_code là duy nhất: chỉ thêm những mã chưa có,
-- nên chạy lại script nhiều lần cũng không bị trùng.
-- ============================================================
INSERT INTO dbo.station (station_code, station_name, station_cost)
SELECT v.station_code, v.station_name, v.station_cost
FROM (VALUES
    (N'Metal002', N'Laser Cutting',        39079.01392),
    (N'Metal003', N'Au-Debu',              8192.604105),
    (N'Metal004', N'MAN-Debu',             0),
    (N'Metal005', N'PEM 1',                6598.578799),
    (N'Metal006', N'Robot Bending',        27465.31847),
    (N'Metal007', N'HG5020 Bending',       9378.278994),
    (N'Metal008', N'EG4010 Bending',       8356.529949),
    (N'Metal009', N'PEM 2',                5982.42528),
    (N'Metal010', N'GunDrill Hole',        30484.09768),
    (N'Metal011', N'Beside Hole',          5281.079382),
    (N'Metal012', N'CNCPS105-02',          18200.98003),
    (N'Metal013', N'CNCPS105-01',          15587.11842),
    (N'Metal014', N'Shiage',               7980.979364),
    (N'Metal015', N'QC 1',                 4328.37653),
    (N'Metal016', N'Washing',              5950.464247),
    (N'Metal017', N'Palcoat 3796',         22508.86219),
    (N'Metal018', N'QC 2',                 5158.197146),
    (N'Metal019', N'Ware House',           0),
    (N'Metal020', N'Coil',                 13487.86293),
    (N'Metal021', N'Silvering',            NULL),        -- chưa có giá
    (N'Metal022', N'Silk Screen Printing', 1887.286851),
    (N'Metal023', N'Fiber Laser',          8168.044527),
    (N'Metal024', N'CNC SLIM5N',           9733.244332)
) AS v (station_code, station_name, station_cost)
WHERE NOT EXISTS (SELECT 1 FROM dbo.station s WHERE s.station_code = v.station_code);
GO
