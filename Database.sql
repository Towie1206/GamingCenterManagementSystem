-- =======================================================
-- KỊCH BẢN TẠO CƠ SỞ DỮ LIỆU: GamingCenterDB
-- Đồ án: Development of a Gaming Center Management System
-- Thư viện kết nối: Microsoft.Data.SqlClient
-- =======================================================

IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'GamingCenterDB')
BEGIN
    CREATE DATABASE GamingCenterDB;
END
GO

USE GamingCenterDB;
GO

-- 1. Bảng Khu vực phòng máy (Zone)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StationZone')
BEGIN
    CREATE TABLE StationZone (
        ZoneId INT IDENTITY(1,1) PRIMARY KEY,
        ZoneName NVARCHAR(50) NOT NULL,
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
        Status NVARCHAR(30) NOT NULL DEFAULT 'Available', -- 'Available', 'InUse', 'Maintenance', 'TournamentLocked'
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
        Role NVARCHAR(20) NOT NULL DEFAULT 'Member', -- 'Admin', 'Staff', 'Member'
        Balance DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (Balance >= 0),
        MemberTier NVARCHAR(20) NOT NULL DEFAULT 'Standard', -- 'Standard', 'Silver', 'Gold'
        PhoneNumber VARCHAR(15) NULL,
        CitizenId VARCHAR(12) NULL, -- Khai báo CCCD 12 số (hoặc CMND 9 số) theo Nghị định 72/2013/NĐ-CP & 27/2018/NĐ-CP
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
        FixedPrice DECIMAL(18,2) NULL,
        DiscountRate FLOAT NOT NULL DEFAULT 0,
        StartHour INT NULL,
        EndHour INT NULL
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
        PlayCost DECIMAL(18,2) NOT NULL DEFAULT 0,
        ServiceCost DECIMAL(18,2) NOT NULL DEFAULT 0,
        TotalCost DECIMAL(18,2) NOT NULL DEFAULT 0,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Active', -- 'Active', 'Completed'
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
        PrizePool DECIMAL(18,2) NOT NULL DEFAULT 0,
        Status NVARCHAR(30) NOT NULL DEFAULT 'Upcoming', -- 'Upcoming', 'Ongoing', 'Finished'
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
        RoundNumber INT NOT NULL,
        Team1Name NVARCHAR(100) NOT NULL,
        Team2Name NVARCHAR(100) NOT NULL,
        WinnerTeamName NVARCHAR(100) NULL,
        Score NVARCHAR(20) NULL,
        AssignedStationIds NVARCHAR(100) NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Pending',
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
        Category NVARCHAR(50) NOT NULL DEFAULT N'Đồ uống',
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
        CONSTRAINT FK_SessionService_Session FOREIGN KEY (SessionId) REFERENCES GamingSession(SessionId),
        CONSTRAINT FK_SessionService_Item FOREIGN KEY (ServiceId) REFERENCES ServiceItem(ServiceId)
    );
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

-- =======================================================
-- CHÈN DỮ LIỆU MẪU BAN ĐẦU ĐỂ TEST
-- =======================================================
IF NOT EXISTS (SELECT * FROM StationZone)
BEGIN
    INSERT INTO StationZone (ZoneName, BasePricePerHour, Description) VALUES 
    (N'Dàn Standard', 10000, N'CPU i5-14400 | ASUS TUF B760 | 32GB DDR5-6400 | ASUS Dual RTX 4060Ti 8GB | Acer 27" IPS 2K 240Hz | XM1R | FL GP 108 | Somic G936 Pro | Pulsar'),
    (N'Dàn Master', 13000, N'CPU i7-14700 | ASUS TUF B760 | 64GB DDR5-6400 | ASUS TUF 4070Ti Super 16GB | AOC 27" IPS 2K 400Hz | OP1 | DareU EK108RT | HyperX Cloud 2 | FBB Japan'),
    (N'Dàn Maximum', 15000, N'CPU AMD 9800X3D | ASUS TUF B850 | 64GB DDR5-6400 CL30 | ASUS TUF 4070Ti Super 16GB | Acer 24" 0.1ms 540Hz | Razer DA V3 8K | DrunkDeer A75 Pro | Cloud 2');
