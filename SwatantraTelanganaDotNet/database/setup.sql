-- Run this script in MySQL as a database administrator.
-- Replace the password before running. Tables are created automatically by EF Core on first API startup.
CREATE DATABASE IF NOT EXISTS swatantra_telangana CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER IF NOT EXISTS 'stn_user'@'localhost' IDENTIFIED BY 'CHANGE_THIS';
GRANT ALL PRIVILEGES ON swatantra_telangana.* TO 'stn_user'@'localhost';
FLUSH PRIVILEGES;
