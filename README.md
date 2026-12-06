# CyberPOS — Gaming Center Management System

**CyberPOS — Gaming Center Management System** is a commercial Windows desktop POS application designed for end-to-end management of any modern cyber cafe or esports gaming lounge.

Built on **.NET 10 (Windows Forms)** with **Microsoft SQL Server** (`Microsoft.Data.SqlClient 7.1.1`) and an automatic **Offline Fallback** engine, every part of a cafe — **brand name, branch, address, VietQR bank account, Zalo/Fanpage community QR links, VAT rate, Happy Hours policy, machine zones, hourly rates, PC stations, F&B catalog, member accounts, and tournaments** — is **100% owner-configurable and database-driven**, ready to be deployed for any gaming center without editing source code.

---

## 1. Architecture & Tech Stack

### Tech Stack
- **Language & Framework:** C#, `.NET 10` (`net10.0-windows`), Windows Forms.
- **Database:** Microsoft SQL Server (`GamingCenterDB`), `Microsoft.Data.SqlClient 7.1.1`, with two idempotent setup scripts (15 normalized tables, Foreign Keys, `CHECK`/`UNIQUE` constraints, and **PBKDF2-SHA256** hashed seed passwords — zero plaintext passwords):
  - [Database_Empty.sql](Database_Empty.sql): Clean production schema (all 15 tables + 1 bootstrap PBKDF2-hashed `admin` account + 4 standard `TariffPlan` templates + blank-slate `CenterSettings`, **0 pre-seeded PCs/zones**) for setting up a brand-new cafe from scratch.
  - [Database.sql](Database.sql): Full schema plus an optional 30-PC sample dataset (3 sample zones, 30 sample stations, sample F&B menu, members, and tournaments) for instant demo and evaluation.
- **Integrations & Branding:**
  - **White-Label Cafe Settings (`FormCenterSettingsDialog`, `CenterProfileService`, `dbo.CenterSettings`):** Owners customize their cafe name, branch, address, hotline, VietQR bank BIN/account, Zalo/Fanpage community URLs, default VAT %, and Happy Hours window/discount — immediately reflected across the POS header, Client HUD, thermal receipts, deposit receipts, shift handover reports, VietQR codes, Community QR codes, tournament reports, and AI Advisor prompts.
  - `QRCoder 1.8.1`: dynamic **EMVCo Napas247 (VietQR)** payloads with CRC16-CCITT checksums using each owner's configured bank account, plus dynamic Community QR dialogs.
  - **Google Gemini REST API** (`HttpClient` + `System.Text.Json`): supports `gemini-2.5-flash` (default), `gemini-2.0-flash`, and `gemini-2.5-pro`, grounded in live center metrics and configured zones with automatic offline analytical fallback.
  - **Application Identity:** Custom multi-resolution Windows icon ([Assets/mastergame.ico](GamingCenterManagementSystem/Assets/mastergame.ico), `AppIconFactory`) applied across all forms and the Windows taskbar.
- **Automated Testing:** `xUnit 2.9.3` — unit, security, white-label, and WinForms STA layout test suites in `GamingCenterManagementSystem.Tests` (0 warnings, 0 errors).

### 3-Tier Architecture
1. **Presentation Layer (WinForms UI):**
   - **Admin & Cashier Console (POS):** Unified **Light Slate POS** theme via `UiThemeHelper` (`#0F172A` slim header, `#F1F5F9` canvas, `#FFFFFF` cards/grids, `#1D4ED8` primary brand accent, custom GDI+ rounded station cards with dynamic multi-zone color palettes).
   - **Player Station Client (`FormClientDashboard`):** Dedicated **Dark Charcoal Gaming Launcher** interface separated from back-office cashier tools.
