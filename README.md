# CyberPOS — Gaming Center Management System

**CyberPOS — Gaming Center Management System** is a commercial Windows desktop POS application designed for end-to-end management of any modern cyber cafe or esports gaming lounge.

Built on **.NET 10 (Windows Forms)** with **Microsoft SQL Server** (`Microsoft.Data.SqlClient 7.1.1`) and an automatic **Offline Fallback** engine, every part of a cafe — **brand name, branch, address, VietQR bank account, Zalo/Fanpage community QR links, VAT rate, Happy Hours policy, machine zones, hourly rates, PC stations, F&B catalog, member accounts, and tournaments** — is **100% owner-configurable and database-driven**, ready to be deployed for any gaming center without editing source code.

---

## 1. Architecture & Tech Stack

### Tech Stack
- **Language & Framework:** C#, `.NET 10` (`net10.0-windows`), Windows Forms.
- **Database:** Microsoft SQL Server (`GamingCenterDB`), `Microsoft.Data.SqlClient 7.1.1`, with two idempotent setup scripts (17 normalized tables, Foreign Keys, `CHECK`/`UNIQUE` constraints, and **PBKDF2-SHA256** hashed seed passwords — zero plaintext passwords):
  - [Database_Empty.sql](Database_Empty.sql): Clean production schema (all 17 tables + 1 bootstrap PBKDF2-hashed `admin` account + 4 standard `TariffPlan` templates + blank-slate `CenterSettings`, **0 pre-seeded PCs/zones**) for setting up a brand-new cafe from scratch.
  - [Database.sql](Database.sql): Full schema plus an optional 30-PC sample dataset (3 sample zones, 30 sample stations, sample F&B menu, members, and tournaments) for instant demo and evaluation.
- **Integrations & Branding:**
  - **White-Label Cafe Settings, DB Backup/Restore & Audit Control Center (`FormCenterSettingsDialog`, `CenterProfileService`, `DatabaseMaintenanceService`, `DBAuditLog`):** Owners customize cafe name, branch, address, hotline, VietQR bank BIN/account, Zalo/Fanpage community URLs, default VAT %, and Happy Hours window/discount (`dbo.CenterSettings`) — immediately reflected across the POS header, Client HUD, live billing, thermal receipts, deposit receipts, shift handover reports, VietQR codes, Community QR codes, tournament reports, and AI Advisor prompts — plus Admin-only SQL Server `.bak` Backup/Verify/Restore and embedded Audit Log review.
  - `QRCoder 1.8.1`: dynamic **EMVCo Napas247 (VietQR)** payloads with CRC16-CCITT checksums using each owner's configured bank account, plus dynamic Community QR dialogs.
  - **Google Gemini REST API** (`HttpClient` + `System.Text.Json`): supports `gemini-2.5-flash` (default), `gemini-2.0-flash`, and `gemini-2.5-pro`, grounded in live center metrics and configured zones with automatic offline analytical fallback.
  - **Application Identity:** Custom multi-resolution Windows icon ([Assets/mastergame.ico](GamingCenterManagementSystem/Assets/mastergame.ico), `AppIconFactory`) applied across all forms and the Windows taskbar.
- **Automated Testing:** `xUnit 2.9.3` — **483 automated tests** covering unit logic, OOP tariffs, security/RBAC, white-label config, audit logging, SQL backup/verify, F&B order queue, and WinForms STA UI suites in `GamingCenterManagementSystem.Tests` (0 warnings, 0 errors).

### 3-Tier Architecture
1. **Presentation Layer (WinForms UI):**
   - **Admin & Cashier Console (POS):** Unified **Light Slate POS** theme via `UiThemeHelper` (`#0F172A` slim header, `#F1F5F9` canvas, `#FFFFFF` cards/grids, `#1D4ED8` primary brand accent, custom GDI+ rounded station cards with dynamic multi-zone color palettes).
   - **Player Station Client (`FormClientDashboard`):** Dedicated **Dark Charcoal Gaming Launcher** interface separated from back-office cashier tools.
