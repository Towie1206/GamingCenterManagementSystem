-- =======================================================
-- KỊCH BẢN TẠO CƠ SỞ DỮ LIỆU MẪU (DEMO): GamingCenterDB
-- Phần mềm Quản lý Phòng Máy Thương Mại (CyberPOS)
-- Thư viện kết nối: Microsoft.Data.SqlClient (.NET 10)
-- Lưu ý: Mật khẩu tài khoản mẫu đã được băm PBKDF2-SHA256
--         (100,000 vòng lặp, salt 16 byte), KHÔNG lưu văn bản thuần.
--         Mật khẩu kiểm thử mẫu: 123456 (đổi sau khi đăng nhập).
-- =======================================================

IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'GamingCenterDB')
BEGIN
    CREATE DATABASE GamingCenterDB;
END
GO

USE GamingCenterDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Bảng Khu vực phòng máy (StationZone)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StationZone')
BEGIN
    CREATE TABLE StationZone (
        ZoneId INT IDENTITY(1,1) PRIMARY KEY,
        ZoneName NVARCHAR(50) NOT NULL UNIQUE,
        BasePricePerHour DECIMAL(18,2) NOT NULL CHECK (BasePricePerHour > 0),
        Description NVARCHAR(255) NULL
    );
END
GO

-- 2. Bảng Máy trạm (ComputerStation)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ComputerStation')
BEGIN
    CREATE TABLE ComputerStation (
        StationId INT IDENTITY(1,1) PRIMARY KEY,
        StationName NVARCHAR(50) NOT NULL UNIQUE,
        ZoneId INT NOT NULL,
        IpAddress VARCHAR(45) NOT NULL,
        Status NVARCHAR(30) NOT NULL DEFAULT 'Available'
            CHECK (Status IN ('Available', 'InUse', 'Maintenance', 'TournamentLocked')),
        CONSTRAINT FK_Station_Zone FOREIGN KEY (ZoneId) REFERENCES StationZone(ZoneId)
    );
END
GO

-- 3. Bảng Người dùng / Hội viên (AppUser)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AppUser')
BEGIN
    CREATE TABLE AppUser (
        UserId INT IDENTITY(1,1) PRIMARY KEY,
        Username NVARCHAR(50) NOT NULL UNIQUE,
        PasswordHash NVARCHAR(255) NOT NULL,
        FullName NVARCHAR(100) NOT NULL,
        Role NVARCHAR(20) NOT NULL DEFAULT 'Member'
            CHECK (Role IN ('Admin', 'Staff', 'Member')),
        Balance DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (Balance >= 0),
        MemberTier NVARCHAR(20) NOT NULL DEFAULT 'Standard'
            CHECK (MemberTier IN ('Standard', 'Silver', 'Gold')),
        PhoneNumber VARCHAR(15) NULL,
        CitizenId VARCHAR(12) NULL, -- Khai báo CCCD 12 số (hoặc CMND 9 số) theo Nghị định 72/2013/NĐ-CP & 27/2018/NĐ-CP
        LoyaltyPoints INT NOT NULL DEFAULT 0 CHECK (LoyaltyPoints >= 0),
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        IsActive BIT NOT NULL DEFAULT 1
    );
END
GO

IF COL_LENGTH('dbo.AppUser', 'IsActive') IS NULL
BEGIN
    ALTER TABLE dbo.AppUser
    ADD IsActive BIT NOT NULL CONSTRAINT DF_AppUser_IsActive DEFAULT 1;
END
GO

IF COL_LENGTH('dbo.AppUser', 'PhoneNumber') IS NULL
BEGIN
    ALTER TABLE dbo.AppUser
    ADD PhoneNumber VARCHAR(15) NULL;
END
GO

IF COL_LENGTH('dbo.AppUser', 'CitizenId') IS NULL
BEGIN
    ALTER TABLE dbo.AppUser
    ADD CitizenId VARCHAR(12) NULL;
END
GO

IF COL_LENGTH('dbo.AppUser', 'LoyaltyPoints') IS NULL
BEGIN
    ALTER TABLE dbo.AppUser
    ADD LoyaltyPoints INT NOT NULL CONSTRAINT DF_AppUser_LoyaltyPoints DEFAULT 0 WITH VALUES;
END
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UQ_AppUser_PhoneNumber' AND object_id = OBJECT_ID('dbo.AppUser'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UQ_AppUser_PhoneNumber
    ON dbo.AppUser (PhoneNumber)
    WHERE PhoneNumber IS NOT NULL;
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UQ_AppUser_CitizenId' AND object_id = OBJECT_ID('dbo.AppUser'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UQ_AppUser_CitizenId
    ON dbo.AppUser (CitizenId)
    WHERE CitizenId IS NOT NULL;
END
GO

