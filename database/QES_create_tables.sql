-- Tạo bảng cho database QES (không có FOREIGN KEY, chỉ có khóa chính Id IDENTITY)
-- Index lọc của station_cost_history cần QUOTED_IDENTIFIER / ANSI_NULLS ON (sqlcmd mặc định QUOTED_IDENTIFIER OFF).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF DB_ID('QES') IS NULL CREATE DATABASE QES;
GO
USE QES;
GO

-- Một mã item có thể có nhiều phiên bản (revision 1, 2, ...). Item đã tính (có results_cost) không sửa nữa:
-- upload lại mã đó → thêm phiên bản mới. Upload luôn ghi vào phiên bản mới nhất.
IF OBJECT_ID('dbo.item') IS NULL
CREATE TABLE dbo.item (
    Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_item PRIMARY KEY,
    Item_no     NVARCHAR(50)  NOT NULL,
    revision    INT           NOT NULL CONSTRAINT DF_item_revision DEFAULT 1,   -- phiên bản của mã item: 1, 2, ...
    dwg_no      NVARCHAR(50)  NULL,
    description NVARCHAR(255) NULL,
    create_at   DATETIME      NOT NULL CONSTRAINT DF_item_create_at DEFAULT GETUTCDATE(),
    update_at   DATETIME      NULL,
    CONSTRAINT UQ_item_Item_no_revision UNIQUE (Item_no, revision)
);
GO

-- Nâng cấp DB cũ: thêm cột revision (item đang có = phiên bản 1), đổi ràng buộc duy nhất (Item_no) → (Item_no, revision).
-- Code mới đọc cột revision: chạy script trước khi chép code mới.
IF COL_LENGTH('dbo.item', 'revision') IS NULL
    ALTER TABLE dbo.item ADD revision INT NOT NULL CONSTRAINT DF_item_revision DEFAULT 1;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_item_Item_no_revision' AND object_id = OBJECT_ID('dbo.item'))
    ALTER TABLE dbo.item ADD CONSTRAINT UQ_item_Item_no_revision UNIQUE (Item_no, revision);
GO
-- Bỏ ràng buộc / unique index cũ chỉ trên Item_no (tên tùy cách tạo DB: UQ_item_Item_no, IX_item_Item_no...).
DECLARE @drop NVARCHAR(MAX) = N'';
SELECT @drop += CASE WHEN i.is_unique_constraint = 1
        THEN N'ALTER TABLE dbo.item DROP CONSTRAINT ' + QUOTENAME(i.name) + N'; '
        ELSE N'DROP INDEX ' + QUOTENAME(i.name) + N' ON dbo.item; ' END
FROM sys.indexes i
WHERE i.object_id = OBJECT_ID('dbo.item') AND i.is_unique = 1 AND i.is_primary_key = 0
  AND NOT EXISTS (SELECT 1 FROM sys.index_columns ic
                  JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                  WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND c.name <> 'Item_no');
EXEC (@drop);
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

-- Giá công đoạn (VND / phút) của từng trạm, lưu cả lịch sử: mỗi lần đổi giá thêm 1 dòng, không sửa / xóa dòng.
-- is_activate = 1: giá đang áp dụng (mỗi trạm tối đa 1 dòng, UQ_station_cost_history_active); đổi giá thì dòng cũ về 0.
-- create_at: thời điểm bắt đầu áp dụng; giá áp dụng đến create_at của dòng kế tiếp cùng trạm.
-- Trạm không có dòng is_activate = 1 → chưa có giá.
IF OBJECT_ID('dbo.station_cost_history') IS NULL
CREATE TABLE dbo.station_cost_history (
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_station_cost_history PRIMARY KEY,
    station_id   INT            NOT NULL,   -- Id của station (không FK)
    station_cost DECIMAL(28,16) NOT NULL,   -- VND / phút, lưu đủ số lẻ (vd. 6598.57879924141)
    is_activate  BIT            NOT NULL CONSTRAINT DF_station_cost_history_is_activate DEFAULT 1,
    create_at    DATETIME       NOT NULL CONSTRAINT DF_station_cost_history_create_at DEFAULT GETUTCDATE(), -- bắt đầu áp dụng (UTC)
    create_by    NVARCHAR(100)  NOT NULL CONSTRAINT DF_station_cost_history_create_by DEFAULT N'admin'      -- người đổi giá
);
GO
-- Tra giá lúc tính (dòng mới nhất có create_at <= thời điểm tính) và trang Lịch sử giá.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_station_cost_history_station_create_at' AND object_id = OBJECT_ID('dbo.station_cost_history'))
    CREATE INDEX IX_station_cost_history_station_create_at ON dbo.station_cost_history (station_id, create_at);
GO
-- Mỗi trạm tối đa 1 giá đang áp dụng: hai lần đổi giá cùng lúc thì một lần bị chặn.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_station_cost_history_active' AND object_id = OBJECT_ID('dbo.station_cost_history'))
    CREATE UNIQUE INDEX UQ_station_cost_history_active ON dbo.station_cost_history (station_id) WHERE is_activate = 1;
GO