2. **Business Logic, OOP & Configurable Engines:**
   - **White-Label Cafe Profile (`Models/CenterProfile.cs`, `FormCenterSettingsDialog`):** Persists cafe identity, VietQR bank account, community links, VAT, and Happy Hours configuration to `dbo.CenterSettings` (with local JSON cache fallback) and broadcasts live updates via `CenterProfileService.OnProfileChanged`.
   - **Dynamic Station & Zone Management (`FormStation`, `FormBatchAddStationsDialog`):** Cafe owners define any number of **Zones** (`dbo.StationZone`) with custom names, hardware specs, and base hourly rates, then add **PC Stations** (`dbo.ComputerStation`) individually or via **Batch Add Stations** (auto-generating sequential station names and IPv4 addresses into SQL Server).
   - **Polymorphic Tariff & Combo Engine (`OOP/TariffCalculatorBase`, `dbo.TariffPlan`):**
     - `HourlyTariff`: per-hour billing based on each zone's configured `BasePricePerHour` (minimum billable increment of 0.1 hour / 6 minutes), dynamically honoring edited `TariffPlan` discounts and active Happy Hours.
     - `NightComboTariff`: flat-rate overnight combo with configurable price/window from `dbo.TariffPlan` and automatic overtime hourly billing outside the combo window.
     - `MemberTierTariff`: tiered member loyalty discounts (`Standard`, `Silver`, `Gold`).
     - `TournamentTariff`: configurable discounted rate for esports tournament matches.
     - **Dynamic Happy Hours Engine (`HappyHourPricingEngine`):** Reads live start/end hours and discount % directly from `CenterProfileService.Current` (`dbo.CenterSettings`) and feeds real checkout (`CloseStationSession`), POS estimates (`Form1`), player HUD (`FormClientDashboard`), and revenue reports (`FormRevenueReport`).
   - **Tiered Wallet Deposit Promotions & Loyalty Points (`DepositPromotionEngine`, `LoyaltyReward`):** Configurable deposit bonus tiers (`+20%` / `+50%` / `+100%`) separating real cash received from promo bonus credit in `WalletTransaction`, paired with tier-multiplied Loyalty Points (`Standard` 1.0x, `Silver` 1.5x, `Gold` 2.0x) redeemable directly into wallet balance (`dbo.AppUser.LoyaltyPoints`).
   - **Security, Audit Trail & Legal Compliance:**
     - **PBKDF2-SHA256** password hashing (100,000 iterations, 16-byte random salt, constant-time comparison) seeded directly in SQL scripts, with automatic legacy-hash upgrade on login.
     - **Strict Code-Level Role-Based Access Control (RBAC):** Enforced both in UI navigation and inside every form/action handler (`Admin`, `Staff`, `Member`).
     - **System Audit Log (`dbo.AuditLog`, `DBAuditLog`, `FormAuditLogDialog`):** Automatically records logins, failed logins, wallet top-ups, loyalty redemptions, session checkouts, tariff/pricing/settings edits, account lock/unlock, counter password resets, F&B order approvals/cancellations, shift closures, and DB backup/restore operations with CSV export.
     - **Hardened Self-Recovery (`FormAccountRecoveryDialog`) & Counter Password Reset (`FormMember`):** Blocks unauthenticated password recovery for `Admin`/`Staff` accounts, masks sensitive digits on lookup, and provides RBAC-checked counter password resets (Staff cannot reset Admin) with `Critical` audit entries.
     - Vietnamese phone & 9/12-digit Citizen ID (CCCD/CMND) validation and uniqueness constraints (Decree 72/2013/NĐ-CP & 27/2018/NĐ-CP).
3. **Data Access Layer (DAL):** Implements `IRepository<T>` across `DBStation`, `DBUser`, `DBBilling`, and `DBTournament`, alongside dedicated `DBAuditLog`, `DBShiftHandover`, and `DatabaseMaintenanceService`, using strictly typed `SqlParameter`s (zero `AddWithValue`), ordinal `SqlDataReader` getters with `IsDBNull` guards, `SqlTransaction` with `WITH (UPDLOCK, HOLDLOCK)` for multi-table atomic workflows, and SQL persistence across all 17 tables with automatic offline fallback.

---

## 2. Team Roles (5 Members)