-- 4. Bảng Gói cước (TariffPlan)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TariffPlan')
BEGIN
    CREATE TABLE TariffPlan (
        PlanId INT IDENTITY(1,1) PRIMARY KEY,
        PlanName NVARCHAR(100) NOT NULL,
        TariffType NVARCHAR(50) NOT NULL, -- 'Hourly', 'NightCombo', 'Tournament', 'MemberTier'
        FixedPrice DECIMAL(18,2) NULL CHECK (FixedPrice IS NULL OR FixedPrice >= 0),
        DiscountRate FLOAT NOT NULL DEFAULT 0 CHECK (DiscountRate >= 0 AND DiscountRate <= 1),
        StartHour INT NULL CHECK (StartHour IS NULL OR (StartHour >= 0 AND StartHour <= 23)),
        EndHour INT NULL CHECK (EndHour IS NULL OR (EndHour >= 0 AND EndHour <= 23))
    );
END
GO

-- 5. Bảng Phiên chơi (GamingSession)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GamingSession')
BEGIN
    CREATE TABLE GamingSession (
        SessionId INT IDENTITY(1,1) PRIMARY KEY,
        StationId INT NOT NULL,
        UserId INT NULL, -- NULL nếu là khách vãng lai
        StartTime DATETIME NOT NULL DEFAULT GETDATE(),
        EndTime DATETIME NULL,
        TariffType NVARCHAR(50) NOT NULL,
        PlayCost DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (PlayCost >= 0),
        ServiceCost DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (ServiceCost >= 0),
        TotalCost DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (TotalCost >= 0),
        Status NVARCHAR(20) NOT NULL DEFAULT 'Active'
            CHECK (Status IN ('Active', 'Completed')),
        CONSTRAINT FK_Session_Station FOREIGN KEY (StationId) REFERENCES ComputerStation(StationId),
        CONSTRAINT FK_Session_User FOREIGN KEY (UserId) REFERENCES AppUser(UserId)
    );
END
GO

-- 6. Bảng Giải đấu Phòng Máy (Tournament)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Tournament')
BEGIN
    CREATE TABLE Tournament (
        TournamentId INT IDENTITY(1,1) PRIMARY KEY,
        Title NVARCHAR(150) NOT NULL,
        GameTitle NVARCHAR(100) NOT NULL,
        FormatType NVARCHAR(50) NOT NULL DEFAULT 'SingleElimination',
        PrizePool DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (PrizePool >= 0),
        Status NVARCHAR(30) NOT NULL DEFAULT 'Upcoming'
            CHECK (Status IN ('Upcoming', 'Ongoing', 'Finished')),
        StartDate DATETIME NOT NULL
    );
END
GO

-- 7. Bảng Trận đấu giải (TournamentMatch)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TournamentMatch')
BEGIN
    CREATE TABLE TournamentMatch (
        MatchId INT IDENTITY(1,1) PRIMARY KEY,
        TournamentId INT NOT NULL,
        RoundNumber INT NOT NULL CHECK (RoundNumber > 0),
        Team1Name NVARCHAR(100) NOT NULL,
        Team2Name NVARCHAR(100) NOT NULL,
        WinnerTeamName NVARCHAR(100) NULL,
        Score NVARCHAR(20) NULL,
        AssignedStationIds NVARCHAR(100) NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Pending'
            CHECK (Status IN ('Pending', 'Playing', 'Finished')),
        CONSTRAINT FK_Match_Tournament FOREIGN KEY (TournamentId) REFERENCES Tournament(TournamentId)
    );
END
GO

-- 8. Bảng Danh mục dịch vụ F&B & Phụ kiện (ServiceItem)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ServiceItem')
BEGIN
    CREATE TABLE ServiceItem (
        ServiceId INT IDENTITY(1,1) PRIMARY KEY,
        ServiceName NVARCHAR(100) NOT NULL UNIQUE,
        Category NVARCHAR(50) NOT NULL DEFAULT N'Drinks',
        UnitPrice DECIMAL(18,2) NOT NULL CHECK (UnitPrice >= 0),
        StockQuantity INT NOT NULL DEFAULT 0 CHECK (StockQuantity >= 0),
        IsActive BIT NOT NULL DEFAULT 1
    );
END
GO

-- 9. Bảng Chi tiết dịch vụ theo phiên chơi (SessionService)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SessionService')
BEGIN
    CREATE TABLE SessionService (
        SessionServiceId INT IDENTITY(1,1) PRIMARY KEY,
        SessionId INT NOT NULL,
        ServiceId INT NOT NULL,
        Quantity INT NOT NULL CHECK (Quantity > 0),
        UnitPrice DECIMAL(18,2) NOT NULL CHECK (UnitPrice >= 0),
        TotalPrice DECIMAL(18,2) NOT NULL CHECK (TotalPrice >= 0),
        OrderedAt DATETIME NOT NULL DEFAULT GETDATE(),
        Note NVARCHAR(255) NULL,
        OrderStatus NVARCHAR(20) NOT NULL DEFAULT N'Pending'
            CHECK (OrderStatus IN ('Pending', 'Served', 'Cancelled')),
        CONSTRAINT FK_SessionService_Session FOREIGN KEY (SessionId) REFERENCES GamingSession(SessionId),
        CONSTRAINT FK_SessionService_Item FOREIGN KEY (ServiceId) REFERENCES ServiceItem(ServiceId)
    );