2. **Business Logic, OOP & Configurable Engines:**
   - **White-Label Cafe Profile (`Models/CenterProfile.cs`, `FormCenterSettingsDialog`):** Persists cafe identity, VietQR bank account, community links, VAT, and Happy Hours configuration to `dbo.CenterSettings` (with local JSON cache fallback) and broadcasts live updates via `CenterProfileService.OnProfileChanged`.
   - **Dynamic Station & Zone Management (`FormStation`, `FormBatchAddStationsDialog`):** Cafe owners define any number of **Zones** (`dbo.StationZone`) with custom names, hardware specs, and base hourly rates, then add **PC Stations** (`dbo.ComputerStation`) individually or via **Batch Add Stations** (auto-generating sequential station names and IPv4 addresses into SQL Server).
   - **Polymorphic Tariff & Combo Engine (`OOP/TariffCalculatorBase`, `dbo.TariffPlan`):**
     - `HourlyTariff`: per-hour billing based on each zone's configured `BasePricePerHour` (minimum billable increment of 0.1 hour / 6 minutes).
     - `NightComboTariff`: flat-rate overnight combo with automatic overtime hourly billing outside the combo window.
     - `MemberTierTariff`: tiered member loyalty discounts (`Standard`, `Silver`, `Gold`).
     - `TournamentTariff`: discounted rate for esports tournament matches.
     - **Configurable Off-Peak / Happy Hours Engine (`HappyHourPricingEngine`):** Customizable discount schedule controlled via `CenterSettings`.
   - **Tiered Wallet Deposit Promotions (`DepositPromotionEngine`):** Configurable deposit bonus tiers (`+20%` / `+50%` / `+100%`) separating actual cash received from promo bonus credit in `WalletTransaction`.
   - **Security & Legal Compliance:**
     - **PBKDF2-SHA256** password hashing (100,000 iterations, 16-byte random salt, constant-time comparison) seeded directly in SQL scripts, with automatic legacy-hash upgrade on login.
     - **Strict Code-Level Role-Based Access Control (RBAC):** Enforced both in UI navigation and inside every form/action handler (`Admin`, `Staff`, `Member`).
     - **Hardened Self-Recovery (`FormAccountRecoveryDialog`):** Blocks unauthenticated password recovery for `Admin`/`Staff` accounts and masks sensitive phone/Citizen ID digits on lookup.
     - Vietnamese phone & 9/12-digit Citizen ID (CCCD/CMND) validation and uniqueness constraints (Decree 72/2013/NĐ-CP & 27/2018/NĐ-CP).
3. **Data Access Layer (DAL):** Implements `IRepository<T>` across `DBStation`, `DBUser`, `DBBilling`, and `DBTournament` using strictly typed `SqlParameter`s (zero `AddWithValue`), ordinal `SqlDataReader` getters with `IsDBNull` guards, `SqlTransaction` with `WITH (UPDLOCK, HOLDLOCK)` for multi-table atomic workflows, and SQL persistence for `dbo.StaffCallLog` and `dbo.CenterSettings`.

---

## 2. Team Roles (5 Members)

| Member | Role & Owned Modules | Key Components |
| :--- | :--- | :--- |
| **Nguyen Cong Bang** | **Team Lead (Leader)** — Core Architecture, White-Label Cafe Settings, POS Dashboard & App Icon, Client Dashboard, Gemini AI Advisor, Remote Control, 2-Way Chat, VietQR, Shift Handover, SQL Config, Batch Station Setup, Community Tournament Workflow | `Form1`, `FormLogin`, `FormCenterSettingsDialog`, `CenterProfile`, `FormClientDashboard`, `FormClientDashboard.Tournaments`, `FormBatchAddStationsDialog`, `FormAiAdvisorDialog`, `CyberAiAdvisorService`, `FormStationRemoteControl`, `StationRemoteControlService`, `FormCashierChatHub`, `StationChatService`, `VietQrHelper`, `FormShiftHandoverDialog`, `FormSqlConfigDialog`, `FormTournamentRegistrationsDialog`, `Database.cs`, `UiThemeHelper`, `AppIconFactory` |
| **Hoang Van** | **Station & Infrastructure** — Station & Zone CRUD, Safe Station Transfer, SQL Gear Maintenance Logs, Hybrid Network Ping Scanner, Happy Hours Engine | `FormStation`, `DBStation`, `FormStationMaintenance`, `FormStationNetworkScanDialog`, `StationNetworkHealth`, `HappyHourPricingEngine` |
| **Phung Khac Khoi** | **Billing, F&B & Revenue** — Session Checkout, F&B Catalog & Stock Control, F&B Combos, Thermal POS Receipts, Shift Revenue Analytics & GDI+ Charts | `FormBilling`, `DBBilling`, `FormOrderServiceDialog`, `ServiceComboManager`, `FormPosThermalReceiptDialog`, `ThermalReceiptFormatter`, `FormRevenueReport` |
| **Do Trong Kien** | **Esports Tournaments** — Tournament & Match Management, Automated Next-Round Pairing (with BYE handling), Dynamic Zone/Cluster Station Locking, Prize Pool Reports, SQL MVP Leaderboard | `FormTournament`, `DBTournament`, `TournamentStationManager`, `FormTournamentLeaderboard`, `FormTournamentPrizeReportDialog`, `TournamentPrizeService` |
| **Nguyen Thanh Nam** | **Members & Community** — Member CRUD, Tiered Deposit Promotions (+500K/+1M/+2M Quick Buttons), Deposit Receipts, Wallet Ledger & Top 5 Rankings, OTP Account Recovery, Community QR Dialog | `FormMember`, `DBUser`, `DepositPromotionEngine`, `FormDepositReceiptDialog`, `FormAccountRecoveryDialog`, `AccountRecoveryService`, `FormCommunityQrDialog` |