| Member | Role & Owned Modules | Key Components |
| :--- | :--- | :--- |
| **Nguyen Cong Bang** | **Team Lead (Leader)** — Core Architecture, White-Label Cafe Settings, Audit Log & DB Backup/Restore, POS Dashboard & App Icon, F&B Order Queue, Client Dashboard, Gemini AI Advisor, Remote Control, 2-Way Chat, VietQR, Shift Handover History, SQL Config, Batch Station Setup, Community Tournament Workflow | `Form1`, `FormLogin`, `FormCenterSettingsDialog`, `FormAuditLogDialog`, `FormFnBOrderQueueDialog`, `DBAuditLog`, `DBShiftHandover`, `DatabaseMaintenanceService`, `CenterProfile`, `FormClientDashboard`, `FormClientDashboard.Tournaments`, `FormBatchAddStationsDialog`, `FormAiAdvisorDialog`, `CyberAiAdvisorService`, `FormStationRemoteControl`, `StationRemoteControlService`, `FormCashierChatHub`, `StationChatService`, `VietQrHelper`, `FormShiftHandoverDialog`, `FormSqlConfigDialog`, `FormTournamentRegistrationsDialog`, `Database.cs`, `UiThemeHelper`, `AppIconFactory` |
| **Hoang Van** | **Station & Infrastructure** — Station & Zone CRUD, Safe Station Transfer, SQL Gear Maintenance Logs, Hybrid Network Ping Scanner, Happy Hours Engine | `FormStation`, `DBStation`, `FormStationMaintenance`, `FormStationNetworkScanDialog`, `StationNetworkHealth`, `HappyHourPricingEngine` |
| **Phung Khac Khoi** | **Billing, F&B & Revenue** — Session Checkout, F&B Catalog & Stock Control, F&B Combos, Thermal POS Receipts, Shift Revenue Analytics & GDI+ Charts | `FormBilling`, `DBBilling`, `FormOrderServiceDialog`, `ServiceComboManager`, `FormPosThermalReceiptDialog`, `ThermalReceiptFormatter`, `FormRevenueReport` |
| **Do Trong Kien** | **Esports Tournaments** — Tournament & Match Management, Automated Next-Round Pairing (with BYE handling), Dynamic Zone/Cluster Station Locking, Prize Pool Reports, SQL MVP Leaderboard | `FormTournament`, `DBTournament`, `TournamentStationManager`, `FormTournamentLeaderboard`, `FormTournamentPrizeReportDialog`, `TournamentPrizeService` |
| **Nguyen Thanh Nam** | **Members & Community** — Member CRUD, Tiered Deposit Promotions (+500K/+1M/+2M Quick Buttons), Deposit Receipts, Wallet Ledger & Top 5 Rankings, OTP Account Recovery, Community QR Dialog | `FormMember`, `DBUser`, `DepositPromotionEngine`, `FormDepositReceiptDialog`, `FormAccountRecoveryDialog`, `AccountRecoveryService`, `FormCommunityQrDialog` |

---

## 3. Role-Based Access Control (RBAC) Matrix

Access permissions are enforced in **both navigation UI and form/business-logic handlers**:

| Role | Default Test Account | Password (PBKDF2 Hashed) | Permitted Scope | Restricted Scope |
| :--- | :---: | :---: | :--- | :--- |
| **Administrator (`Admin`)** | `admin` | `123456` | Full control: White-Label **Cafe Settings**, **SQL Backup/Restore (`.bak`)** & **Audit Log** (`FormCenterSettingsDialog`, `FormAuditLogDialog`), Station & Zone pricing/CRUD/Batch Add, Billing/Tariffs/F&B Catalog & Revenue Reports (`FormBilling`), F&B Order Queue, Member Management & Counter Password Reset (all roles), Loyalty Redemption, Tournaments (including delete), Shift Handover + SQL History, Remote Control, Chat Hub, AI Advisor, hidden SQL Config (`Ctrl+Shift+S`) | — |
| **Cashier (`Staff`)** | `staff01` | `123456` | Floor POS operations (open/close/thermal receipt/order F&B/transfer/maintenance), F&B Order Queue (`FormFnBOrderQueueDialog`), Station monitoring + Gear Maintenance + Ping Scan, Member CRUD/top-up/loyalty redeem/lock & Counter Password Reset for non-Admin accounts, Tournament match & registration operations, Cashier Chat Hub, Remote Control, Shift Handover + History, AI Advisor | Blocked from `FormBilling` (revenue/tariff/F&B stock config), `FormCenterSettingsDialog` (cafe branding, VietQR bank config, SQL Backup/Restore), `FormAuditLogDialog`, adding/editing/deleting Zones & PCs in `FormStation`, deleting tournaments, and editing/locking/resetting/escalating `Admin` accounts |
| **Member (`Member`)** | `gamer01` (Standard)<br>`gamer02` (Silver)<br>`gamer03` (Gold) | `123456` | Player Client Launcher (`FormClientDashboard`): real-time HUD (synced with Happy Hours), Game Hub, in-seat F&B ordering with live Vietnamese order status, VietQR top-up, live cashier chat, community tournament registration, password change, OTP self-recovery | Blocked from `Form1` POS controls and all Admin/Staff back-office forms (including `FormFnBOrderQueueDialog`, `FormShiftHandoverDialog`, `FormAuditLogDialog`, `FormCenterSettingsDialog`) |