END
GO

IF COL_LENGTH('dbo.SessionService', 'OrderStatus') IS NULL
BEGIN
    ALTER TABLE dbo.SessionService
    ADD OrderStatus NVARCHAR(20) NOT NULL CONSTRAINT DF_SessionService_OrderStatus DEFAULT N'Served' WITH VALUES;
END
GO

-- 10. Bảng Lịch sử giao dịch ví hội viên (WalletTransaction)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WalletTransaction')
BEGIN
    CREATE TABLE WalletTransaction (
        TransactionId INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL,
        SessionId INT NULL,
        TransactionType NVARCHAR(30) NOT NULL, -- 'TopUp', 'SessionPayment', 'Refund', 'Adjustment'
        Amount DECIMAL(18,2) NOT NULL CHECK (Amount > 0),
        BalanceBefore DECIMAL(18,2) NOT NULL CHECK (BalanceBefore >= 0),
        BalanceAfter DECIMAL(18,2) NOT NULL CHECK (BalanceAfter >= 0),
        PaymentMethod NVARCHAR(50) NULL,
        Description NVARCHAR(255) NULL,
        CreatedByUserId INT NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_WalletTx_User FOREIGN KEY (UserId) REFERENCES AppUser(UserId) ON DELETE CASCADE,
        CONSTRAINT FK_WalletTx_Session FOREIGN KEY (SessionId) REFERENCES GamingSession(SessionId),
        CONSTRAINT FK_WalletTx_CreatedBy FOREIGN KEY (CreatedByUserId) REFERENCES AppUser(UserId)
    );
END
GO

-- 11. Bảng Nhật ký gọi nhân viên từ máy trạm (StaffCallLog)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StaffCallLog')
BEGIN
    CREATE TABLE dbo.StaffCallLog (
        CallId INT IDENTITY(1,1) PRIMARY KEY,
        StationId INT NOT NULL,
        StationName NVARCHAR(50) NOT NULL,
        MemberUsername NVARCHAR(50) NOT NULL,
        Reason NVARCHAR(200) NOT NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Pending'
            CHECK (Status IN ('Pending', 'Acknowledged', 'Resolved')),
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        ResolvedBy NVARCHAR(50) NULL,
        ResolvedAt DATETIME NULL,
        CONSTRAINT FK_StaffCallLog_Station FOREIGN KEY (StationId) REFERENCES dbo.ComputerStation(StationId)
    );
END
GO

-- 12. Bảng Nhật ký bảo trì & kiểm kê linh kiện Gear máy trạm (StationMaintenanceLog)
IF OBJECT_ID('dbo.StationMaintenanceLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.StationMaintenanceLog (
        StationId INT PRIMARY KEY,
        StationName NVARCHAR(50) NOT NULL,
        MouseGear NVARCHAR(100) NOT NULL,
        KeyboardGear NVARCHAR(100) NOT NULL,
        HeadsetGear NVARCHAR(100) NOT NULL,
        ConditionStatus NVARCHAR(50) NOT NULL,
        Notes NVARCHAR(255) NULL,
        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_StationMaintenance_Station FOREIGN KEY (StationId) REFERENCES dbo.ComputerStation(StationId)
    );
END
GO

