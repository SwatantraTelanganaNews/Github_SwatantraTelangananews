-- Run this script in MySQL as a database administrator.
-- Replace the password before running. Tables are created automatically by EF Core on first API startup.
CREATE DATABASE IF NOT EXISTS swatantra_telangana CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER IF NOT EXISTS 'stn_user'@'localhost' IDENTIFIED BY 'CHANGE_THIS';
GRANT ALL PRIVILEGES ON swatantra_telangana.* TO 'stn_user'@'localhost';
FLUSH PRIVILEGES;

---- Run the code SQL Server

-- Swatantra Telangana News Database

IF DB_ID('SwatantraTelangana') IS NULL
BEGIN
    CREATE DATABASE SwatantraTelangana;
END
GO

USE SwatantraTelangana;
GO

-- Create application login (run once)
IF NOT EXISTS (
    SELECT 1 FROM sys.server_principals
    WHERE name = 'stn_user'
)
BEGIN
    CREATE LOGIN stn_user
    WITH PASSWORD = 'Stn@Secure2026#ChangeMe';
END
GO

-- Create database user
IF NOT EXISTS (
    SELECT 1 FROM sys.database_principals
    WHERE name = 'stn_user'
)
BEGIN
    CREATE USER stn_user FOR LOGIN stn_user;
END
GO

-- Grant permissions
ALTER ROLE db_datareader ADD MEMBER stn_user;
ALTER ROLE db_datawriter ADD MEMBER stn_user;
ALTER ROLE db_ddladmin ADD MEMBER stn_user;
GO

-- Verify
SELECT name FROM sys.databases
WHERE name = 'SwatantraTelangana';

SELECT name FROM sys.database_principals
WHERE name = 'stn_user';
GO