---

## 4. Key Features

### White-Label Cafe Branding, DB Maintenance & Audit Center (`FormCenterSettingsDialog`, `FormAuditLogDialog`, `FormStation`, `FormBatchAddStationsDialog`)
- **One-Click Cafe Customization:** Configure cafe name, branch, address, hotline, VietQR receiving bank account (15 Vietnamese bank presets + custom BIN), Zalo/Fanpage community QR links, default POS VAT %, and Happy Hours discount rules in SQL Server (`dbo.CenterSettings`).
- **In-App SQL Server Backup & Restore (`DatabaseMaintenanceService`):** Admin-only `.bak` full `COPY_ONLY` database backup, `RESTORE VERIFYONLY` integrity check (including SQL Server-side file validation via `xp_fileexist` when running unelevated), and two-step confirmed `SINGLE_USER` -> `RESTORE WITH REPLACE` -> `MULTI_USER` restore.
- **Security Audit Log (`FormAuditLogDialog`, `DBAuditLog`, `dbo.AuditLog`):** Filter sensitive operations by date range, staff keyword, action type, and severity (`Info` / `Warning` / `Critical`) with color-coded rows and Excel-ready `.csv` (UTF-8 BOM) export.
- **Full Zone & Pricing CRUD + Batch Station Provisioning:** Create custom machine zones and base hourly rates, then batch-generate sequentially named PCs and IPv4 addresses directly into `dbo.ComputerStation` with live preview and duplicate protection.
- **Dynamic Infrastructure Tools:** SQL-persisted gear maintenance logs (`FormStationMaintenance`) and hybrid ICMP/simulated LAN ping scanning (`FormStationNetworkScanDialog`) automatically load the exact station roster from SQL Server.

### Cashier POS & Floor Operations (`Form1`, `FormFnBOrderQueueDialog`, `FormShiftHandoverDialog`)
- **Dynamic GDI+ Floorplan & List View:** Automatically renders every zone and station stored in SQL Server with instant switching between visual **Floorplan** cards and a synchronized **List View** (`DataGridView`).
- **Instant 80mm Checkout Thermal Receipt:** Closing a station from `Form1` directly launches `FormPosThermalReceiptDialog` with itemized play time, active F&B items, configurable VAT breakdown, wallet deduction, cash due, remaining balance, print preview, and `.txt` export.
- **Real-Time F&B Order Queue (`FormFnBOrderQueueDialog`):** Live pending-order badge on the POS toolbar (`Đơn F&B (N)`) to mark in-seat orders `Served` or `Cancelled` (transactionally restoring `ServiceItem.StockQuantity` and recalculating `GamingSession.ServiceCost`).
- **Quick Search, Status Filters, Shortcuts & Toast Banner:** `F2` (Start session), `F3` (Order F&B), `F4` (Checkout), `F5` (Refresh), `Ctrl+F` (Search), `Esc` (Clear filters).
- **SQL-Persisted Shift Handover (`FormShiftHandoverDialog`, `dbo.ShiftHandoverLog`):** Auto-selects shift, reconciles expected vs. actual cash drawer (**Balanced / Over / Short**), separates real cash deposits from promo bonuses, saves every handover record to SQL Server with a built-in **Shift History** tab (filterable & re-exportable), exports `.txt` (UTF-8 BOM), and prints via `PrintPreviewDialog`.

