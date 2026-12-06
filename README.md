# Master Game — Gaming Center Management System

**Master Game — Gaming Center Management System** is a Windows desktop application designed for end-to-end management of any modern cyber cafe or esports gaming lounge.

Built on **.NET 10 (Windows Forms)** with **Microsoft SQL Server** (`Microsoft.Data.SqlClient`) and an automatic **Offline Fallback** engine, every gaming zone, hourly rate, PC station, F&B menu item, member account, and tournament is **100% database-driven and owner-configurable** — never locked to a fixed number of PCs or a single cafe's price sheet. The system also integrates dynamic **VietQR / Community QR** generation (`QRCoder`) and an operational **AI Business Advisor** powered by the **Google Gemini REST API**.

---

## 1. Architecture & Tech Stack

### Tech Stack
- **Language & Framework:** C#, `.NET 10` (`net10.0-windows`), Windows Forms.
- **Database:** Microsoft SQL Server (`GamingCenterDB`), `Microsoft.Data.SqlClient 7.1.1`, with two idempotent setup scripts:
  - [Database_Empty.sql](Database_Empty.sql): Clean production schema (all 14 tables + 1 bootstrap `admin` account, **0 pre-seeded PCs/zones**) for setting up a new cafe from scratch.
  - [Database.sql](Database.sql): Full schema plus an optional sample dataset (3 sample zones & 30 sample stations) for instant demo and evaluation.
- **Integrations & Branding:**
  - `QRCoder 1.8.1`: dynamic **EMVCo Napas247 (VietQR)** payloads with CRC16-CCITT checksums and community QR dialogs.
  - **Google Gemini REST API** (`HttpClient` + `System.Text.Json`): supports `gemini-2.5-flash` (default), `gemini-2.0-flash`, and `gemini-2.5-pro`, grounded in live center metrics with automatic offline analytical fallback.
  - **Application Identity:** Custom multi-resolution `MG` Windows icon ([Assets/mastergame.ico](GamingCenterManagementSystem/Assets/mastergame.ico), `AppIconFactory`) applied across forms and the Windows taskbar.
- **Automated Testing:** `xUnit 2.9.3` — unit & WinForms STA test suites in `GamingCenterManagementSystem.Tests` (0 warnings, 0 errors).

### 3-Tier Architecture
1. **Presentation Layer (WinForms UI):**
   - **Admin & Cashier Console (POS):** Unified **Light Slate POS** theme via `UiThemeHelper` (`#0F172A` slim header, `#F1F5F9` canvas, `#FFFFFF` cards/grids, `#1D4ED8` primary brand accent, custom GDI+ rounded station cards).
   - **Player Station Client (`FormClientDashboard`):** Dedicated **Dark Charcoal Gaming Launcher** interface separated from back-office cashier tools.
2. **Business Logic, OOP & Configurable Engines:**
   - **Dynamic Station & Zone Management (`FormStation`, `FormBatchAddStationsDialog`):**
     - Cafe owners define any number of **Zones** (`dbo.StationZone`) with custom names, hardware specs, and base hourly rates, then add **PC Stations** (`dbo.ComputerStation`) individually or via **Batch Add Stations** (auto-generating sequential station names and IPv4 addresses into SQL Server).
     - The POS floorplan, List View, Gear Maintenance logs, Remote Broadcast, LAN Ping Scanner, and Tournament Cluster Locking all scale dynamically to whatever zones and stations exist in the database.
   - **Polymorphic Tariff & Combo Engine (`OOP/TariffCalculatorBase`, `dbo.TariffPlan`):**
     - Designed so each cafe can combine hourly billing, fixed time combos, and promotional rules according to its own business model:
     - `HourlyTariff`: per-hour billing based on each zone's configured `BasePricePerHour` (minimum billable increment of 0.1 hour / 6 minutes).
     - `NightComboTariff`: flat-rate combo package (e.g., overnight package with automatic overtime hourly billing outside the combo window; extensible via `TariffCalculatorBase` for morning/daytime/weekend combos).
     - `MemberTierTariff`: tiered member loyalty discounts (`Standard`, `Silver`, `Gold`).
     - `TournamentTariff`: discounted rate for esports tournament matches.
     - **Optional Off-Peak / Happy Hours Engine (`HappyHourPricingEngine`):** Built-in off-peak discount calculator (configurable example: off-peak hours discount) for cafes that run Happy Hours promotions alongside standard rates and time combos.
   - **Tiered Wallet Deposit Promotions (`DepositPromotionEngine`):** Configurable deposit bonus tiers (`+20%` / `+50%` / `+100%` milestones) where actual cash collected and promotional bonus credit are tracked separately in `WalletTransaction`.
   - **Security & Compliance:** `PBKDF2-SHA256` password hashing (100,000 iterations, 16-byte salt), Vietnamese phone & 9/12-digit Citizen ID (CCCD/CMND) validation, and strict role-based access control (`Admin`, `Staff`, `Member`, preventing `Staff` from editing or escalating `Admin` accounts).
