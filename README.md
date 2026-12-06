# Hệ Thống Quản Lý Phòng Máy Master Game

**Master Game — Gaming Center Management System** là ứng dụng desktop phục vụ quản lý vận hành toàn diện cho phòng máy Cyber Game hiện đại (**Master Game — Cơ sở Hà Nội, Khu Công nghệ Cao, Hà Nội**).

Hệ thống được xây dựng trên nền tảng **.NET 10 (Windows Forms)**, kết nối **Microsoft SQL Server** qua `Microsoft.Data.SqlClient` kèm cơ chế **Offline Fallback** (tự động vận hành trên dữ liệu mẫu nội bộ khi máy không cài sẵn SQL Server), tích hợp sinh mã **VietQR / QR Cộng đồng** bằng `QRCoder` và **Trợ lý AI Quản trị** kết nối **Google Gemini REST API**.

---

## 1. Kiến trúc & Công nghệ

### Ngăn xếp công nghệ
- **Ngôn ngữ & Framework:** C#, `.NET 10` (`net10.0-windows`), Windows Forms.
- **Cơ sở dữ liệu:** Microsoft SQL Server (`GamingCenterDB`, kịch bản khởi tạo idempotent 14 bảng trong [Database.sql](Database.sql)), `Microsoft.Data.SqlClient 7.1.1`.
- **Tích hợp & Tiện ích:**
  - `QRCoder 1.8.1`: sinh mã QR chuyển khoản động chuẩn **EMVCo Napas247 (VietQR)** có kiểm tra CRC16-CCITT và mã QR cộng đồng Zalo/Fanpage.
  - **Google Gemini REST API** (`HttpClient` + `System.Text.Json`): hỗ trợ các model `gemini-2.5-flash` (mặc định), `gemini-2.0-flash`, `gemini-2.5-pro`, đính kèm số liệu vận hành phòng máy thời gian thực và tự động chuyển sang bộ phân tích cục bộ khi chưa có API Key hoặc mất mạng.
  - **Nhận diện thương hiệu:** Biểu tượng ứng dụng đa kích thước `MG` ([Assets/mastergame.ico](GamingCenterManagementSystem/Assets/mastergame.ico), `AppIconFactory`) gắn đồng nhất cho cửa sổ và thanh tác vụ Windows.
- **Kiểm thử tự động:** `xUnit 2.9.3` với **441 unit test** trên **19 tệp kiểm thử** trong `GamingCenterManagementSystem.Tests` (441/441 PASS, 0 warning, 0 error).

### Kiến trúc 3 lớp (3-Tier Architecture)
1. **Tầng Giao diện (UI — WinForms):**
   - **Khối Quản trị & Thu ngân (Admin / Staff):** Đồng bộ 100% theo chuẩn **Light Slate POS** qua `UiThemeHelper` (header `#0F172A`, nền `#F1F5F9`, thẻ/bảng `#FFFFFF`, màu thương hiệu `#1D4ED8`, thẻ máy vẽ GDI+ bo góc sắc nét, không dùng emoji thừa).
   - **Khối Máy Trạm Người Chơi (`FormClientDashboard`):** Giao diện **Dark Charcoal Gaming Launcher** tách biệt dành riêng cho hội viên tại máy.