### Client Station Launcher, Remote Control & 2-Way Chat
- **Client Station Dashboard (`FormClientDashboard`):** Player-facing dark launcher with live Happy-Hours-synced cost/time HUD, Game Hub, in-seat F&B ordering with live Vietnamese status tracking (`Chờ phục vụ` / `Đã phục vụ` / `Đã hủy`), dynamic **VietQR** top-up drawer (using the owner's configured bank account), live cashier chat, staff calls persisted to `dbo.StaffCallLog`, and password changes.
- **Server Remote Station Control (`FormStationRemoteControl`) & Chat Hub (`FormCashierChatHub`):** Force-lock/unlock client screens, safe SQL-transactional station transfers, broadcast pop-up alerts, remote app closing, remote screenshots, and real-time 2-way chat.

### Community Tournaments, Members, F&B & AI Advisor
- **Community Tournament Promotion & Registration (`FormTournament`, `FormTournamentRegistrationsDialog`, `FormClientDashboard.Tournaments`):** Broadcast live promo popups to client stations, manage team registrations in `dbo.TournamentRegistration`, auto-pair Round 1 (with `BYE` handling), lock dynamic PC clusters, export prize distribution reports, and maintain the SQL **MVP Leaderboard** (`dbo.TournamentMvp`).
- **Member Management, Loyalty Points & Counter Password Reset (`FormMember`, `FormDepositReceiptDialog`, `FormCommunityQrDialog`):** CCCD/CMND & phone validation, tiered deposit bonus engine, automatic Loyalty Points earning & wallet redemption (`LoyaltyReward`), RBAC-protected counter password reset (`AdminResetPassword`) with `Critical` audit logging, printable deposit receipts, color-coded wallet ledger, and owner-configurable Community QR dialog.
- **F&B Combos, Thermal POS Receipts & Revenue Reports (`FormBilling`, `FormRevenueReport`, `FormPosThermalReceiptDialog`):** Transactional F&B/combo ordering with stock locking (`UPDLOCK, HOLDLOCK`), dynamic station names across all revenue tables/exports, offline-safe `FormRevenueReport` synced to `CenterSettings` Happy Hours, Excel-ready `.csv` (UTF-8 BOM) alongside `.json`/`.txt` exports, dynamic-brand 80mm thermal receipts, and GDI+ analytics charts.
- **Gemini AI Business Advisor (`FormAiAdvisorDialog`):** Grounded in live SQL metrics and the owner's actual configured zones/prices, with automatic offline heuristic fallback.

---

## 5. Project Structure & 17-Table Database Schema

```text
GamingCenterManagementSystem/
├── Database.sql                             # Idempotent SQL Server script (17 tables + PBKDF2 sample seed)
├── Database_Empty.sql                       # Clean production schema (17 tables + PBKDF2 admin only, 0 PCs/zones)
├── GamingCenterManagementSystem.sln         # .NET 10 Solution (App + xUnit Tests)
├── GamingCenterManagementSystem/            # Main WinForms Application
│   ├── Assets/mastergame.ico                # Multi-size application icon (16/32/48px)
│   ├── DAL/                                 # DBStation, DBUser, DBBilling, DBTournament, DBAuditLog, DBShiftHandover, DatabaseMaintenanceService
│   ├── Models/                              # Entities & services (CenterProfile, AuditLogEntry, ShiftHandoverRecord, LoyaltyReward, AI, Chat, Remote, VietQR...)
│   ├── OOP/                                 # IRepository<T>, TariffCalculatorBase, tariff implementations
│   ├── Exceptions/                          # InsufficientBalanceException, StationInUseException
│   ├── Form*.cs / Form*.Designer.cs         # POS, Client, Settings, Audit Log, F&B Queue, Admin, Batch Setup, and Reporting forms
│   └── *Engine.cs / *Manager.cs             # HappyHourPricingEngine, DepositPromotionEngine, ServiceComboManager...
└── GamingCenterManagementSystem.Tests/      # 483 xUnit unit, security, white-label, admin & WinForms STA tests
```

### 17 Tables in `GamingCenterDB`
1. `StationZone` — Owner-configured machine zones and base hourly rates (`UNIQUE` name, `BasePricePerHour > 0`).
2. `ComputerStation` — Dynamic PC station roster, zone FK, IPv4 addresses, and `CHECK`-constrained status.
3. `AppUser` — Admin, Staff, and Member accounts (PBKDF2-SHA256 hashes, wallet balance, tier, `LoyaltyPoints`, unique Phone & Citizen ID, `IsActive`).
4. `TariffPlan` — Configurable billing plans (hourly, time combos, tournament rates, member tiers).
5. `GamingSession` — Active and completed play sessions (`FK` to `ComputerStation` & `AppUser`).
6. `Tournament` — Gaming center tournament definitions.
7. `TournamentMatch` — Match brackets, scores, winners, and assigned station clusters (`FK` to `Tournament`).
8. `ServiceItem` — F&B menu items and stock quantities (`UnitPrice >= 0`, `StockQuantity >= 0`).
9. `SessionService` — Line items for F&B orders tied to sessions with `OrderStatus` (`Pending` / `Served` / `Cancelled`) (`FK` to `GamingSession` & `ServiceItem`).
10. `WalletTransaction` — Member wallet ledger (`FK` to `AppUser`, `GamingSession`, `CreatedByUserId`).
11. `StaffCallLog` — SQL-persisted station-to-cashier assistance call logs (`FK` to `ComputerStation`).
12. `StationMaintenanceLog` — Peripheral gear inventory and maintenance history (`FK` to `ComputerStation`).
13. `TournamentMvp` — Tournament MVP Hall of Fame records (`FK` to `Tournament`).
14. `TournamentRegistration` — Community tournament team registrations (`FK` to `Tournament` & `AppUser`).
15. `CenterSettings` — White-label cafe profile (name, branch, address, hotline, VietQR bank account, Zalo/Fanpage links, VAT %, Happy Hours policy).
16. `ShiftHandoverLog` — SQL-persisted cashier shift closures, expected vs. actual cash drawer reconciliation, variance status, and handover notes (`FK` to `AppUser`).
17. `AuditLog` — Security and sensitive-operation audit trail (`ActorUserId`, `ActorUsername`, `ActorRole`, `ActionType`, `TargetEntity`, `TargetId`, `Details`, `Severity`, `CreatedAt`).

---

## 6. Getting Started

### Prerequisites
- **Windows 10 / 11**
- **.NET 10 SDK** (`net10.0-windows`)
- **Microsoft SQL Server** (Express, Developer, or LocalDB) — *optional; runs smoothly in Offline Demo Mode when SQL Server is unavailable*.

### Option 1: Deploy for a Brand-New Cafe (Empty Database)
1. Execute [Database_Empty.sql](Database_Empty.sql) in SQL Server Management Studio (SSMS) or `sqlcmd`.
2. Launch the application (`dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj`) and sign in with the bootstrap Admin account (`admin` / `123456`).
3. Click **Cài đặt quán** (`FormCenterSettingsDialog`) to set your cafe's name, branch, address, VietQR bank account, community links, VAT %, and Happy Hours rules.
4. Open **Máy trạm & Dàn** (`FormStation`) -> **Khu Vực & Bảng Giá** tab to define your own machine zones and hourly rates -> click **Thêm Hàng Loạt Theo Dàn** to populate your PCs into SQL Server.

### Option 2: Quick Demo with Sample Data
1. Execute [Database.sql](Database.sql) in SSMS or `sqlcmd` (creates all 17 tables with PBKDF2-hashed test accounts and 30 sample stations).
2. Run:
   ```powershell
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```
3. **Flexible SQL Connection Resolution** (checked in priority order):
   - **Priority 1 — Environment variable:** `GCMS_SQL_CONNECTION_STRING`.
   - **Priority 2 — Hidden Admin SQL Config Dialog:** press **`Ctrl + Shift + S`** on `FormLogin` to open `FormSqlConfigDialog`, pick a server preset (`.\SQLEXPRESS`, `.`, `(localdb)\MSSQLLocalDB`), test the connection, and save locally to `%LocalAppData%\MasterGame\db_config.json`.
   - **Priority 3 — Default:** `Server=.\SQLEXPRESS;Database=GamingCenterDB;Integrated Security=True;TrustServerCertificate=True;Connection Timeout=3;`.

### Configuring Gemini API Key for the AI Advisor
1. **In-App UI:** Sign in as `Admin` or `Staff` -> open **Trợ Lý AI** -> paste a free API key from [Google AI Studio](https://aistudio.google.com), select a model (`gemini-2.5-flash` recommended), and click **Save Key** (stored locally in `%AppData%\MasterGame\ai_settings.json`, never committed to Git).
2. **Environment Variable (PowerShell):**
   ```powershell
   $env:GEMINI_API_KEY = "YOUR_GEMINI_API_KEY"
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```

---

## 7. Build & Automated Testing

Run directly from the repository root:

```powershell
dotnet build
dotnet test
```