END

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

IF NOT EXISTS (SELECT * FROM AppUser)
BEGIN
    INSERT INTO AppUser (Username, PasswordHash, FullName, Role, Balance, MemberTier, PhoneNumber, CitizenId, IsActive) VALUES 
    ('admin', '123456', N'Quản Lý Cyber', 'Admin', 0, 'Standard', '0981000001', '001099000001', 1),
    ('gamer01', '123456', N'Nguyễn Văn A', 'Member', 50000, 'Standard', '0981000002', '001099000002', 1),
    ('gamer02', '123456', N'Trần Thị B', 'Member', 120000, 'Silver', '0981000003', '001099000003', 1),
    ('gamer03', '123456', N'Lê Hoàng C', 'Member', 300000, 'Gold', '0981000004', '001099000004', 1);
END

IF NOT EXISTS (SELECT 1 FROM AppUser WHERE Username = 'staff01')
BEGIN
    INSERT INTO AppUser (Username, PasswordHash, FullName, Role, Balance, MemberTier, PhoneNumber, CitizenId, IsActive)
    VALUES ('staff01', '123456', N'Nhân Viên Quầy', 'Staff', 0, 'Standard', '0981000005', '001099000005', 1);
END

-- Đảm bảo dữ liệu mẫu đã có SĐT và CCCD nếu cơ sở dữ liệu đã tồn tại từ trước
IF COL_LENGTH('dbo.AppUser', 'PhoneNumber') IS NOT NULL
BEGIN
    UPDATE AppUser SET PhoneNumber = '0981000001' WHERE Username = 'admin' AND PhoneNumber IS NULL;
    UPDATE AppUser SET PhoneNumber = '0981000002' WHERE Username = 'gamer01' AND PhoneNumber IS NULL;
    UPDATE AppUser SET PhoneNumber = '0981000003' WHERE Username = 'gamer02' AND PhoneNumber IS NULL;
    UPDATE AppUser SET PhoneNumber = '0981000004' WHERE Username = 'gamer03' AND PhoneNumber IS NULL;
    UPDATE AppUser SET PhoneNumber = '0981000005' WHERE Username = 'staff01' AND PhoneNumber IS NULL;
END

IF COL_LENGTH('dbo.AppUser', 'CitizenId') IS NOT NULL
BEGIN
    UPDATE AppUser SET CitizenId = '001099000001' WHERE Username = 'admin' AND CitizenId IS NULL;
    UPDATE AppUser SET CitizenId = '001099000002' WHERE Username = 'gamer01' AND CitizenId IS NULL;
    UPDATE AppUser SET CitizenId = '001099000003' WHERE Username = 'gamer02' AND CitizenId IS NULL;
    UPDATE AppUser SET CitizenId = '001099000004' WHERE Username = 'gamer03' AND CitizenId IS NULL;
    UPDATE AppUser SET CitizenId = '001099000005' WHERE Username = 'staff01' AND CitizenId IS NULL;
END

IF NOT EXISTS (SELECT * FROM TariffPlan)
BEGIN
    INSERT INTO TariffPlan (PlanName, TariffType, FixedPrice, DiscountRate, StartHour, EndHour) VALUES 
    (N'Cước Theo Giờ Thường', 'Hourly', NULL, 0, NULL, NULL),
    (N'Gói Combo Đêm Trọn Gói', 'NightCombo', 45000, 0, 22, 6),
    (N'Gói Cước Ưu Đãi Giải Đấu Phòng Máy', 'Tournament', NULL, 0.5, NULL, NULL),
    (N'Gói Ưu Đãi Hội Viên Vàng', 'MemberTier', NULL, 0.15, NULL, NULL);
END
ELSE IF NOT EXISTS (SELECT 1 FROM TariffPlan WHERE TariffType = 'MemberTier')
BEGIN
    INSERT INTO TariffPlan (PlanName, TariffType, FixedPrice, DiscountRate, StartHour, EndHour)
    VALUES (N'Gói Ưu Đãi Hội Viên Vàng', 'MemberTier', NULL, 0.15, NULL, NULL);