3. **Data Access Layer (DAL):** Implements `IRepository<T>` across `DBStation`, `DBUser`, `DBBilling`, and `DBTournament`. Transactional workflows (session open/close, station transfer, F&B combo ordering, wallet top-ups, tournament cluster locking) use `SqlTransaction` with `WITH (UPDLOCK, HOLDLOCK)`.

---

## 2. Team Roles (5 Members)

| Member | Role & Owned Modules | Key Components |
| :--- | :--- | :--- |
| **Nguyen Cong Bang** | **Team Lead (Leader)** — Core Architecture, POS Dashboard & App Icon, Client Dashboard, Gemini AI Advisor, Remote Station Control, 2-Way Chat, VietQR, Shift Handover, SQL Config, Batch Station Setup, Community Tournament Promotion & Registration | `Form1`, `FormLogin`, `FormClientDashboard`, `FormClientDashboard.Tournaments`, `FormBatchAddStationsDialog`, `FormAiAdvisorDialog`, `CyberAiAdvisorService`, `FormStationRemoteControl`, `StationRemoteControlService`, `FormCashierChatHub`, `StationChatService`, `VietQrHelper`, `FormShiftHandoverDialog`, `FormSqlConfigDialog`, `FormTournamentRegistrationsDialog`, `Database.cs`, `UiThemeHelper`, `AppIconFactory` |
| **Hoang Van** | **Station & Infrastructure** — Station & Zone CRUD, Safe Station Transfer, SQL Gear Maintenance Logs, Hybrid Network Ping Scanner, Off-Peak / Happy Hours Engine | `FormStation`, `DBStation`, `FormStationMaintenance`, `FormStationNetworkScanDialog`, `StationNetworkHealth`, `HappyHourPricingEngine` |
| **Phung Khac Khoi** | **Billing, F&B & Revenue** — Session Checkout, F&B Catalog & Stock Control, F&B Combos, Thermal POS Receipts, Shift Revenue Analytics & GDI+ Charts | `FormBilling`, `DBBilling`, `FormOrderServiceDialog`, `ServiceComboManager`, `FormPosThermalReceiptDialog`, `ThermalReceiptFormatter`, `FormRevenueReport` |
| **Do Trong Kien** | **Esports Tournaments** — Tournament & Match Management, Automated Next-Round Pairing (with BYE handling), Dynamic Zone/Cluster Station Locking, Prize Pool Reports, SQL MVP Leaderboard | `FormTournament`, `DBTournament`, `TournamentStationManager`, `FormTournamentLeaderboard`, `FormTournamentPrizeReportDialog`, `TournamentPrizeService` |
| **Nguyen Thanh Nam** | **Members & Community** — Member CRUD, Tiered Deposit Promotions (+500K/+1M/+2M Quick Buttons), Deposit Receipts, Wallet Ledger & Top 5 Rankings, OTP Account Recovery, Community QR Dialog | `FormMember`, `DBUser`, `DepositPromotionEngine`, `FormDepositReceiptDialog`, `FormAccountRecoveryDialog`, `AccountRecoveryService`, `FormCommunityQrDialog` |