2. **Tầng Nghiệp vụ, OOP & Engine:**
   - **Đa hình cước phí (`OOP/TariffCalculatorBase`):**
     - `HourlyTariff`: tính cước theo giờ chuẩn (làm tròn tối thiểu 0,1 giờ = 6 phút).
     - `NightComboTariff`: gói Combo Đêm trọn gói `45.000đ` (22:00 – 06:00), tự tính phụ thu theo đơn giá giờ nếu chơi quá 06:00 sáng.
     - `TournamentTariff`: gói ưu đãi giải đấu giảm `50%` đơn giá giờ chơi.
     - `MemberTierTariff`: ưu đãi chiết khấu theo hạng hội viên (`Standard`: 0%, `Silver`: 10%, `Gold`: 15%).
   - **Chính sách Happy Hours (`HappyHourPricingEngine`):** Tự động giảm **40%** trong khung giờ **23:00 – 11:00** hàng ngày:
     | Khu vực máy trạm | Giá tiêu chuẩn | Giá Happy Hours (23:00 – 11:00) | Cấu hình tiêu biểu |
     | :--- | :---: | :---: | :--- |
     | **Dàn Standard** (`PC-01` – `PC-10`) | 10.000 đ/h | 6.000 đ/h | i5-14400, 32GB DDR5, RTX 4060Ti 8GB, 2K 240Hz |
     | **Dàn Master** (`PC-11` – `PC-20`) | 13.000 đ/h | 8.000 đ/h | i7-14700, 64GB DDR5, RTX 4070Ti Super 16GB, 2K 400Hz |
     | **Dàn Maximum** (`PC-21` – `PC-30`) | 15.000 đ/h | 9.000 đ/h | AMD 9800X3D, 64GB DDR5, RTX 4070Ti Super 16GB, 540Hz |
   - **Chính sách Khuyến mãi nạp ví (`DepositPromotionEngine`):** Nạp từ `500.000đ` tặng `+20%`, từ `1.000.000đ` tặng `+50%`, từ `2.000.000đ` tặng `+100%` (ghi tách bạch tiền mặt thực thu và tiền thưởng khuyến mãi trong sổ cái ví `WalletTransaction`).
   - **Bảo mật & Tuân thủ:** Băm mật khẩu bằng `PBKDF2-SHA256` (100.000 vòng lặp, salt 16 byte), kiểm tra định dạng SĐT và CCCD/CMND (9 hoặc 12 số) theo Nghị định 72/2013/NĐ-CP & 27/2018/NĐ-CP, phân quyền chặt chẽ giữa `Admin`, `Staff` (không được sửa/nâng quyền `Admin`) và `Member`.
3. **Tầng Truy cập Dữ liệu (DAL):** Triển khai `IRepository<T>` qua `DBStation`, `DBUser`, `DBBilling`, `DBTournament`. Các nghiệp vụ đồng bộ (mở/chốt phiên, chuyển máy, đặt combo F&B, nạp ví khuyến mãi, khóa cụm máy thi đấu) sử dụng `SqlTransaction` kết hợp khóa dòng `WITH (UPDLOCK, HOLDLOCK)`.

---

## 2. Phân công nhóm phát triển (5 thành viên)