END

IF NOT EXISTS (SELECT * FROM Tournament)
BEGIN
    INSERT INTO Tournament (Title, GameTitle, FormatType, PrizePool, Status, StartDate) VALUES 
    (N'Master Game Valorant Community Cup 2026', 'Valorant', 'SingleElimination', 10000000, 'Ongoing', GETDATE()),
    (N'Master Game League of Legends Cup', 'League of Legends', 'DoubleElimination', 15000000, 'Upcoming', DATEADD(day, 3, GETDATE()));
END

IF NOT EXISTS (SELECT * FROM TournamentMatch)
BEGIN
    INSERT INTO TournamentMatch (TournamentId, RoundNumber, Team1Name, Team2Name, WinnerTeamName, Score, AssignedStationIds, Status) VALUES 
    (1, 1, 'Dragon Slayer', 'Cyber Hunters', 'Dragon Slayer', '2 - 1', 'PC-06,PC-07,PC-08,PC-09,PC-10', 'Finished'),
    (1, 2, 'Dragon Slayer', 'Phoenix Gaming', NULL, '0 - 0', 'PC-06,PC-07,PC-08,PC-09,PC-10', 'Playing');
END

IF NOT EXISTS (SELECT * FROM GamingSession)
BEGIN
    INSERT INTO GamingSession (StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status) VALUES 
    (1, 2, DATEADD(hour, -4, GETDATE()), DATEADD(hour, -1, GETDATE()), 'Hourly', 24000, 15000, 39000, 'Completed'),
    (4, 3, DATEADD(hour, -3, GETDATE()), DATEADD(hour, -1, GETDATE()), 'Hourly', 24000, 20000, 44000, 'Completed'),
    (6, 4, DATEADD(hour, -8, GETDATE()), DATEADD(hour, -1, GETDATE()), 'NightCombo', 45000, 25000, 70000, 'Completed'),
    (2, 2, DATEADD(minute, -45, GETDATE()), NULL, 'Hourly', 8000, 10000, 18000, 'Active');
END

IF EXISTS (SELECT 1 FROM GamingSession WHERE StationId = 2 AND Status = 'Active')
BEGIN
    UPDATE ComputerStation
    SET Status = 'InUse'
    WHERE StationId = 2 AND Status = 'Available';
END

IF NOT EXISTS (SELECT * FROM ServiceItem)
BEGIN
    INSERT INTO ServiceItem (ServiceName, Category, UnitPrice, StockQuantity, IsActive) VALUES
    (N'Sting Dâu', N'Đồ uống', 15000, 50, 1),
    (N'Red Bull', N'Đồ uống', 20000, 40, 1),
    (N'Coca-Cola Lon', N'Đồ uống', 15000, 60, 1),
    (N'Mì Tôm Trứng Xúc Xích', N'Đồ ăn', 25000, 30, 1),
    (N'Cơm Gà Xối Mỡ', N'Đồ ăn', 45000, 20, 1),
    (N'Bánh Mì Trứng Ốp La', N'Đồ ăn', 20000, 25, 1);
END

IF NOT EXISTS (SELECT * FROM SessionService)
BEGIN
    IF EXISTS (SELECT 1 FROM GamingSession WHERE SessionId = 1)
       AND EXISTS (SELECT 1 FROM ServiceItem WHERE ServiceId = 1)
    BEGIN
        INSERT INTO SessionService (SessionId, ServiceId, Quantity, UnitPrice, TotalPrice, Note)
        VALUES (1, 1, 1, 15000, 15000, N'Dịch vụ mẫu phiên 1');
    END
END

IF NOT EXISTS (SELECT * FROM WalletTransaction)
BEGIN
    IF EXISTS (SELECT 1 FROM AppUser WHERE UserId = 2)
    BEGIN
        INSERT INTO WalletTransaction (UserId, SessionId, TransactionType, Amount, BalanceBefore, BalanceAfter, PaymentMethod, Description, CreatedByUserId)
        VALUES (2, NULL, 'TopUp', 50000, 0, 50000, N'Tiền mặt tại quầy', N'Nạp khởi tạo tài khoản hội viên', 1);
    END