---

## 3. Role-Based Access Control (RBAC) Matrix

Access permissions are enforced in **both navigation UI and form/business-logic handlers**:

| Role | Default Test Account | Password (PBKDF2 Hashed) | Permitted Scope | Restricted Scope |
| :--- | :---: | :---: | :--- | :--- |
| **Administrator (`Admin`)** | `admin` | `123456` | Full control: White-Label **Cafe Settings** (`FormCenterSettingsDialog`), Station & Zone pricing/CRUD/Batch Add, Billing/Tariffs/F&B Catalog & Revenue Reports (`FormBilling`), Member Management (all roles), Tournaments (including delete), Shift Handover, Remote Control, Chat Hub, AI Advisor, hidden SQL Config (`Ctrl+Shift+S`) | — |
| **Cashier (`Staff`)** | `staff01` | `123456` | Floor POS operations (open/close/order F&B/transfer/maintenance), Station monitoring + Gear Maintenance + Ping Scan, Member CRUD/top-up/lock for `Member` accounts, Tournament match & registration operations, Cashier Chat Hub, Remote Control, Shift Handover, AI Advisor | Blocked from `FormBilling` (revenue/tariff/F&B stock config), `FormCenterSettingsDialog` (cafe branding & VietQR bank config), adding/editing/deleting Zones & PCs in `FormStation`, deleting tournaments, and editing/locking/escalating `Admin` accounts |
| **Member (`Member`)** | `gamer01` (Standard)<br>`gamer02` (Silver)<br>`gamer03` (Gold) | `123456` | Player Client Launcher (`FormClientDashboard`): real-time HUD, Game Hub, in-seat F&B ordering, VietQR top-up, live cashier chat, community tournament registration, password change, OTP self-recovery | Blocked from `Form1` POS controls and all Admin/Staff back-office forms |

---

## 4. Key Features

### White-Label Cafe Branding & Owner Setup (`FormCenterSettingsDialog`, `FormStation`, `FormBatchAddStationsDialog`)
- **One-Click Cafe Customization:** Configure cafe name, branch, address, hotline, VietQR receiving bank account (15 Vietnamese bank presets + custom BIN), Zalo/Fanpage community QR links, default POS VAT %, and Happy Hours discount rules in SQL Server (`dbo.CenterSettings`).
- **Full Zone & Pricing CRUD + Batch Station Provisioning:** Create custom machine zones and base hourly rates, then batch-generate sequentially named PCs and IPv4 addresses directly into `dbo.ComputerStation` with live preview and duplicate protection.
- **Dynamic Infrastructure Tools:** SQL-persisted gear maintenance logs (`FormStationMaintenance`) and hybrid ICMP/simulated LAN ping scanning (`FormStationNetworkScanDialog`) automatically load the exact station roster from SQL Server.

### Cashier POS & Floor Operations (`Form1`)
- **Dynamic GDI+ Floorplan & List View:** Automatically renders every zone and station stored in SQL Server with instant switching between visual **Floorplan** cards and a synchronized **List View** (`DataGridView`).
- **Quick Search, Status Filters, Shortcuts & Toast Banner:** `F2` (Start session), `F3` (Order F&B), `F4` (Checkout), `F5` (Refresh), `Ctrl+F` (Search), `Esc` (Clear filters).
- **Cashier Shift Handover (`FormShiftHandoverDialog`):** Auto-selects shift, reconciles expected vs. actual cash drawer (**Balanced / Over / Short**), separates real cash deposits from promo bonuses, exports `.txt` (UTF-8 BOM), and prints via `PrintPreviewDialog`.