-- 13. Bảng Vinh danh tuyển thủ MVP giải đấu phòng máy (TournamentMvp)
IF OBJECT_ID('dbo.TournamentMvp', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.TournamentMvp (
        EntryId INT IDENTITY(1,1) PRIMARY KEY,
        TournamentId INT NULL,
        PlayerName NVARCHAR(100) NOT NULL,
        TeamName NVARCHAR(100) NOT NULL,
        TournamentTitle NVARCHAR(150) NOT NULL,
        GameTitle NVARCHAR(100) NOT NULL,
        Venue NVARCHAR(200) NOT NULL DEFAULT N'Cyber Gaming Center - Main Branch',
        MvpScore INT NOT NULL CHECK (MvpScore > 0),
        PrizeAmount DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (PrizeAmount >= 0),
        AchievementNote NVARCHAR(255) NULL,
        AwardedDate DATE NOT NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_TournamentMvp_Tournament FOREIGN KEY (TournamentId) REFERENCES dbo.Tournament(TournamentId)
    );
END
GO

-- 14. Bảng Đăng ký giải đấu cộng đồng (TournamentRegistration)
IF OBJECT_ID('dbo.TournamentRegistration', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.TournamentRegistration (
        RegistrationId INT IDENTITY(1,1) PRIMARY KEY,
        TournamentId INT NOT NULL,
        UserId INT NULL,
        Username NVARCHAR(50) NOT NULL,
        PlayerFullName NVARCHAR(100) NOT NULL,
        TeamName NVARCHAR(100) NOT NULL,
        ContactPhone NVARCHAR(20) NULL,
        Note NVARCHAR(255) NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT N'Registered'
            CHECK (Status IN ('Registered', 'Approved', 'Cancelled')),
        RegisteredAt DATETIME NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_TournamentReg_Tournament FOREIGN KEY (TournamentId) REFERENCES dbo.Tournament(TournamentId),
        CONSTRAINT FK_TournamentReg_User FOREIGN KEY (UserId) REFERENCES dbo.AppUser(UserId)
    );
END
GO

-- 15. Bảng Cấu hình Thương hiệu Quán Net & Thanh toán VietQR (CenterSettings)
IF OBJECT_ID('dbo.CenterSettings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CenterSettings (
        SettingId INT PRIMARY KEY CHECK (SettingId = 1),
        CenterName NVARCHAR(100) NOT NULL,
        BranchName NVARCHAR(100) NULL,
        Address NVARCHAR(200) NULL,
        Hotline NVARCHAR(30) NULL,
        BankBin VARCHAR(10) NOT NULL DEFAULT '970422',
        BankName NVARCHAR(50) NOT NULL DEFAULT N'MBBank',
        BankAccountNumber VARCHAR(30) NULL,
        BankAccountName NVARCHAR(100) NULL,
        ZaloGroupUrl NVARCHAR(255) NULL,
        FanpageUrl NVARCHAR(255) NULL,
        DefaultVatPercent DECIMAL(5,2) NOT NULL DEFAULT 8.00 CHECK (DefaultVatPercent >= 0 AND DefaultVatPercent <= 20),
        HappyHourEnabled BIT NOT NULL DEFAULT 1,
        HappyHourStartHour INT NOT NULL DEFAULT 23 CHECK (HappyHourStartHour >= 0 AND HappyHourStartHour <= 23),
        HappyHourEndHour INT NOT NULL DEFAULT 11 CHECK (HappyHourEndHour >= 0 AND HappyHourEndHour <= 23),
        HappyHourDiscountPercent DECIMAL(5,2) NOT NULL DEFAULT 40.00 CHECK (HappyHourDiscountPercent >= 0 AND HappyHourDiscountPercent <= 90),
        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- 16. Bảng Lịch sử Bàn giao ca & Đối soát két thu ngân (ShiftHandoverLog)
IF OBJECT_ID('dbo.ShiftHandoverLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ShiftHandoverLog (
        HandoverId INT IDENTITY(1,1) PRIMARY KEY,
        HandoverTime DATETIME NOT NULL DEFAULT GETDATE(),
        ShiftName NVARCHAR(60) NOT NULL,
        CashierUserId INT NULL,
        CashierName NVARCHAR(100) NOT NULL,
        ReceiverName NVARCHAR(100) NULL,
        CompletedSessionCount INT NOT NULL DEFAULT 0 CHECK (CompletedSessionCount >= 0),
        ActiveSessionCount INT NOT NULL DEFAULT 0 CHECK (ActiveSessionCount >= 0),
        PlayRevenue DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (PlayRevenue >= 0),
        ServiceRevenue DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (ServiceRevenue >= 0),
        WalletTopUpCashReceived DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalletTopUpCashReceived >= 0),
        WalletTopUpCashDrawer DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalletTopUpCashDrawer >= 0),
        WalletTopUpTransfer DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalletTopUpTransfer >= 0),
        WalletTopUpPromoBonus DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalletTopUpPromoBonus >= 0),
        WalkInCashRevenue DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalkInCashRevenue >= 0),
        ExpectedCash DECIMAL(18,2) NOT NULL DEFAULT 0,
        ActualCash DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (ActualCash >= 0),
        Variance DECIMAL(18,2) NOT NULL DEFAULT 0,
        StatusLabel NVARCHAR(30) NOT NULL DEFAULT N'Balanced',
        Notes NVARCHAR(500) NULL,
        CONSTRAINT FK_ShiftHandoverLog_Cashier FOREIGN KEY (CashierUserId) REFERENCES dbo.AppUser(UserId) ON DELETE SET NULL
    );
END
GO

-- 17. Bảng Nhật ký hệ thống & Bảo mật (AuditLog)
IF OBJECT_ID('dbo.AuditLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLog (
        AuditId INT IDENTITY(1,1) PRIMARY KEY,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        ActorUserId INT NULL,
        ActorUsername NVARCHAR(50) NOT NULL,
        ActorRole NVARCHAR(20) NOT NULL DEFAULT N'System',
        ActionType NVARCHAR(50) NOT NULL,
        TargetEntity NVARCHAR(100) NULL,
        TargetId NVARCHAR(50) NULL,
        Details NVARCHAR(500) NOT NULL,
        Severity NVARCHAR(20) NOT NULL DEFAULT N'Info'
            CHECK (Severity IN ('Info', 'Warning', 'Critical')),
        CONSTRAINT FK_AuditLog_Actor FOREIGN KEY (ActorUserId) REFERENCES dbo.AppUser(UserId) ON DELETE SET NULL
    );
END
GO