END

-- 11. Bảng Nhật ký gọi nhân viên từ máy trạm (Hỗ trợ theo dõi chất lượng dịch vụ)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StaffCallLog')
BEGIN
    CREATE TABLE dbo.StaffCallLog (
        CallId INT IDENTITY(1,1) PRIMARY KEY,
        StationId INT NOT NULL,
        StationName NVARCHAR(50) NOT NULL,
        MemberUsername NVARCHAR(50) NOT NULL,
        Reason NVARCHAR(200) NOT NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Pending',
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        ResolvedBy NVARCHAR(50) NULL,
        ResolvedAt DATETIME NULL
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
        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.StationMaintenanceLog)
BEGIN
    INSERT INTO dbo.StationMaintenanceLog (StationId, StationName, MouseGear, KeyboardGear, HeadsetGear, ConditionStatus, Notes)
    VALUES
        (1, N'PC-01', N'Endgamegear XM1R', N'FL-Esport GP 108', N'Somic G936 Pro', N'Bình thường', N'Kiểm tra định kỳ Dàn Standard - hoạt động ổn định'),
        (11, N'PC-11', N'Endgamegear OP1', N'Dareu EK108RT', N'HyperX Cloud 2', N'Bình thường', N'Kiểm tra định kỳ Dàn Master - hoạt động ổn định'),
        (21, N'PC-21', N'Razer DA V3 Ultra 8K', N'DrunkDeer A75 Pro', N'HyperX Cloud 2', N'Bình thường', N'Kiểm tra định kỳ Dàn Maximum 540Hz - hoạt động ổn định');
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
        Venue NVARCHAR(200) NOT NULL DEFAULT N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)',
        MvpScore INT NOT NULL CHECK (MvpScore > 0),
        PrizeAmount DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (PrizeAmount >= 0),
        AchievementNote NVARCHAR(255) NULL,
        AwardedDate DATE NOT NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.TournamentMvp)
BEGIN
    INSERT INTO dbo.TournamentMvp (TournamentId, PlayerName, TeamName, TournamentTitle, GameTitle, Venue, MvpScore, PrizeAmount, AchievementNote, AwardedDate)
    VALUES
        (1, N'Nguyễn Minh Quân (QuanV)', N'Master Dragon', N'Master Game Valorant Community Cup Mùa 1', N'Valorant', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 985, 5000000, N'MVP Chung kết — ACS 312 | KDA 26/7/8', '2026-10-18'),
        (2, N'Trần Đức Anh (DuckA)', N'Alpha Cyber Gaming', N'Master Game LoL Championship 2026', N'League of Legends', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 940, 3000000, N'MVP Vòng Playoffs — 2 Pentakill tại dàn Maximum', '2026-10-25'),
        (NULL, N'Lê Quang Huy (HuyCS)', N'Nova Esports', N'Master Game CS2 Arena Open', N'CS2', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 910, 2000000, N'MVP Giải đấu — Rating 1.48 | 4 Clutch 1v3', '2026-11-02'),
        (NULL, N'Phạm Tuấn Kiệt (KietFC)', N'HaNoi Stars FC', N'Master Game FC Online Weekend Cup', N'FC Online', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 865, 1500000, N'Bất bại 6 trận liên tiếp tại dàn Master', '2026-11-10'),
        (1, N'Vũ Hoàng Long (LongSniper)', N'Phoenix Cyber', N'Master Game Valorant Community Cup Mùa 1', N'Valorant', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 840, 1000000, N'Top Frag Tứ kết & Bán kết', '2026-10-18');
END
GO

-- =============================================
-- 14. BẢNG ĐĂNG KÝ GIẢI ĐẤU CỘNG ĐỒNG (TournamentRegistration)
-- =============================================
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
        Status NVARCHAR(20) NOT NULL DEFAULT N'Registered',
        RegisteredAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO


