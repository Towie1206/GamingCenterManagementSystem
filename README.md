# Master Game — Gaming Center Management System

**Master Game — Gaming Center Management System** is a Windows desktop application for end-to-end operations of a modern cyber cafe / esports gaming lounge (**Master Game — Hanoi Branch, High-Tech Park, Hanoi**).

Built on **.NET 10 (Windows Forms)** with **Microsoft SQL Server** (`Microsoft.Data.SqlClient`) and an automatic **Offline Fallback** engine (fully operable even without a local SQL Server instance), the system integrates dynamic **VietQR / Community QR** generation (`QRCoder`) and a real-time **AI Business Advisor** powered by the **Google Gemini REST API**.

---

## 1. Architecture & Tech Stack

### Tech Stack
- **Language & Framework:** C#, `.NET 10` (`net10.0-windows`), Windows Forms.
- **Database:** Microsoft SQL Server (`GamingCenterDB`, idempotent 14-table setup script in [Database.sql](Database.sql)), `Microsoft.Data.SqlClient 7.1.1`.
- **Integrations & Branding:**
  - `QRCoder 1.8.1`: dynamic **EMVCo Napas247 (VietQR)** payloads with CRC16-CCITT checksums and community Zalo/Fanpage QR dialogs.
  - **Google Gemini REST API** (`HttpClient` + `System.Text.Json`): supports `gemini-2.5-flash` (default), `gemini-2.0-flash`, and `gemini-2.5-pro`, grounded in live center metrics with automatic offline analytical fallback.
  - **Application Identity:** Custom multi-resolution `MG` Windows icon ([Assets/mastergame.ico](GamingCenterManagementSystem/Assets/mastergame.ico), `AppIconFactory`) applied across forms and the Windows taskbar.
- **Automated Testing:** `xUnit 2.9.3` — **441 unit & WinForms STA tests** across **19 test files** in `GamingCenterManagementSystem.Tests` (441/441 passing, 0 warnings, 0 errors).

### 3-Tier Architecture
1. **Presentation Layer (WinForms UI):**
   - **Admin & Cashier Console (POS):** Unified **Light Slate POS** theme via `UiThemeHelper` (`#0F172A` slim header, `#F1F5F9` canvas, `#FFFFFF` cards/grids, `#1D4ED8` primary brand accent, custom GDI+ rounded station cards).
   - **Player Station Client (`FormClientDashboard`):** Dedicated **Dark Charcoal Gaming Launcher** interface separated from back-office cashier tools.
2. **Business Logic, OOP & Engines:**
   - **Polymorphic Tariff Engine (`OOP/TariffCalculatorBase`):**
     - `HourlyTariff`: standard per-hour billing (minimum billable increment of 0.1 hour / 6 minutes).
     - `NightComboTariff`: flat `45,000 VND` overnight package (22:00 – 06:00) with automatic hourly overtime billing past 06:00.
     - `TournamentTariff`: 50% discounted tournament rate.
     - `MemberTierTariff`: tiered member discounts (`Standard`: 0%, `Silver`: 10%, `Gold`: 15%).
   - **Happy Hours Pricing (`HappyHourPricingEngine`):** Automatic **40% discount** daily from **23:00 to 11:00**:
     | Station Zone | Standard Rate | Happy Hours (23:00 – 11:00) | Hardware Spec |
     | :--- | :---: | :---: | :--- |
     | **Standard Zone** (`PC-01` – `PC-10`) | 10,000 VND/h | 6,000 VND/h | i5-14400, 32GB DDR5, RTX 4060Ti 8GB, 2K 240Hz |
     | **Master Zone** (`PC-11` – `PC-20`) | 13,000 VND/h | 8,000 VND/h | i7-14700, 64GB DDR5, RTX 4070Ti Super 16GB, 2K 400Hz |
     | **Maximum Zone** (`PC-21` – `PC-30`) | 15,000 VND/h | 9,000 VND/h | AMD 9800X3D, 64GB DDR5, RTX 4070Ti Super 16GB, 540Hz |
   - **Tiered Wallet Deposit Promotions (`DepositPromotionEngine`):** `+20%` bonus from `500,000 VND`, `+50%` from `1,000,000 VND`, and `+100%` from `2,000,000 VND` (cash collected and promotional bonus are recorded separately in `WalletTransaction`).
   - **Security & Compliance:** `PBKDF2-SHA256` password hashing (100,000 iterations, 16-byte salt), Vietnamese phone & 9/12-digit Citizen ID (CCCD/CMND) validation, and strict role-based access control (`Admin`, `Staff`, `Member`, preventing `Staff` from editing or escalating `Admin` accounts).
3. **Data Access Layer (DAL):** Implements `IRepository<T>` across `DBStation`, `DBUser`, `DBBilling`, and `DBTournament`. Transactional workflows (session open/close, station transfer, F&B combo ordering, wallet top-ups, tournament cluster locking) use `SqlTransaction` with `WITH (UPDLOCK, HOLDLOCK)`.

---

## 2. Team Roles (5 Members)