-- Bổ sung khóa ngoại an toàn cho CSDL cũ đã tạo từ phiên bản trước
IF OBJECT_ID('dbo.FK_StaffCallLog_Station', 'F') IS NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.StaffCallLog sc WHERE NOT EXISTS (SELECT 1 FROM dbo.ComputerStation cs WHERE cs.StationId = sc.StationId))
BEGIN
    ALTER TABLE dbo.StaffCallLog
    ADD CONSTRAINT FK_StaffCallLog_Station FOREIGN KEY (StationId) REFERENCES dbo.ComputerStation(StationId);
END
GO

IF OBJECT_ID('dbo.FK_StationMaintenance_Station', 'F') IS NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.StationMaintenanceLog sm WHERE NOT EXISTS (SELECT 1 FROM dbo.ComputerStation cs WHERE cs.StationId = sm.StationId))
BEGIN
    ALTER TABLE dbo.StationMaintenanceLog
    ADD CONSTRAINT FK_StationMaintenance_Station FOREIGN KEY (StationId) REFERENCES dbo.ComputerStation(StationId);
END
GO

IF OBJECT_ID('dbo.FK_TournamentMvp_Tournament', 'F') IS NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.TournamentMvp m WHERE m.TournamentId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Tournament t WHERE t.TournamentId = m.TournamentId))
BEGIN
    ALTER TABLE dbo.TournamentMvp
    ADD CONSTRAINT FK_TournamentMvp_Tournament FOREIGN KEY (TournamentId) REFERENCES dbo.Tournament(TournamentId);
END
GO

IF OBJECT_ID('dbo.FK_TournamentReg_Tournament', 'F') IS NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.TournamentRegistration r WHERE NOT EXISTS (SELECT 1 FROM dbo.Tournament t WHERE t.TournamentId = r.TournamentId))
BEGIN
    ALTER TABLE dbo.TournamentRegistration
    ADD CONSTRAINT FK_TournamentReg_Tournament FOREIGN KEY (TournamentId) REFERENCES dbo.Tournament(TournamentId);
END
GO

IF OBJECT_ID('dbo.FK_TournamentReg_User', 'F') IS NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.TournamentRegistration r WHERE r.UserId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.AppUser u WHERE u.UserId = r.UserId))
BEGIN
    ALTER TABLE dbo.TournamentRegistration
    ADD CONSTRAINT FK_TournamentReg_User FOREIGN KEY (UserId) REFERENCES dbo.AppUser(UserId);
END
GO

-- =======================================================
-- CHÈN DỮ LIỆU MẪU BAN ĐẦU ĐỂ KIỂM THỬ & TRÌNH DIỄN
-- =======================================================

IF NOT EXISTS (SELECT 1 FROM dbo.CenterSettings WHERE SettingId = 1)
BEGIN
    INSERT INTO dbo.CenterSettings (
        SettingId, CenterName, BranchName, Address, Hotline,
        BankBin, BankName, BankAccountNumber, BankAccountName,
        ZaloGroupUrl, FanpageUrl, DefaultVatPercent,
        HappyHourEnabled, HappyHourStartHour, HappyHourEndHour, HappyHourDiscountPercent
    )
    VALUES (
        1, N'Cyber Gaming Center', N'Main Branch', N'High-Tech Park, Hanoi', N'1900 0000',
        '970422', N'MBBank', '0868888888', N'CYBER GAMING CENTER',
        N'https://zalo.me/cyber-gaming-center', N'https://fb.com/cyber-gaming-center', 8.00,
        1, 23, 11, 40.00
    );
END
GO

IF NOT EXISTS (SELECT * FROM StationZone)
BEGIN
    INSERT INTO StationZone (ZoneName, BasePricePerHour, Description) VALUES
    (N'Standard Zone', 10000, N'CPU i5-14400 | 32GB DDR5 | RTX 4060Ti 8GB | 27" IPS 2K 240Hz'),
    (N'Master Zone', 13000, N'CPU i7-14700 | 64GB DDR5 | RTX 4070Ti Super 16GB | 27" IPS 2K 400Hz'),
    (N'Maximum Zone', 15000, N'CPU AMD 9800X3D | 64GB DDR5 | RTX 4070Ti Super 16GB | 24" 540Hz');
END
GO