| Thành viên | Vai trò & Phân hệ phụ trách | Thành phần tiêu biểu |
| :--- | :--- | :--- |
| **Nguyễn Công Bằng** | **Trưởng nhóm (Leader)** — Kiến trúc hệ thống, Giao diện POS & App Icon, Máy Trạm Client, Trợ lý AI Gemini, Điều khiển máy từ xa, Chat 2 chiều, VietQR, Phiếu bàn giao ca, Cấu hình SQL, Luồng quảng bá & đăng ký giải cộng đồng | `Form1`, `FormLogin`, `FormClientDashboard`, `FormClientDashboard.Tournaments`, `FormAiAdvisorDialog`, `CyberAiAdvisorService`, `FormStationRemoteControl`, `StationRemoteControlService`, `FormCashierChatHub`, `StationChatService`, `VietQrHelper`, `FormShiftHandoverDialog`, `FormSqlConfigDialog`, `FormTournamentRegistrationsDialog`, `Database.cs`, `UiThemeHelper`, `AppIconFactory` |
| **Hoàng Văn** | **Phân hệ Máy trạm & Hạ tầng** — Quản lý máy trạm, Khu vực (Zone), Chuyển máy an toàn, Nhật ký bảo trì & kiểm kê Gear lưu SQL, Quét Ping mạng Hybrid, Happy Hours | `FormStation`, `DBStation`, `FormStationMaintenance`, `FormStationNetworkScanDialog`, `StationNetworkHealth`, `HappyHourPricingEngine` |
| **Phùng Khắc Khôi** | **Phân hệ Thu ngân & Doanh thu** — Mở/chốt phiên, Thanh toán & tồn kho F&B, Combo F&B, Hóa đơn nhiệt POS, Báo cáo doanh thu ca & biểu đồ GDI+ | `FormBilling`, `DBBilling`, `FormOrderServiceDialog`, `ServiceComboManager`, `FormPosThermalReceiptDialog`, `ThermalReceiptFormatter`, `FormRevenueReport` |
| **Đỗ Trọng Kiên** | **Phân hệ Giải đấu Esports** — Tạo giải & xếp trận, Tự động ghép cặp vòng sau (kèm vé BYE), Khóa/mở cụm máy thi đấu linh hoạt, Biên bản quỹ thưởng, Bảng vinh danh MVP lưu SQL | `FormTournament`, `DBTournament`, `TournamentStationManager`, `FormTournamentLeaderboard`, `FormTournamentPrizeReportDialog`, `TournamentPrizeService` |
| **Nguyễn Thành Nam** | **Phân hệ Hội viên & Cộng đồng** — Quản lý hội viên, Nạp ví bậc thang khuyến mãi (+500K/+1M/+2M), Biên lai nạp ví, Lịch sử giao dịch ví & Top 5, Khóa/khôi phục tài khoản OTP, QR Cộng đồng | `FormMember`, `DBUser`, `DepositPromotionEngine`, `FormDepositReceiptDialog`, `FormAccountRecoveryDialog`, `AccountRecoveryService`, `FormCommunityQrDialog` |

---

## 3. Tính năng nổi bật

### Điều hành phòng máy & Thu ngân POS (`Form1`)
- **Sơ đồ 30 máy trạm GDI+ & Chế độ Danh sách:** Theo dõi thời gian thực 30 máy (`PC-01` – `PC-30`) chia theo 3 dàn Standard / Master / Maximum; chuyển đổi tức thì giữa **Sơ đồ** (thẻ máy bo góc có thanh trạng thái & thời gian thực) và **Danh sách** (`DataGridView` đầy đủ thông tin, chọn đồng bộ, double-click và menu chuột phải).
- **Tìm kiếm, Lọc & Thông báo Toast:** Tìm nhanh theo mã máy/tên khách, lọc theo trạng thái (`Sẵn sàng`, `Đang chơi`, `Bảo trì`, `Khóa giải đấu`) và khu vực; thanh thông báo Toast tự ẩn sau 4 giây không làm gián đoạn thao tác thu ngân.
- **Bộ phím tắt thu ngân chuyên dụng:**
  - `F2`: Mở máy / bắt đầu phiên chơi cho máy đang chọn.
  - `F3`: Mở hộp thoại gọi món F&B (`FormOrderServiceDialog`).
  - `F4`: Đóng máy & chốt tiền phiên chơi.
  - `F5`: Làm mới dữ liệu toàn bộ phòng máy.
  - `Ctrl + F`: Đưa con trỏ vào ô tìm kiếm nhanh.
  - `Esc`: Xóa bộ lọc hiện tại.
- **Phiếu Chốt Ca & Bàn Giao Ca (`FormShiftHandoverDialog`):** Tự chọn ca (`Ca Sáng`, `Ca Chiều`, `Ca Đêm`), tổng hợp 6 chỉ số KPI (số phiên, tiền giờ, F&B, tiền nạp thực thu tách riêng thưởng KM, tiền mặt dự kiến trong két, trạng thái máy), nhập tiền thực đếm trong két để tính chênh lệch **Khớp / Thừa / Thiếu**, tự gom ghi chú máy bảo trì & tồn kho thấp, xuất biên bản `.txt` (UTF-8 BOM) và in nhanh (`PrintPreviewDialog`).