| Member | Role & Owned Modules | Key Components |
| :--- | :--- | :--- |
| **Nguyen Cong Bang** | **Team Lead (Leader)** — Core Architecture, POS Dashboard & App Icon, Client Dashboard, Gemini AI Advisor, Remote Station Control, 2-Way Chat, VietQR, Shift Handover, SQL Config, Community Tournament Promotion & Registration | `Form1`, `FormLogin`, `FormClientDashboard`, `FormClientDashboard.Tournaments`, `FormAiAdvisorDialog`, `CyberAiAdvisorService`, `FormStationRemoteControl`, `StationRemoteControlService`, `FormCashierChatHub`, `StationChatService`, `VietQrHelper`, `FormShiftHandoverDialog`, `FormSqlConfigDialog`, `FormTournamentRegistrationsDialog`, `Database.cs`, `UiThemeHelper`, `AppIconFactory` |
| **Hoang Van** | **Station & Infrastructure** — Station & Zone CRUD, Safe Station Transfer, SQL Gear Maintenance Logs, Hybrid Network Ping Scanner, Happy Hours | `FormStation`, `DBStation`, `FormStationMaintenance`, `FormStationNetworkScanDialog`, `StationNetworkHealth`, `HappyHourPricingEngine` |
| **Phung Khac Khoi** | **Billing, F&B & Revenue** — Session Checkout, F&B Catalog & Stock Control, F&B Combos, Thermal POS Receipts, Shift Revenue Analytics & GDI+ Charts | `FormBilling`, `DBBilling`, `FormOrderServiceDialog`, `ServiceComboManager`, `FormPosThermalReceiptDialog`, `ThermalReceiptFormatter`, `FormRevenueReport` |
| **Do Trong Kien** | **Esports Tournaments** — Tournament & Match Management, Automated Next-Round Pairing (with BYE handling), Flexible Station Cluster Locking, Prize Pool Reports, SQL MVP Leaderboard | `FormTournament`, `DBTournament`, `TournamentStationManager`, `FormTournamentLeaderboard`, `FormTournamentPrizeReportDialog`, `TournamentPrizeService` |
| **Nguyen Thanh Nam** | **Members & Community** — Member CRUD, Tiered Deposit Promotions (+500K/+1M/+2M Quick Buttons), Deposit Receipts, Wallet Ledger & Top 5 Rankings, OTP Account Recovery, Community QR Dialog | `FormMember`, `DBUser`, `DepositPromotionEngine`, `FormDepositReceiptDialog`, `FormAccountRecoveryDialog`, `AccountRecoveryService`, `FormCommunityQrDialog` |

---

## 3. Key Features

### Cashier POS & Floor Operations (`Form1`)
- **30-Station GDI+ Floorplan & List View:** Real-time monitoring of 30 stations (`PC-01` – `PC-30`) grouped across Standard, Master, and Maximum zones; toggle instantly between visual **Floorplan** cards and a synchronized **List View** (`DataGridView`) with double-click actions and right-click context menus.
- **Quick Search, Status Filters & Toast Banner:** Instant search by station or customer name, filtering by status (`Available`, `InUse`, `Maintenance`, `TournamentLocked`) and zone, plus a non-blocking 4-second auto-dismiss Toast bar for routine actions.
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
- **Server Remote Station Control (`FormStationRemoteControl`):** Force-lock/unlock client screens, transfer active sessions to available stations, send single-station or all-30-station broadcast pop-up alerts, close running games/apps remotely, schedule remote shutdown/reboot, and capture station screenshots.
- **2-Way Cashier Chat Hub (`FormCashierChatHub`):** Real-time messaging between cashier desk and player stations with quick-reply templates, per-station unread counters, and on-demand VietQR generation.

### Community Tournaments, Members, F&B & AI Advisor
- **Community Tournament Promotion & Registration (`FormTournament`, `FormTournamentRegistrationsDialog`, `FormClientDashboard.Tournaments`):**
  - Creating an `Upcoming` tournament or clicking **Quang Ba May Tram** broadcasts a live, non-blocking **Community Tournament Promo Popup** to open `FormClientDashboard` stations (showing title, game discipline, prize pool, start date, and team count).
  - Members click **Register Now** (or open the **Community Tournaments** tab) to submit their team name, phone number, and notes directly to `dbo.TournamentRegistration`, track approval status, or cancel prior to start.
  - Admins review registrations, approve/reject teams, log walk-in registrations at the desk, and click **Auto-Pair Round 1** to generate Round 1 matches (with automatic `BYE` handling for odd team counts), combined with flexible 5/10/full-zone station locking, prize distribution reports, and the SQL-backed **MVP Leaderboard** (`dbo.TournamentMvp`).
- **Member Management & Deposit Receipts (`FormMember`, `FormDepositReceiptDialog`, `FormCommunityQrDialog`):** Quick top-up buttons (`+50K`, `+100K`, `+200K`, `+500K (+20%)`, `+1M (+50%)`, `+2M (+100%)`), printable/copyable deposit receipts separating cash received from promo bonuses, color-coded wallet ledger, active-account enforcement (`IsActive = 1`), and Staff-to-Admin escalation guards.
- **F&B Combos, Thermal POS Receipts & Revenue Reports (`FormBilling`, `FormRevenueReport`, `FormPosThermalReceiptDialog`):** Transactional combo ordering (`Night Combo` / `Energy Combo`) with inventory deduction, 40-column thermal receipts with VAT, and revenue analytics comparing Happy Hours vs. Standard Hours and cash deposits vs. promo bonuses with GDI+ bar charts.
- **Gemini AI Business Advisor (`FormAiAdvisorDialog`):** Captures a live operational snapshot (occupancy, revenue, wallet pool, Happy Hours status, low-stock F&B alerts, active tournaments), offers 5 quick executive prompts, exports `.txt` reports, and falls back seamlessly to an offline heuristic analyzer when no API key is configured.

---

## 4. Project Structure & Database Schema

```text
GamingCenterManagementSystem/
├── Database.sql                             # Idempotent SQL Server script (14 tables + seed data)
├── GamingCenterManagementSystem.sln         # .NET 10 Solution
├── GamingCenterManagementSystem/            # Main WinForms Application
│   ├── Assets/mastergame.ico                # Master Game multi-size app icon (16/32/48px)
│   ├── DAL/                                 # DBStation, DBUser, DBBilling, DBTournament
│   ├── Models/                              # Entities & services (AI, Chat, Remote, VietQR, Registration...)
│   ├── OOP/                                 # IRepository<T>, TariffCalculatorBase, 4 tariff classes
│   ├── Exceptions/                          # InsufficientBalanceException, StationInUseException
│   ├── Form*.cs / Form*.Designer.cs         # 22 POS, Client, Admin, and Reporting forms/dialogs
│   └── *Engine.cs / *Manager.cs             # HappyHourPricingEngine, DepositPromotionEngine, ServiceComboManager...
└── GamingCenterManagementSystem.Tests/      # 19 xUnit test suites (441 tests)
```

### 14 Tables in `Database.sql`
1. `StationZone` — Machine zones and base hourly rates.
2. `ComputerStation` — 30 gaming stations (`PC-01` – `PC-30`), IP addresses, and operational status.
3. `AppUser` — Admin, Staff, and Member accounts (PBKDF2 hashes, wallet balance, tier, phone, Citizen ID, `IsActive`).
4. `TariffPlan` — Billing plans (`Hourly`, `NightCombo`, `Tournament`, `MemberTier`).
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
- **Microsoft SQL Server** (Express, Developer, or LocalDB) — *optional; the app runs completely in Offline Demo Mode when SQL Server is unavailable*.

### Option 1: Run with SQL Server
1. Open **SQL Server Management Studio (SSMS)** (or `sqlcmd`) and execute [Database.sql](Database.sql) (fully idempotent; safe to re-run).
2. Launch via Visual Studio 2022/2026 or CLI:
   ```powershell
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```
3. **Flexible SQL Connection Resolution** (checked in priority order):
   - **Priority 1 — Environment variable:** set `GCMS_SQL_CONNECTION_STRING`.
   - **Priority 2 — Hidden Admin SQL Config Dialog:** press **`Ctrl + Shift + S`** on the login screen (`FormLogin`) to open `FormSqlConfigDialog`, choose a server preset (`.\SQLEXPRESS`, `.`, `(localdb)\MSSQLLocalDB`), test the connection, and save locally to `%LocalAppData%\MasterGame\db_config.json`.
   - **Priority 3 — Default:** `Server=.\SQLEXPRESS;Database=GamingCenterDB;Integrated Security=True;TrustServerCertificate=True;Connection Timeout=3;`.

### Option 2: Run in Offline Demo Mode (No SQL Server Required)
Simply run `dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj`. With a 3-second connection timeout, the application falls back cleanly to in-memory seed data without UI stalls.

### Default Demo Accounts
`FormLogin` includes 3 one-click demo fill buttons (`Admin`, `Staff`, `Member`):

| Role | Username | Password | Access Scope |
| :--- | :---: | :---: | :--- |
| **Administrator (Admin)** | `admin` | `123456` | Full management, reports, shift handover, tournaments, AI Advisor |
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

## 6. Build & Automated Testing (441 Tests)

The **xUnit** test suite spans **19 test files (441/441 passing, 0 warnings, 0 errors)** covering PBKDF2 authentication, polymorphic tariffs, Happy Hours pricing, station transfers, SQL gear maintenance, F&B combos, thermal POS receipts, wallet deposit promotions & receipts, tournaments/MVP/community registrations & Round 1 auto-pairing, 2-way chat, VietQR, remote control, Gemini AI advisor, SQL config resilience, shift handover, app icon loading, and WinForms zero-overlap layout validation.

```powershell
dotnet build GamingCenterManagementSystem.sln
dotnet test GamingCenterManagementSystem.Tests/GamingCenterManagementSystem.Tests.csproj
```