IF NOT EXISTS (SELECT * FROM ComputerStation)
BEGIN
    INSERT INTO ComputerStation (StationName, ZoneId, IpAddress, Status) VALUES
    -- Dàn Standard (Zone 1 - 10K/h)
    ('PC-01', 1, '192.168.1.101', 'Available'),
    ('PC-02', 1, '192.168.1.102', 'InUse'),
    ('PC-03', 1, '192.168.1.103', 'Available'),
    ('PC-04', 1, '192.168.1.104', 'Available'),
    ('PC-05', 1, '192.168.1.105', 'Available'),
    ('PC-06', 1, '192.168.1.106', 'Available'),
    ('PC-07', 1, '192.168.1.107', 'Available'),
    ('PC-08', 1, '192.168.1.108', 'Available'),
    ('PC-09', 1, '192.168.1.109', 'Available'),
    ('PC-10', 1, '192.168.1.110', 'Available'),
    -- Dàn Master (Zone 2 - 13K/h)
    ('PC-11', 2, '192.168.1.111', 'Available'),
    ('PC-12', 2, '192.168.1.112', 'Available'),
    ('PC-13', 2, '192.168.1.113', 'Available'),
    ('PC-14', 2, '192.168.1.114', 'Available'),
    ('PC-15', 2, '192.168.1.115', 'Available'),
    ('PC-16', 2, '192.168.1.116', 'Available'),
    ('PC-17', 2, '192.168.1.117', 'Available'),
    ('PC-18', 2, '192.168.1.118', 'Available'),
    ('PC-19', 2, '192.168.1.119', 'Available'),
    ('PC-20', 2, '192.168.1.120', 'Available'),
    -- Dàn Maximum (Zone 3 - 15K/h)
    ('PC-21', 3, '192.168.1.121', 'Available'),
    ('PC-22', 3, '192.168.1.122', 'Available'),
    ('PC-23', 3, '192.168.1.123', 'Available'),
    ('PC-24', 3, '192.168.1.124', 'Available'),
    ('PC-25', 3, '192.168.1.125', 'Available'),
    ('PC-26', 3, '192.168.1.126', 'Available'),
    ('PC-27', 3, '192.168.1.127', 'Available'),
    ('PC-28', 3, '192.168.1.128', 'Available'),
    ('PC-29', 3, '192.168.1.129', 'Available'),
    ('PC-30', 3, '192.168.1.130', 'Available');
END
GO

-- Tài khoản mẫu sử dụng hàm băm PBKDF2-SHA256 (mật khẩu mẫu kiểm thử: 123456)
IF NOT EXISTS (SELECT * FROM AppUser)
BEGIN
    INSERT INTO AppUser (Username, PasswordHash, FullName, Role, Balance, MemberTier, PhoneNumber, CitizenId, IsActive) VALUES
    ('admin',   'PBKDF2$100000$HT2Fz9/BeAfQTzMqnZjP/g==$RC7XFM/ytaI/u/f0Orj5uog92dHVeXzV4++U/PcRN9M=', N'Cyber Administrator', 'Admin', 0, 'Standard', '0981000001', '001099000001', 1),
    ('gamer01', 'PBKDF2$100000$XeYyDCDB1u4BKcoL+kWsvQ==$9TAZhTvTJuFHdZ2dimtzMXvbLQo1AwiEC4LGfTlLp5s=', N'Nguyen Van A',  'Member', 50000, 'Standard', '0981000002', '001099000002', 1),
    ('gamer02', 'PBKDF2$100000$GhmiISxHmIzd2z2ktYJqCw==$4TB39DR0u01NDCC38OSoIVe8eHEy1ANyyA7pixkgIAM=', N'Tran Thi B',    'Member', 120000, 'Silver', '0981000003', '001099000003', 1),
    ('gamer03', 'PBKDF2$100000$B3EK5+jpt+VtaeVzrmq+OA==$/eXIqO9Vu9rtOqSbR38cG3i8OKYd+3gur7BAeQZuCLg=', N'Le Hoang C',    'Member', 300000, 'Gold', '0981000004', '001099000004', 1);
END
GO

IF NOT EXISTS (SELECT 1 FROM AppUser WHERE Username = 'staff01')
BEGIN
    INSERT INTO AppUser (Username, PasswordHash, FullName, Role, Balance, MemberTier, PhoneNumber, CitizenId, IsActive)
    VALUES ('staff01', 'PBKDF2$100000$AuxirSAHv8qwTmc6IXd/nw==$QKNbpf7NMkZzEJq6Uy/NI0wLvToAD4SbJVItew6zfQ0=', N'Counter Cashier', 'Staff', 0, 'Standard', '0981000005', '001099000005', 1);
END
GO

-- Nâng cấp tự động mật khẩu cũ dạng văn bản thuần '123456' (nếu DB tạo từ bản cũ) sang PBKDF2-SHA256
UPDATE AppUser SET PasswordHash = 'PBKDF2$100000$HT2Fz9/BeAfQTzMqnZjP/g==$RC7XFM/ytaI/u/f0Orj5uog92dHVeXzV4++U/PcRN9M=' WHERE Username = 'admin'   AND PasswordHash = '123456';
UPDATE AppUser SET PasswordHash = 'PBKDF2$100000$XeYyDCDB1u4BKcoL+kWsvQ==$9TAZhTvTJuFHdZ2dimtzMXvbLQo1AwiEC4LGfTlLp5s=' WHERE Username = 'gamer01' AND PasswordHash = '123456';
UPDATE AppUser SET PasswordHash = 'PBKDF2$100000$GhmiISxHmIzd2z2ktYJqCw==$4TB39DR0u01NDCC38OSoIVe8eHEy1ANyyA7pixkgIAM=' WHERE Username = 'gamer02' AND PasswordHash = '123456';
UPDATE AppUser SET PasswordHash = 'PBKDF2$100000$B3EK5+jpt+VtaeVzrmq+OA==$/eXIqO9Vu9rtOqSbR38cG3i8OKYd+3gur7BAeQZuCLg=' WHERE Username = 'gamer03' AND PasswordHash = '123456';
UPDATE AppUser SET PasswordHash = 'PBKDF2$100000$AuxirSAHv8qwTmc6IXd/nw==$QKNbpf7NMkZzEJq6Uy/NI0wLvToAD4SbJVItew6zfQ0=' WHERE Username = 'staff01' AND PasswordHash = '123456';
GO