### Máy Trạm Client, Điều Khiển Từ Xa & Tương Tác 2 Chiều
- **Máy Trạm Client (`FormClientDashboard`):** Hội viên theo dõi thời gian chơi, tiền giờ, F&B, số dư ví, cấu hình máy & Ping, khởi chạy game tại Game Hub, đặt đồ ăn/nước uống trực tiếp, tạo mã **VietQR** nạp ví nhanh, nhắn tin với quầy và đổi mật khẩu.
- **Điều khiển máy trạm từ xa (`FormStationRemoteControl`):** Khóa/mở khóa cưỡng chế, chuyển phiên sang máy trống khác, phát cảnh báo Pop-up tới 1 máy hoặc toàn bộ 30 máy (Broadcast), đóng ứng dụng/game từ xa, tắt/khởi động lại và chụp màn hình giám sát.
- **Chat 2 chiều Quầy — Máy trạm (`FormCashierChatHub`):** Nhắn tin thời gian thực kèm mẫu trả lời nhanh, đếm tin chưa đọc theo từng máy và hộp thoại sinh mã VietQR nhanh tại quầy.

### Giải Đấu Cộng Đồng, Hội Viên, F&B & Trợ Lý AI
- **Quảng bá & Đăng ký Giải Đấu Cộng Đồng (`FormTournament`, `FormTournamentRegistrationsDialog`, `FormClientDashboard.Tournaments`):**
  - Khi Admin tạo giải `Upcoming` mới hoặc bấm **Quảng Bá Máy Trạm**, toàn bộ màn hình `FormClientDashboard` đang mở lập tức bật **Popup quảng bá giải cộng đồng** (tên giải, bộ môn, quỹ thưởng, thời gian khởi tranh, số đội đã đăng ký).
  - Hội viên bấm **Đăng ký tham gia ngay** (hoặc mở tab **GIẢI ĐẤU CỘNG ĐỒNG**) để gửi tên đội, SĐT, ghi chú trực tiếp xuống SQL (`dbo.TournamentRegistration`) và theo dõi trạng thái duyệt / hủy đăng ký.
  - Admin mở **DS Đăng Ký** để duyệt/hủy đội, ghi nhận đội đăng ký tại quầy và bấm **Tạo cặp đấu Vòng 1 từ DS ĐK** để tự động ghép cặp (tự xử lý vé `BYE` nếu lẻ đội), kết hợp khóa cụm 5/10 máy hoặc nguyên dàn, bảng vinh danh **Top MVP** (`dbo.TournamentMvp`) và biên bản trao thưởng.
- **Hội viên, Nạp nhanh khuyến mãi & Biên lai (`FormMember`, `FormDepositReceiptDialog`, `FormCommunityQrDialog`):** Các mốc nạp nhanh `+50K`, `+100K`, `+200K`, `+500K (+20%)`, `+1M (+50%)`, `+2M (+100%)`, tự động mở biên lai nạp ví tách rõ tiền thực thu/khuyến mãi (hỗ trợ in & sao chép), lịch sử ví tô màu phân biệt nạp gốc và thưởng KM, kiểm tra `IsActive = 1` và chặn `Staff` sửa tài khoản `Admin`.
- **Combo F&B, Hóa đơn nhiệt POS & Báo cáo doanh thu (`FormBilling`, `FormRevenueReport`, `FormPosThermalReceiptDialog`):** Đặt nhanh `Combo Cày Đêm` / `Combo Năng Lượng` tự trừ tồn kho trong transaction SQL, hóa đơn nhiệt khổ 40 ký tự có VAT, báo cáo tách doanh thu Happy Hours vs Giờ chuẩn và tiền nạp thực vs thưởng KM kèm biểu đồ cột GDI+.
- **Trợ lý AI Quản trị Gemini (`FormAiAdvisorDialog`):** Đọc snapshot số liệu thời gian thực của phòng máy, cung cấp 5 câu hỏi phân tích nhanh cho chủ quán, xuất báo cáo `.txt` và dự phòng bằng bộ phân tích cục bộ khi offline.