### Client Station Launcher, Remote Control & 2-Way Chat
- **Client Station Dashboard (`FormClientDashboard`):** Player-facing dark launcher with live cost/time HUD, Game Hub, in-seat F&B ordering, dynamic **VietQR** top-up drawer (using the owner's configured bank account), live cashier chat, staff calls persisted to `dbo.StaffCallLog`, and password changes.
- **Server Remote Station Control (`FormStationRemoteControl`) & Chat Hub (`FormCashierChatHub`):** Force-lock/unlock client screens, safe SQL-transactional station transfers, broadcast pop-up alerts, remote app closing, remote screenshots, and real-time 2-way chat.

### Community Tournaments, Members, F&B & AI Advisor
- **Community Tournament Promotion & Registration (`FormTournament`, `FormTournamentRegistrationsDialog`, `FormClientDashboard.Tournaments`):** Broadcast live promo popups to client stations, manage team registrations in `dbo.TournamentRegistration`, auto-pair Round 1 (with `BYE` handling), lock dynamic PC clusters, export prize distribution reports, and maintain the SQL **MVP Leaderboard** (`dbo.TournamentMvp`).
- **Member Management & Deposit Receipts (`FormMember`, `FormDepositReceiptDialog`, `FormCommunityQrDialog`):** CCCD/CMND & phone validation, tiered deposit bonus engine, printable deposit receipts, color-coded wallet ledger, and owner-configurable Community QR dialog.
- **F&B Combos, Thermal POS Receipts & Revenue Reports (`FormBilling`, `FormRevenueReport`, `FormPosThermalReceiptDialog`):** Transactional F&B/combo ordering with stock locking (`UPDLOCK, HOLDLOCK`), dynamic-brand 80mm thermal receipts with configurable VAT, and GDI+ analytics charts.
- **Gemini AI Business Advisor (`FormAiAdvisorDialog`):** Grounded in live SQL metrics and the owner's actual configured zones/prices, with automatic offline heuristic fallback.

---

## 5. Project Structure & 15-Table Database Schema

```text
GamingCenterManagementSystem/
├── Database.sql                             # Idempotent SQL Server script (15 tables + PBKDF2 sample seed)
├── Database_Empty.sql                       # Clean production schema (15 tables + PBKDF2 admin only, 0 PCs/zones)
├── GamingCenterManagementSystem.sln         # .NET 10 Solution (App + xUnit Tests)
├── GamingCenterManagementSystem/            # Main WinForms Application
│   ├── Assets/mastergame.ico                # Multi-size application icon (16/32/48px)
│   ├── DAL/                                 # DBStation, DBUser, DBBilling, DBTournament
│   ├── Models/                              # Entities & services (CenterProfile, AI, Chat, Remote, VietQR...)
│   ├── OOP/                                 # IRepository<T>, TariffCalculatorBase, tariff implementations
│   ├── Exceptions/                          # InsufficientBalanceException, StationInUseException
│   ├── Form*.cs / Form*.Designer.cs         # POS, Client, Settings, Admin, Batch Setup, and Reporting forms
│   └── *Engine.cs / *Manager.cs             # HappyHourPricingEngine, DepositPromotionEngine, ServiceComboManager...
└── GamingCenterManagementSystem.Tests/      # xUnit unit, security, white-label & WinForms STA test suites
```

### 15 Tables in `GamingCenterDB`
1. `StationZone` — Owner-configured machine zones and base hourly rates (`UNIQUE` name, `BasePricePerHour > 0`).
2. `ComputerStation` — Dynamic PC station roster, zone FK, IPv4 addresses, and `CHECK`-constrained status.
3. `AppUser` — Admin, Staff, and Member accounts (PBKDF2-SHA256 hashes, wallet balance, tier, unique Phone & Citizen ID, `IsActive`).
4. `TariffPlan` — Configurable billing plans (hourly, time combos, tournament rates, member tiers).
5. `GamingSession` — Active and completed play sessions (`FK` to `ComputerStation` & `AppUser`).
6. `Tournament` — Gaming center tournament definitions.
7. `TournamentMatch` — Match brackets, scores, winners, and assigned station clusters (`FK` to `Tournament`).
8. `ServiceItem` — F&B menu items and stock quantities (`UnitPrice >= 0`, `StockQuantity >= 0`).
9. `SessionService` — Line items for F&B orders tied to sessions (`FK` to `GamingSession` & `ServiceItem`).
10. `WalletTransaction` — Member wallet ledger (`FK` to `AppUser`, `GamingSession`, `CreatedByUserId`).
11. `StaffCallLog` — SQL-persisted station-to-cashier assistance call logs (`FK` to `ComputerStation`).
12. `StationMaintenanceLog` — Peripheral gear inventory and maintenance history (`FK` to `ComputerStation`).
13. `TournamentMvp` — Tournament MVP Hall of Fame records (`FK` to `Tournament`).
14. `TournamentRegistration` — Community tournament team registrations (`FK` to `Tournament` & `AppUser`).
15. `CenterSettings` — White-label cafe profile (name, branch, address, hotline, VietQR bank account, Zalo/Fanpage links, VAT %, Happy Hours policy).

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
1. Execute [Database.sql](Database.sql) in SSMS or `sqlcmd` (creates all 15 tables with PBKDF2-hashed test accounts and 30 sample stations).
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