-- Đảm bảo dữ liệu mẫu đã có SĐT và CCCD nếu cơ sở dữ liệu đã tồn tại từ trước
IF COL_LENGTH('dbo.AppUser', 'PhoneNumber') IS NOT NULL
BEGIN
    UPDATE AppUser SET PhoneNumber = '0981000001' WHERE Username = 'admin' AND PhoneNumber IS NULL;
    UPDATE AppUser SET PhoneNumber = '0981000002' WHERE Username = 'gamer01' AND PhoneNumber IS NULL;
    UPDATE AppUser SET PhoneNumber = '0981000003' WHERE Username = 'gamer02' AND PhoneNumber IS NULL;
    UPDATE AppUser SET PhoneNumber = '0981000004' WHERE Username = 'gamer03' AND PhoneNumber IS NULL;
    UPDATE AppUser SET PhoneNumber = '0981000005' WHERE Username = 'staff01' AND PhoneNumber IS NULL;
END
GO

IF COL_LENGTH('dbo.AppUser', 'CitizenId') IS NOT NULL
BEGIN
    UPDATE AppUser SET CitizenId = '001099000001' WHERE Username = 'admin' AND CitizenId IS NULL;
    UPDATE AppUser SET CitizenId = '001099000002' WHERE Username = 'gamer01' AND CitizenId IS NULL;
    UPDATE AppUser SET CitizenId = '001099000003' WHERE Username = 'gamer02' AND CitizenId IS NULL;
    UPDATE AppUser SET CitizenId = '001099000004' WHERE Username = 'gamer03' AND CitizenId IS NULL;
    UPDATE AppUser SET CitizenId = '001099000005' WHERE Username = 'staff01' AND CitizenId IS NULL;
END
GO

IF NOT EXISTS (SELECT * FROM TariffPlan)
BEGIN
    INSERT INTO TariffPlan (PlanName, TariffType, FixedPrice, DiscountRate, StartHour, EndHour) VALUES
    (N'Standard Hourly Rate', 'Hourly', NULL, 0, NULL, NULL),
    (N'Overnight Flat Combo', 'NightCombo', 45000, 0, 22, 6),
    (N'Tournament 50% Rate', 'Tournament', NULL, 0.5, NULL, NULL),
    (N'Member Tier Discount', 'MemberTier', NULL, 0.15, NULL, NULL);
END
ELSE IF NOT EXISTS (SELECT 1 FROM TariffPlan WHERE TariffType = 'MemberTier')
BEGIN
    INSERT INTO TariffPlan (PlanName, TariffType, FixedPrice, DiscountRate, StartHour, EndHour)
    VALUES (N'Member Tier Discount', 'MemberTier', NULL, 0.15, NULL, NULL);
END
GO

IF NOT EXISTS (SELECT * FROM Tournament)
BEGIN
    INSERT INTO Tournament (Title, GameTitle, FormatType, PrizePool, Status, StartDate) VALUES
    (N'Valorant Community Cup 2026', 'Valorant', 'SingleElimination', 10000000, 'Ongoing', GETDATE()),
    (N'League of Legends Weekend Cup', 'League of Legends', 'DoubleElimination', 15000000, 'Upcoming', DATEADD(day, 3, GETDATE()));
END
GO

IF NOT EXISTS (SELECT * FROM TournamentMatch)
BEGIN
    INSERT INTO TournamentMatch (TournamentId, RoundNumber, Team1Name, Team2Name, WinnerTeamName, Score, AssignedStationIds, Status) VALUES
    (1, 1, 'Dragon Slayer', 'Cyber Hunters', 'Dragon Slayer', '2 - 1', 'PC-06,PC-07,PC-08,PC-09,PC-10', 'Finished'),
    (1, 2, 'Dragon Slayer', 'Phoenix Gaming', NULL, '0 - 0', NULL, 'Pending');
END
GO

IF NOT EXISTS (SELECT * FROM GamingSession)
BEGIN
    INSERT INTO GamingSession (StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status) VALUES
    (1, 2, DATEADD(hour, -4, GETDATE()), DATEADD(hour, -1, GETDATE()), 'Hourly', 30000, 15000, 45000, 'Completed'),
    (4, 3, DATEADD(hour, -3, GETDATE()), DATEADD(hour, -1, GETDATE()), 'Hourly', 20000, 20000, 40000, 'Completed'),
    (6, 4, DATEADD(hour, -8, GETDATE()), DATEADD(hour, -1, GETDATE()), 'NightCombo', 45000, 25000, 70000, 'Completed'),
    (2, 2, DATEADD(minute, -45, GETDATE()), NULL, 'Hourly', 8000, 10000, 18000, 'Active');