---

## 4. Cấu trúc dự án & Cơ sở dữ liệu

```text
GamingCenterManagementSystem/
├── Database.sql                             # Kịch bản tạo 14 bảng SQL Server + dữ liệu mẫu (idempotent)
├── GamingCenterManagementSystem.sln         # Solution chính (.NET 10)
├── GamingCenterManagementSystem/            # Ứng dụng WinForms chính
│   ├── Assets/mastergame.ico                # Biểu tượng ứng dụng Master Game (16/32/48px)
│   ├── DAL/                                 # DBStation, DBUser, DBBilling, DBTournament
│   ├── Models/                              # Thực thể dữ liệu & service (AI, Chat, Remote, VietQR, Registration...)
│   ├── OOP/                                 # IRepository<T>, TariffCalculatorBase và 4 lớp tính cước đa hình
│   ├── Exceptions/                          # InsufficientBalanceException, StationInUseException
│   ├── Form*.cs / Form*.Designer.cs         # 22 màn hình & hộp thoại POS, Client, Quản trị, Báo cáo
│   └── *Engine.cs / *Manager.cs             # HappyHourPricingEngine, DepositPromotionEngine, ServiceComboManager...
└── GamingCenterManagementSystem.Tests/      # 19 tệp kiểm thử tự động xUnit (441 tests)
```

### Danh sách 14 bảng trong `Database.sql`
1. `StationZone` — Khu vực dàn máy & đơn giá giờ gốc.
2. `ComputerStation` — Danh sách 30 máy trạm (`PC-01` – `PC-30`), IP và trạng thái.
3. `AppUser` — Tài khoản Admin, Staff, Member (mật khẩu PBKDF2, số dư ví, hạng hội viên, SĐT, CCCD, `IsActive`).
4. `TariffPlan` — Danh mục gói cước (`Hourly`, `NightCombo`, `Tournament`, `MemberTier`).
5. `GamingSession` — Lịch sử và phiên chơi đang hoạt động.
6. `Tournament` — Thông tin giải đấu phòng máy.
7. `TournamentMatch` — Chi tiết trận đấu, tỉ số, đội thắng, cụm máy được gán.
8. `ServiceItem` — Danh mục đồ ăn, đồ uống F&B và tồn kho.
9. `SessionService` — Chi tiết các món/combo F&B đã gọi theo từng phiên chơi.
10. `WalletTransaction` — Sổ cái giao dịch ví hội viên (nạp gốc, khuyến mãi, thanh toán phiên, hoàn tiền).
11. `StaffCallLog` — Nhật ký yêu cầu gọi nhân viên từ máy trạm.
12. `StationMaintenanceLog` — Nhật ký kiểm kê Gear (chuột, bàn phím, tai nghe) và bảo trì máy trạm.
13. `TournamentMvp` — Bảng vinh danh tuyển thủ MVP các giải đấu phòng máy.
14. `TournamentRegistration` — Danh sách hội viên/đội đăng ký giải đấu cộng đồng từ máy trạm và tại quầy.

---

## 5. Hướng dẫn cài đặt và chạy ứng dụng

### Yêu cầu hệ thống
- Hệ điều hành **Windows 10 / 11**.
- **.NET 10 SDK** (`net10.0-windows`).
- **Microsoft SQL Server** (Express, Developer hoặc LocalDB) — *tùy chọn; ứng dụng vẫn vận hành đầy đủ ở chế độ Demo Offline nếu không có SQL Server*.