---

## 3. Key Features

### Owner Station & Zone Setup (`FormStation`, `FormBatchAddStationsDialog`)
- **Full Zone & Pricing CRUD:** Create, rename, adjust hourly rates, and delete custom machine zones directly in SQL Server (`dbo.StationZone`).
- **Single & Batch Station Provisioning:** Add PCs one by one or use **Batch Add Stations** to generate an entire bank of sequentially named PCs and IPv4 addresses (e.g., `VIP-01` → `VIP-20`, `192.168.1.201` → `.220`) directly into `dbo.ComputerStation` with live preview and duplicate-name protection.
- **Dynamic Infrastructure Tools:** Gear & peripheral maintenance tracking (`FormStationMaintenance`) and hybrid ICMP/simulated LAN ping scanning (`FormStationNetworkScanDialog`) automatically load the exact station roster from SQL Server.

### Cashier POS & Floor Operations (`Form1`)
- **Dynamic GDI+ Floorplan & List View:** Automatically groups and renders every zone and station stored in SQL Server; toggle instantly between visual **Floorplan** cards and a synchronized **List View** (`DataGridView`) with double-click actions and right-click context menus.
- **Quick Search, Status Filters & Toast Banner:** Instant search by station, IP, zone, or customer name, filtering by status (`Available`, `InUse`, `Maintenance`, `TournamentLocked`) and zone, plus a non-blocking 4-second auto-dismiss Toast bar.
- **Cashier Keyboard Shortcuts:**
  - `F2`: Start a session on the selected station.
  - `F3`: Open the F&B order dialog (`FormOrderServiceDialog`).
  - `F4`: End the session and calculate the final bill.
  - `F5`: Refresh all station data.
  - `Ctrl + F`: Focus the station search bar.
  - `Esc`: Clear all active filters.
- **Cashier Shift Handover (`FormShiftHandoverDialog`):** Auto-selects shift (`Morning`, `Afternoon`, `Night`), summarizes 6 live KPIs (sessions, play revenue, F&B revenue, cash top-ups separated from promo bonus, expected drawer cash, station counts), computes drawer cash variance (**Balanced / Over / Short**), pulls maintenance and low-stock handover notes, exports `.txt` (UTF-8 BOM), and prints via `PrintPreviewDialog`.

### Client Station Launcher, Remote Control & 2-Way Chat
- **Client Station Dashboard (`FormClientDashboard`):** Player-facing dark launcher showing elapsed/remaining time, live play & F&B cost, wallet balance, hardware specs & latency, Game Hub launcher, in-seat F&B ordering, quick **VietQR** top-up drawer, live cashier chat, and password changes.
- **Server Remote Station Control (`FormStationRemoteControl`):** Force-lock/unlock client screens, transfer active sessions to any available station, send single-station or full-cafe broadcast pop-up alerts, close running games/apps remotely, schedule remote shutdown/reboot, and capture station screenshots.
- **2-Way Cashier Chat Hub (`FormCashierChatHub`):** Real-time messaging between cashier desk and player stations with quick-reply templates, per-station unread counters, and on-demand VietQR generation.

### Community Tournaments, Members, F&B & AI Advisor
- **Community Tournament Promotion & Registration (`FormTournament`, `FormTournamentRegistrationsDialog`, `FormClientDashboard.Tournaments`):**
  - Creating an `Upcoming` tournament or clicking **Broadcast to Stations** pushes a live, non-blocking **Community Tournament Promo Popup** to open `FormClientDashboard` stations.
  - Members click **Register Now** (or open the **Community Tournaments** tab) to submit their team name, phone number, and notes directly to `dbo.TournamentRegistration`, track approval status, or cancel prior to start.
  - Admins review registrations, approve/reject teams, log walk-in desk registrations, and click **Auto-Pair Round 1** to generate Round 1 matches (with automatic `BYE` handling), combined with dynamic 5-PC / 10-PC / full-zone station locking, prize distribution reports, and the SQL-backed **MVP Leaderboard** (`dbo.TournamentMvp`).