END
GO

IF EXISTS (SELECT 1 FROM GamingSession WHERE StationId = 2 AND Status = 'Active')
BEGIN
    UPDATE ComputerStation
    SET Status = 'InUse'
    WHERE StationId = 2 AND Status = 'Available';
END
GO

IF NOT EXISTS (SELECT * FROM ServiceItem)
BEGIN
    INSERT INTO ServiceItem (ServiceName, Category, UnitPrice, StockQuantity, IsActive) VALUES
    (N'Sting Strawberry', N'Drinks', 15000, 50, 1),
    (N'Red Bull', N'Drinks', 20000, 40, 1),
    (N'Coca-Cola Can', N'Drinks', 15000, 60, 1),
    (N'Instant Noodles w/ Egg & Sausage', N'Food', 25000, 30, 1),
    (N'Crispy Chicken Rice', N'Food', 45000, 20, 1),
    (N'Omelette Banh Mi', N'Food', 20000, 25, 1);
END
GO

IF NOT EXISTS (SELECT * FROM SessionService)
BEGIN
    IF EXISTS (SELECT 1 FROM GamingSession WHERE SessionId = 1)
       AND EXISTS (SELECT 1 FROM ServiceItem WHERE ServiceId = 1)
    BEGIN
        INSERT INTO SessionService (SessionId, ServiceId, Quantity, UnitPrice, TotalPrice, Note)
        VALUES (1, 1, 1, 15000, 15000, N'Sample service order for session 1');
    END
END
GO

IF NOT EXISTS (SELECT * FROM WalletTransaction)
BEGIN
    IF EXISTS (SELECT 1 FROM AppUser WHERE UserId = 2)
    BEGIN
        INSERT INTO WalletTransaction (UserId, SessionId, TransactionType, Amount, BalanceBefore, BalanceAfter, PaymentMethod, Description, CreatedByUserId)
        VALUES (2, NULL, 'TopUp', 50000, 0, 50000, N'Cash at Counter', N'Initial member wallet top-up', 1);
    END
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.StationMaintenanceLog)
BEGIN
    INSERT INTO dbo.StationMaintenanceLog (StationId, StationName, MouseGear, KeyboardGear, HeadsetGear, ConditionStatus, Notes)
    VALUES
        (1, N'PC-01', N'Endgamegear XM1R', N'FL-Esport GP 108', N'Somic G936 Pro', N'Normal', N'Routine Standard Zone inspection - operating normally'),
        (11, N'PC-11', N'Endgamegear OP1', N'Dareu EK108RT', N'HyperX Cloud 2', N'Normal', N'Routine Master Zone inspection - operating normally'),
        (21, N'PC-21', N'Razer DA V3 Ultra 8K', N'DrunkDeer A75 Pro', N'HyperX Cloud 2', N'Normal', N'Routine Maximum Zone 540Hz inspection - operating normally');
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.TournamentMvp)
BEGIN
    INSERT INTO dbo.TournamentMvp (TournamentId, PlayerName, TeamName, TournamentTitle, GameTitle, Venue, MvpScore, PrizeAmount, AchievementNote, AwardedDate)
    VALUES
        (1, N'Nguyen Minh Quan (QuanV)', N'Dragon Slayer', N'Valorant Community Cup Season 1', N'Valorant', N'Cyber Gaming Center - Main Branch', 985, 5000000, N'Grand Finals MVP - ACS 312 | KDA 26/7/8', '2026-10-18'),
        (2, N'Tran Duc Anh (DuckA)', N'Alpha Cyber Gaming', N'League of Legends Championship 2026', N'League of Legends', N'Cyber Gaming Center - Main Branch', 940, 3000000, N'Playoffs MVP - 2 Pentakills', '2026-10-25'),
        (NULL, N'Le Quang Huy (HuyCS)', N'Nova Esports', N'CS2 Arena Open', N'CS2', N'Cyber Gaming Center - Main Branch', 910, 2000000, N'Tournament MVP - Rating 1.48 | 4x 1v3 Clutches', '2026-11-02'),
        (NULL, N'Pham Tuan Kiet (KietFC)', N'Stars FC', N'FC Online Weekend Cup', N'FC Online', N'Cyber Gaming Center - Main Branch', 865, 1500000, N'Undefeated 6-match win streak', '2026-11-10'),
        (1, N'Vu Hoang Long (LongSniper)', N'Phoenix Cyber', N'Valorant Community Cup Season 1', N'Valorant', N'Cyber Gaming Center - Main Branch', 840, 1000000, N'Quarterfinals & Semifinals Top Fragger', '2026-10-18');
END
GO
