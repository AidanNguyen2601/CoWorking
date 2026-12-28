-- Khởi tạo CSDL và tài khoản riêng cho ứng dụng. Chạy bằng sa bởi dịch vụ coworking-dbinit trong docker-compose,
-- mỗi lần khởi động (idempotent). Ứng dụng web KHÔNG dùng sa: chỉ dùng login coworking_app.
--
-- coworking_app = db_owner của riêng CSDL CoWorking (đủ để chạy EF Migrations, tạo user chỉ đọc cho báo cáo động
-- và Row-Level Security), không có quyền cấp máy chủ, không đọc/ghi được CSDL khác.
SET NOCOUNT ON;

-- SQL Server trả lời SELECT 1 trước khi CSDL người dùng khôi phục xong: chờ CoWorking ONLINE (tối đa ~2 phút).
DECLARE @i int = 0;
WHILE DB_ID(N'CoWorking') IS NOT NULL AND ISNULL(CONVERT(nvarchar(60), DATABASEPROPERTYEX(N'CoWorking', 'Status')), N'') <> N'ONLINE' AND @i < 60
BEGIN
    WAITFOR DELAY '00:00:02';
    SET @i += 1;
END
GO

IF DB_ID(N'CoWorking') IS NULL
BEGIN
    PRINT N'Tạo CSDL CoWorking';
    CREATE DATABASE [CoWorking];
END
GO

IF SUSER_ID(N'coworking_app') IS NULL
BEGIN
    PRINT N'Tạo login coworking_app';
    CREATE LOGIN [coworking_app] WITH PASSWORD = N'$(APP_PASSWORD)', DEFAULT_DATABASE = [CoWorking], CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;
END
ELSE
    -- Đồng bộ mật khẩu với .env (đổi APP_DB_PASSWORD rồi khởi động lại là đủ).
    ALTER LOGIN [coworking_app] WITH PASSWORD = N'$(APP_PASSWORD)';
GO

USE [CoWorking];
GO

IF DATABASE_PRINCIPAL_ID(N'coworking_app') IS NULL
    CREATE USER [coworking_app] FOR LOGIN [coworking_app];
ELSE
    ALTER USER [coworking_app] WITH LOGIN = [coworking_app];
IF IS_ROLEMEMBER(N'db_owner', N'coworking_app') = 0
    ALTER ROLE db_owner ADD MEMBER [coworking_app];
GO

PRINT N'coworking_app sẵn sàng';