- **Member Management & Deposit Receipts (`FormMember`, `FormDepositReceiptDialog`, `FormCommunityQrDialog`):** Quick top-up buttons, configurable bonus promotion tiers, printable/copyable deposit receipts separating cash received from promo bonuses, color-coded wallet ledger, active-account enforcement (`IsActive = 1`), and Staff-to-Admin escalation guards.
- **F&B Combos, Thermal POS Receipts & Revenue Reports (`FormBilling`, `FormRevenueReport`, `FormPosThermalReceiptDialog`):** Transactional F&B and combo ordering with inventory deduction, 40-column thermal receipts with VAT, and revenue analytics comparing standard vs. off-peak hours and cash deposits vs. promo bonuses with GDI+ bar charts.
- **Gemini AI Business Advisor (`FormAiAdvisorDialog`):** Captures a live operational snapshot (occupancy, revenue, wallet pool, pricing status, low-stock F&B alerts, active tournaments), offers 5 quick executive prompts, exports `.txt` reports, and falls back seamlessly to an offline heuristic analyzer when no API key is configured.

---

## 4. Project Structure & Database Schema

```text
GamingCenterManagementSystem/
├── Database.sql                             # Idempotent SQL Server script (14 tables + optional 30-PC demo seed)
├── Database_Empty.sql                       # Clean production schema (14 tables + admin only, 0 PCs/zones)
├── GamingCenterManagementSystem.sln         # .NET 10 Solution
├── GamingCenterManagementSystem/            # Main WinForms Application
│   ├── Assets/mastergame.ico                # Multi-size application icon (16/32/48px)
│   ├── DAL/                                 # DBStation, DBUser, DBBilling, DBTournament
│   ├── Models/                              # Entities & services (AI, Chat, Remote, VietQR, Registration...)
│   ├── OOP/                                 # IRepository<T>, TariffCalculatorBase, tariff implementations
│   ├── Exceptions/                          # InsufficientBalanceException, StationInUseException
│   ├── Form*.cs / Form*.Designer.cs         # POS, Client, Admin, Batch Setup, and Reporting forms/dialogs
│   └── *Engine.cs / *Manager.cs             # HappyHourPricingEngine, DepositPromotionEngine, ServiceComboManager...
└── GamingCenterManagementSystem.Tests/      # xUnit unit & WinForms STA test suites
```

### 14 Tables in `GamingCenterDB`
1. `StationZone` — Owner-configured machine zones and base hourly rates.
2. `ComputerStation` — Dynamic PC station roster, zone assignment, IPv4 addresses, and operational status.
3. `AppUser` — Admin, Staff, and Member accounts (PBKDF2 hashes, wallet balance, tier, phone, Citizen ID, `IsActive`).
4. `TariffPlan` — Configurable billing plans (hourly, time combos, tournament rates, member tiers).
5. `GamingSession` — Active and completed play sessions.
6. `Tournament` — Gaming center tournament definitions.
7. `TournamentMatch` — Match brackets, scores, winners, and assigned station clusters.
8. `ServiceItem` — F&B menu items and stock quantities.
9. `SessionService` — Line items for F&B orders tied to sessions.
10. `WalletTransaction` — Member wallet ledger (cash deposits, promo bonuses, session payments, refunds).
11. `StaffCallLog` — Station-to-cashier assistance call logs.
12. `StationMaintenanceLog` — Peripheral gear inventory (mouse, keyboard, headset) and maintenance history.
13. `TournamentMvp` — Tournament MVP Hall of Fame records.
14. `TournamentRegistration` — Community tournament team registrations from client stations and cashier desk.

---

## 5. Getting Started