### Cách 1: Chạy đầy đủ với SQL Server
1. Mở **SQL Server Management Studio (SSMS)** (hoặc `sqlcmd`) và chạy toàn bộ tệp [Database.sql](Database.sql) (idempotent, có thể chạy lại an toàn nhiều lần).
2. Khởi chạy ứng dụng bằng Visual Studio 2022/2026 hoặc dòng lệnh:
   ```powershell
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```
3. **Cấu hình chuỗi kết nối linh hoạt** (đọc theo thứ tự ưu tiên):
   - **Ưu tiên 1 — Biến môi trường:** đặt `GCMS_SQL_CONNECTION_STRING`.
   - **Ưu tiên 2 — Hộp thoại Cấu hình SQL (phím tắt quản trị ẩn):** nhấn **`Ctrl + Shift + S`** tại màn hình đăng nhập (`FormLogin`) để mở `FormSqlConfigDialog`, chọn nhanh máy chủ (`.\SQLEXPRESS`, `.`, `(localdb)\MSSQLLocalDB`), kiểm tra kết nối và lưu cục bộ tại `%LocalAppData%\MasterGame\db_config.json`.
   - **Ưu tiên 3 — Mặc định:** `Server=.\SQLEXPRESS;Database=GamingCenterDB;Integrated Security=True;TrustServerCertificate=True;Connection Timeout=3;`.

### Cách 2: Chạy ngay ở chế độ Demo Offline (không cần SQL Server)
Chạy trực tiếp `dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj`. Với timeout kết nối 3 giây, nếu máy không có SQL Server, hệ thống tự chuyển mượt sang dữ liệu mẫu nội bộ mà không gây treo ứng dụng.

### Tài khoản demo mặc định
Màn hình đăng nhập cung cấp 3 nút điền nhanh (`Admin`, `Nhân viên`, `Hội viên`) phục vụ trình diễn:

| Vai trò | Tên đăng nhập | Mật khẩu | Quyền hạn |
| :--- | :---: | :---: | :--- |
| **Quản trị viên (Admin)** | `admin` | `123456` | Toàn quyền quản trị, cấu hình, báo cáo, bàn giao ca, giải đấu, Trợ lý AI |
| **Thu ngân (Staff)** | `staff01` | `123456` | Vận hành sơ đồ máy, thu ngân, gọi món, chat, điều khiển máy, bàn giao ca |
| **Hội viên Standard** | `gamer01` | `123456` | Truy cập Máy Trạm Client (số dư mẫu `50.000đ`) |
| **Hội viên Silver** | `gamer02` | `123456` | Chiết khấu giờ chơi 10% (số dư mẫu `120.000đ`) |
| **Hội viên Gold** | `gamer03` | `123456` | Chiết khấu giờ chơi 15% (số dư mẫu `300.000đ`) |

### Cấu hình Gemini API Key cho Trợ lý AI
1. **Trên giao diện:** Đăng nhập `Admin`/`Staff` → mở **Trợ lý AI** → dán API Key miễn phí từ [Google AI Studio](https://aistudio.google.com), chọn model (`gemini-2.5-flash`) và bấm **Lưu Key** (lưu cục bộ tại `%AppData%\MasterGame\ai_settings.json`, không đẩy lên Git).
2. **Qua biến môi trường PowerShell:**
   ```powershell
   $env:GEMINI_API_KEY = "YOUR_GEMINI_API_KEY"
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```

---

## 6. Kiểm thử tự động (441 Unit Tests)

Bộ kiểm thử **xUnit** gồm **19 tệp kiểm thử (441/441 PASS)** bao phủ toàn bộ nghiệp vụ: xác thực PBKDF2, tính cước đa hình 4 gói, Happy Hours 23h–11h, chuyển máy, bảo trì Gear SQL, F&B & Combo, hóa đơn nhiệt POS, khuyến mãi nạp ví & biên lai, giải đấu/MVP/đăng ký cộng đồng & xếp cặp Vòng 1, chat 2 chiều, VietQR, điều khiển máy từ xa, Trợ lý AI Gemini, cấu hình SQL, phiếu bàn giao ca, App Icon và kiểm tra bố cục WinForms không chồng lấn.

```powershell
dotnet build GamingCenterManagementSystem.sln
dotnet test GamingCenterManagementSystem.Tests/GamingCenterManagementSystem.Tests.csproj
```