-- Nâng cấp DB cũ: giá công đoạn chuyển từ cột station.station_cost sang station_cost_history rồi xóa cột cũ.
-- Mỗi giá khác NULL thành dòng đầu tiên (đang áp dụng) của trạm. Không biết giá đã áp dụng từ lúc nào
-- → lấy station.create_at (gần đúng). Một transaction: lỗi giữa chừng thì không chép, không xóa gì.
-- Sau bước này bản code cũ (còn đọc station.station_cost) không chạy được nữa: dừng app trước, chép code mới sau.
IF COL_LENGTH('dbo.station', 'station_cost') IS NOT NULL
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    EXEC (N'
    INSERT INTO dbo.station_cost_history (station_id, station_cost, is_activate, create_at, create_by)
    SELECT s.Id, s.station_cost, 1, s.create_at, N''admin''
    FROM dbo.station s
    WHERE s.station_cost IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.station_cost_history h WHERE h.station_id = s.Id);');
    ALTER TABLE dbo.station DROP COLUMN station_cost;
    COMMIT TRANSACTION;
END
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
    calc_data     NVARCHAR(MAX) NULL,       -- JSON dữ liệu lúc tính (cấu hình, giá công đoạn + thời gian từng trạm, vật tư + đơn giá)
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
-- Dữ liệu lúc tính (JSON) để xem lại kết quả đúng như lúc tính dù sau đó đổi giá / cấu hình / thời gian.
-- Dòng tính trước khi có cột để NULL: trang kết quả dựng lại từ lịch sử giá công đoạn / cấu hình.
IF COL_LENGTH('dbo.results_cost', 'calc_data') IS NULL
    ALTER TABLE dbo.results_cost ADD calc_data NVARCHAR(MAX) NULL;
GO
-- Lịch sử tính sắp xếp / lọc theo ngày tính.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_results_cost_create_at' AND object_id = OBJECT_ID('dbo.results_cost'))
    CREATE INDEX IX_results_cost_create_at ON dbo.results_cost (create_at);
GO

-- Cấu hình tính giá: giá nhân công, tỉ giá USD, % cộng thêm khi quy đổi USD (trang Cấu hình).
-- Không sửa / xóa dòng: mỗi lần đổi giá trị thêm 1 dòng mới. Giá trị hiện hành = dòng mới nhất của config_key;
-- giá trị lúc tính được chép vào results_cost.calc_data (kết quả cũ chưa có calc_data: dòng mới nhất có create_at <= results_cost.create_at).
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

-- ============================================================
-- Dữ liệu ban đầu: danh sách trạm sản xuất + giá công đoạn ban đầu (VND / phút, station_cost_history)
-- station_code là duy nhất: chỉ thêm những mã chưa có, nên chạy lại script nhiều lần cũng không bị trùng.
-- Giá ban đầu chỉ ghi cho trạm vừa thêm, hoặc cho mọi trạm khi bảng lịch sử giá còn trống
-- (DB mới / DB cũ chưa từng có giá); không ghi đè giá đã đổi trên app.
-- ============================================================
-- Bước chuyển giá ở trên lỗi (SSMS chạy tiếp sau lỗi) → cột cũ còn, lịch sử giá còn trống: dừng, không ghi giá ban đầu
-- (sẽ chặn mất giá thật khi chạy lại). Sửa lỗi rồi chạy lại cả script.
IF COL_LENGTH('dbo.station', 'station_cost') IS NOT NULL
BEGIN
    RAISERROR(N'Chưa chuyển được giá từ station.station_cost sang station_cost_history (xem lỗi ở trên): bỏ qua dữ liệu ban đầu. Sửa lỗi rồi chạy lại script.', 16, 1);
    RETURN;
END
DECLARE @seed TABLE (
    station_code NVARCHAR(50)  COLLATE DATABASE_DEFAULT NOT NULL PRIMARY KEY,
    station_name NVARCHAR(100) COLLATE DATABASE_DEFAULT NOT NULL,
    station_cost DECIMAL(28,16) NULL
);
INSERT INTO @seed (station_code, station_name, station_cost) VALUES
    (N'Metal002', N'Laser Cutting',        39079.01392),
    (N'Metal003', N'Au-Debu',              8192.604105),
    (N'Metal004', N'MAN-Debu',             0),
    (N'Metal005', N'PEM 1',                6598.57879924141),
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
    (N'Metal024', N'CNC SLIM5N',           9733.244332);

-- Bảng lịch sử giá còn trống (trước khi thêm trạm) → DB mới hoặc DB cũ chưa từng có giá: ghi giá ban đầu cho mọi trạm.
DECLARE @noCostYet BIT = CASE WHEN EXISTS (SELECT 1 FROM dbo.station_cost_history) THEN 0 ELSE 1 END;
DECLARE @added TABLE (Id INT NOT NULL PRIMARY KEY);

INSERT INTO dbo.station (station_code, station_name)
OUTPUT inserted.Id INTO @added (Id)
SELECT v.station_code, v.station_name
FROM @seed v
-- COLLATE DATABASE_DEFAULT: cột station_code có thể khác collation mặc định của DB (DB đổi collation sau khi tạo bảng).
WHERE NOT EXISTS (SELECT 1 FROM dbo.station s WHERE s.station_code COLLATE DATABASE_DEFAULT = v.station_code);

-- Áp dụng từ = station.create_at (trạm vừa thêm: lúc chạy script). is_activate, create_by lấy mặc định (1, 'admin').
INSERT INTO dbo.station_cost_history (station_id, station_cost, create_at)
SELECT s.Id, v.station_cost, s.create_at
FROM dbo.station s
JOIN @seed v ON v.station_code = s.station_code COLLATE DATABASE_DEFAULT
WHERE v.station_cost IS NOT NULL
  AND (@noCostYet = 1 OR s.Id IN (SELECT Id FROM @added))
  AND NOT EXISTS (SELECT 1 FROM dbo.station_cost_history h WHERE h.station_id = s.Id);
GO