### Prerequisites
- **Windows 10 / 11**
- **.NET 10 SDK** (`net10.0-windows`)
- **Microsoft SQL Server** (Express, Developer, or LocalDB) — *optional; the app runs in Offline Demo Mode when SQL Server is unavailable*.

### Option 1: Fresh Cafe Setup (Empty Database)
1. Execute [Database_Empty.sql](Database_Empty.sql) in SQL Server Management Studio (SSMS) or `sqlcmd`.
2. Launch the app and sign in with the bootstrap Admin account (`admin` / `123456`).
3. Open **Station Management** (`FormStation`) -> **Zones & Pricing** tab to create your own machine zones and hourly rates -> click **Batch Add Stations** to populate your PC banks into SQL Server.

### Option 2: Quick Demo with Sample Data
1. Execute [Database.sql](Database.sql) in SSMS or `sqlcmd` (seeds sample zones, 30 sample PCs, sample F&B items, members, and tournaments for immediate exploration).
2. Launch via Visual Studio 2022/2026 or CLI:
   ```powershell
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```
3. **Flexible SQL Connection Resolution** (checked in priority order):
   - **Priority 1 — Environment variable:** set `GCMS_SQL_CONNECTION_STRING`.
   - **Priority 2 — Hidden Admin SQL Config Dialog:** press **`Ctrl + Shift + S`** on the login screen (`FormLogin`) to open `FormSqlConfigDialog`, choose a server preset (`.\SQLEXPRESS`, `.`, `(localdb)\MSSQLLocalDB`), test the connection, and save locally to `%LocalAppData%\MasterGame\db_config.json`.
   - **Priority 3 — Default:** `Server=.\SQLEXPRESS;Database=GamingCenterDB;Integrated Security=True;TrustServerCertificate=True;Connection Timeout=3;`.

### Option 3: Offline Demo Mode (No SQL Server Required)
Simply run `dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj`. With a 3-second connection timeout, the application falls back cleanly to in-memory sample data without UI stalls.

### Default Sample Accounts (when using `Database.sql`)
`FormLogin` includes 3 one-click demo fill buttons (`Admin`, `Staff`, `Member`):

| Role | Username | Password | Access Scope |
| :--- | :---: | :---: | :--- |
| **Administrator (Admin)** | `admin` | `123456` | Full management, station/zone setup, reports, shift handover, tournaments, AI Advisor |
| **Cashier (Staff)** | `staff01` | `123456` | Floor operations, F&B, chat, remote control, shift handover |
| **Member (Standard)** | `gamer01` | `123456` | Player Client Launcher (`50,000 VND` sample balance) |
| **Member (Silver)** | `gamer02` | `123456` | 10% hourly discount (`120,000 VND` sample balance) |
| **Member (Gold)** | `gamer03` | `123456` | 15% hourly discount (`300,000 VND` sample balance) |

### Configuring Gemini API Key for the AI Advisor
1. **In-App UI:** Sign in as `Admin` or `Staff` -> open **AI Advisor** -> paste a free API key from [Google AI Studio](https://aistudio.google.com), select a model (`gemini-2.5-flash` recommended), and click **Save Key** (stored locally in `%AppData%\MasterGame\ai_settings.json`, never committed to Git).
2. **Environment Variable (PowerShell):**
   ```powershell
   $env:GEMINI_API_KEY = "YOUR_GEMINI_API_KEY"
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```

---

## 6. Build & Automated Testing

The **xUnit** test suite covers PBKDF2 authentication, polymorphic tariffs, off-peak pricing, dynamic station/zone CRUD & batch station provisioning, station transfers, SQL gear maintenance, F&B combos, thermal POS receipts, wallet deposit promotions & receipts, tournaments/MVP/community registrations & Round 1 auto-pairing, 2-way chat, VietQR, remote control, Gemini AI advisor, SQL config resilience, shift handover, app icon loading, and WinForms zero-overlap layout validation.

```powershell
dotnet build GamingCenterManagementSystem.sln
dotnet test GamingCenterManagementSystem.Tests/GamingCenterManagementSystem.Tests.csproj
```
