-- =======================================================
-- CLEAN PRODUCTION DATABASE SCHEMA: GamingCenterDB
-- Gaming Center Management System (.NET 10 WinForms + SQL Server)
--
-- Use this script when deploying for a brand-new cyber cafe:
--   - Creates all 17 tables, foreign keys, indexes, and constraints
--   - Seeds 1 bootstrap Admin account (PBKDF2-SHA256 hashed, initial password: 123456)
--   - Seeds 4 standard TariffPlan templates + blank-slate CenterSettings profile
--   - Contains 0 zones, 0 stations, 0 demo members, 0 demo menus
-- After running:
--   1. Sign in as 'admin' -> change password immediately
--   2. Click 'Center Settings' to configure your cafe name, branch, address, VietQR bank, and community links
--   3. Open 'Stations & Zones' -> create your Zones & prices -> Batch Add Stations
--
-- For quick demo/evaluation with sample 30-PC data, run Database.sql instead.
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

-- 1. StationZone (Owner-defined machine zones & base hourly rates)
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

-- 2. ComputerStation (Owner-defined PCs, dynamically rendered on POS floorplan)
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

-- 3. AppUser (Admin, Staff, and Member accounts — PBKDF2-SHA256 hashed passwords)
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
        CitizenId VARCHAR(12) NULL,
        LoyaltyPoints INT NOT NULL DEFAULT 0 CHECK (LoyaltyPoints >= 0),
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        IsActive BIT NOT NULL DEFAULT 1
    );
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

-- 4. TariffPlan (Flexible hourly, combo, tournament, and member-tier pricing plans)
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

-- 5. GamingSession
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GamingSession')
BEGIN
    CREATE TABLE GamingSession (
        SessionId INT IDENTITY(1,1) PRIMARY KEY,
        StationId INT NOT NULL,
        UserId INT NULL,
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

-- 6. Tournament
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

-- 7. TournamentMatch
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

-- 8. ServiceItem (F&B & Accessories Catalog)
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

-- 9. SessionService (F&B line items per session)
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

-- 10. WalletTransaction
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

-- 11. StaffCallLog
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

-- 12. StationMaintenanceLog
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

-- 13. TournamentMvp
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

-- 14. TournamentRegistration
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

-- 15. CenterSettings (White-label cafe branding, VietQR bank account, community links & policies)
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

-- 16. ShiftHandoverLog (Persisted shift closure & cash drawer reconciliation history)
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

-- 17. AuditLog (Security & sensitive-operation audit trail for Admin review)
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

-- Default blank-slate CenterSettings row (owner customizes via 'Center Settings' after first sign-in)
IF NOT EXISTS (SELECT 1 FROM dbo.CenterSettings WHERE SettingId = 1)
BEGIN
    INSERT INTO dbo.CenterSettings (
        SettingId, CenterName, BranchName, Address, Hotline,
        BankBin, BankName, BankAccountNumber, BankAccountName,
        ZaloGroupUrl, FanpageUrl, DefaultVatPercent,
        HappyHourEnabled, HappyHourStartHour, HappyHourEndHour, HappyHourDiscountPercent
    )
    VALUES (
        1, N'Cyber Gaming Center', N'Main Branch', N'High-Tech Park, Hanoi', N'',
        '970422', N'MBBank', NULL, N'CYBER GAMING CENTER',
        NULL, NULL, 8.00,
        1, 23, 11, 40.00
    );
END
GO

-- Standard TariffPlan templates (owner can edit or add custom plans in FormBilling)
IF NOT EXISTS (SELECT 1 FROM dbo.TariffPlan)
BEGIN
    INSERT INTO dbo.TariffPlan (PlanName, TariffType, FixedPrice, DiscountRate, StartHour, EndHour) VALUES
    (N'Standard Hourly Rate', 'Hourly', NULL, 0, NULL, NULL),
    (N'Overnight Flat Combo', 'NightCombo', 45000, 0, 22, 6),
    (N'Tournament 50% Rate', 'Tournament', NULL, 0.5, NULL, NULL),
    (N'Member Tier Discount', 'MemberTier', NULL, 0.15, NULL, NULL);
END
GO

-- Bootstrap Administrator Account (PBKDF2-SHA256 hashed; default initial password: 123456 — change on first sign-in)
IF NOT EXISTS (SELECT 1 FROM dbo.AppUser WHERE Username = 'admin')
BEGIN
    INSERT INTO dbo.AppUser (Username, PasswordHash, FullName, Role, Balance, MemberTier, IsActive)
    VALUES ('admin', 'PBKDF2$100000$HT2Fz9/BeAfQTzMqnZjP/g==$RC7XFM/ytaI/u/f0Orj5uog92dHVeXzV4++U/PcRN9M=', N'Cyber Administrator', 'Admin', 0, 'Standard', 1);
END
GO
