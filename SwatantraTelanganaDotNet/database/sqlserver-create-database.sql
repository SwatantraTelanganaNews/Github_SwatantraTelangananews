-- Run as a SQL Server administrator before starting the API with SQL Server.
IF DB_ID(N'SwatantraTelangana') IS NULL
BEGIN
    CREATE DATABASE [SwatantraTelangana];
END;
GO
-- EF Core EnsureCreated creates the application tables on first API startup.
