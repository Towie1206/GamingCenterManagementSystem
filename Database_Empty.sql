-- =======================================================
-- CLEAN PRODUCTION DATABASE SCHEMA: GamingCenterDB
-- Gaming Center Management System (.NET 10 WinForms + SQL Server)
--
-- Use this script when deploying for a brand-new cyber cafe:
--   - Creates all 14 tables, indexes, and constraints
--   - Seeds ONLY 1 bootstrap Admin account (admin / 123456)
--   - Contains 0 zones, 0 stations, 0 demo members, 0 demo menus
-- After running, sign in as 'admin' -> open Station Management
-- to define your own Zones, hourly rates, and batch-add your PCs.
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

-- 1. StationZone (Owner-defined machine zones & base hourly rates)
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

-- 2. ComputerStation (Owner-defined PCs, dynamically rendered on POS floorplan)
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

-- 3. AppUser (Admin, Staff, and Member accounts)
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
        CitizenId VARCHAR(12) NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        IsActive BIT NOT NULL DEFAULT 1
    );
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
        FixedPrice DECIMAL(18,2) NULL,
        DiscountRate FLOAT NOT NULL DEFAULT 0,
        StartHour INT NULL,
        EndHour INT NULL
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
        PlayCost DECIMAL(18,2) NOT NULL DEFAULT 0,
        ServiceCost DECIMAL(18,2) NOT NULL DEFAULT 0,
        TotalCost DECIMAL(18,2) NOT NULL DEFAULT 0,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Active', -- 'Active', 'Completed'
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
        PrizePool DECIMAL(18,2) NOT NULL DEFAULT 0,
        Status NVARCHAR(30) NOT NULL DEFAULT 'Upcoming', -- 'Upcoming', 'Ongoing', 'Finished'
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

-- 8. ServiceItem (F&B & Accessories Catalog)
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
        CONSTRAINT FK_SessionService_Session FOREIGN KEY (SessionId) REFERENCES GamingSession(SessionId),
        CONSTRAINT FK_SessionService_Item FOREIGN KEY (ServiceId) REFERENCES ServiceItem(ServiceId)
    );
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
        Status NVARCHAR(20) NOT NULL DEFAULT 'Pending',
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        ResolvedBy NVARCHAR(50) NULL,
        ResolvedAt DATETIME NULL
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
        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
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
        Venue NVARCHAR(200) NOT NULL DEFAULT N'Gaming Center',
        MvpScore INT NOT NULL CHECK (MvpScore > 0),
        PrizeAmount DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (PrizeAmount >= 0),
        AchievementNote NVARCHAR(255) NULL,
        AwardedDate DATE NOT NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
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
        Status NVARCHAR(20) NOT NULL DEFAULT N'Registered',
        RegisteredAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- Bootstrap Administrator Account (change password after first sign-in)
IF NOT EXISTS (SELECT 1 FROM dbo.AppUser WHERE Username = 'admin')
BEGIN
    INSERT INTO dbo.AppUser (Username, PasswordHash, FullName, Role, Balance, MemberTier, IsActive)
    VALUES ('admin', '123456', N'Cyber Owner (Admin)', 'Admin', 0, 'Standard', 1);
END
GO
