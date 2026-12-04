# Hệ Thống Quản Lý Phòng Máy Master Game

**Master Game — Gaming Center Management System** là ứng dụng desktop thương mại và học thuật phục vụ quản lý vận hành toàn diện cho chuỗi/phòng máy Cyber Game chuyên nghiệp (**Master Game — Cơ sở Hà Nội, Khu Công nghệ Cao, Hà Nội**).

Hệ thống được xây dựng trên nền tảng **.NET 10 (Windows Forms)**, kết nối **SQL Server** qua `Microsoft.Data.SqlClient` kèm cơ chế **Offline Fallback** (vận hành trơn tru ngay cả khi máy chưa cài đặt SQL Server), tích hợp sinh mã **VietQR / QR Cộng đồng** qua `QRCoder` và **Trợ lý AI Quản trị** sử dụng **Google Gemini REST API**.

---

## 1. Kiến trúc & Công nghệ

### Ngăn xếp công nghệ
- **Ngôn ngữ & Framework:** C#, `.NET 10` (`net10.0-windows`), Windows Forms.
- **Cơ sở dữ liệu:** Microsoft SQL Server (`GamingCenterDB`, kịch bản khởi tạo idempotent trong [Database.sql](Database.sql)), thư viện `Microsoft.Data.SqlClient 7.1.1`.
- **Tích hợp & Tiện ích:**
  - `QRCoder 1.8.1`: sinh mã QR động chuẩn **EMVCo Napas247 (VietQR)** có kiểm tra CRC16-CCITT và mã QR cộng đồng Zalo/Fanpage.
  - **Google Gemini REST API** (`HttpClient` + `System.Text.Json`): hỗ trợ các model `gemini-2.5-flash` (mặc định), `gemini-2.0-flash`, `gemini-2.5-pro`, tự động đính kèm số liệu phòng máy thời gian thực và dự phòng bằng bộ phân tích cục bộ khi offline.
- **Kiểm thử tự động:** `xUnit 2.9.3` với dự án kiểm thử độc lập `GamingCenterManagementSystem.Tests`.

### Kiến trúc 3 lớp (3-Tier Architecture)
1. **Tầng Giao diện (UI — WinForms):** Các biểu mẫu vận hành POS theo tông màu sáng (Light-Slate POS qua `UiThemeHelper`), phân quyền theo vai trò (`Admin`, `Staff`, `Member`).
2. **Tầng Nghiệp vụ & Hướng đối tượng (Models, Engines & OOP):**
   - **Đa hình cước phí (`OOP/TariffCalculatorBase`):**
     - `HourlyTariff`: tính cước theo giờ chuẩn (làm tròn tối thiểu 0,1 giờ = 6 phút).
     - `NightComboTariff`: gói Combo Đêm trọn gói `45.000đ` (22:00 – 06:00), tự động tính phụ thu theo đơn giá giờ nếu chơi quá 06:00 sáng.
     - `TournamentTariff`: gói ưu đãi giải đấu giảm `50%` giá giờ chơi.
     - `MemberTierTariff`: ưu đãi chiết khấu theo hạng hội viên (`Standard`: 0%, `Silver`: 10%, `Gold`: 15%).
   - **Chính sách Happy Hours (`HappyHourPricingEngine`):** Tự động áp dụng trong khung **23:00 – 11:00** hàng ngày (giảm 40%):
     | Khu vực máy trạm | Giá tiêu chuẩn | Giá Happy Hours (23:00 – 11:00) | Cấu hình tiêu biểu |
     | :--- | :---: | :---: | :--- |
     | **Dàn Standard** (`PC-01` – `PC-10`) | 10.000 đ/h | 6.000 đ/h | i5-14400, 32GB DDR5, RTX 4060Ti 8GB, 2K 240Hz |
     | **Dàn Master** (`PC-11` – `PC-20`) | 13.000 đ/h | 8.000 đ/h | i7-14700, 64GB DDR5, RTX 4070Ti Super 16GB, 2K 400Hz |
     | **Dàn Maximum** (`PC-21` – `PC-30`) | 15.000 đ/h | 9.000 đ/h | AMD 9800X3D, 64GB DDR5, RTX 4070Ti Super 16GB, 540Hz |
   - **Chính sách Khuyến mãi nạp ví (`DepositPromotionEngine`):** Nạp từ `500.000đ` tặng `+20%`, từ `1.000.000đ` tặng `+50%`, từ `2.000.000đ` tặng `+100%` (ghi tách bạch tiền thực thu và tiền thưởng khuyến mãi trong sổ giao dịch ví).
   - **Bảo mật & Tuân thủ:** Băm mật khẩu bằng `PBKDF2-SHA256` (100.000 vòng lặp, salt 16 byte), kiểm tra định dạng SĐT và CCCD/CMND (9 hoặc 12 số) theo Nghị định 72/2013/NĐ-CP và 27/2018/NĐ-CP.
3. **Tầng Truy cập Dữ liệu (DAL):** Triển khai giao diện chuẩn `IRepository<T>` qua `DBStation`, `DBUser`, `DBBilling`, `DBTournament`. Các nghiệp vụ đồng bộ dữ liệu (chuyển máy, mở/chốt phiên, đặt combo F&B, khóa cụm máy thi đấu, cập nhật số dư ví) sử dụng `SqlTransaction` kết hợp khóa dòng `WITH (UPDLOCK, HOLDLOCK)`.

---

## 2. Phân công nhóm phát triển (5 thành viên)

| Thành viên | Vai trò & Phân hệ phụ trách | Thành phần tiêu biểu |
| :--- | :--- | :--- |
| **Nguyễn Công Bằng** | **Trưởng nhóm (Leader)** — Kiến trúc cốt lõi, Bảng điều khiển POS, Máy Trạm Client, Trợ lý AI Gemini, Điều khiển máy trạm từ xa, Chat 2 chiều, VietQR, Bàn giao ca, Cấu hình SQL | `Form1`, `FormLogin`, `FormClientDashboard`, `FormAiAdvisorDialog`, `CyberAiAdvisorService`, `FormStationRemoteControl`, `StationRemoteControlService`, `FormCashierChatHub`, `StationChatService`, `VietQrHelper`, `FormShiftHandoverDialog`, `FormSqlConfigDialog`, `Database.cs`, `UiThemeHelper` |
| **Hoàng Văn** | **Phân hệ Máy trạm & Hạ tầng** — Quản lý máy trạm, Khu vực (Zone), Chuyển máy an toàn, Bảo trì & Kiểm kê Gear, Quét Ping mạng Hybrid, Happy Hours | `FormStation`, `DBStation`, `FormStationMaintenance`, `FormStationNetworkScanDialog`, `StationNetworkHealth`, `HappyHourPricingEngine` |
| **Phùng Khắc Khôi** | **Phân hệ Thu ngân & Doanh thu** — Mở/chốt phiên, Thanh toán F&B, Quản lý tồn kho, Combo F&B, Hóa đơn nhiệt POS, Báo cáo doanh thu | `FormBilling`, `DBBilling`, `FormOrderServiceDialog`, `ServiceComboManager`, `FormPosThermalReceiptDialog`, `ThermalReceiptFormatter`, `FormRevenueReport` |
| **Đỗ Trọng Kiên** | **Phân hệ Giải đấu Esports** — Tạo giải & xếp lịch thi đấu, Tự động chia vòng sau (kèm vé BYE), Khóa/mở cụm máy thi đấu, Biên bản quỹ thưởng, Bảng vinh danh MVP | `FormTournament`, `DBTournament`, `TournamentStationManager`, `FormTournamentLeaderboard`, `FormTournamentPrizeReportDialog`, `TournamentPrizeService` |
| **Nguyễn Thành Nam** | **Phân hệ Hội viên & Cộng đồng** — Quản lý tài khoản hội viên, Nạp ví bậc thang khuyến mãi, Lịch sử giao dịch ví, Khóa/mở & khôi phục tài khoản, Mã QR Cộng đồng | `FormMember`, `DBUser`, `DepositPromotionEngine`, `FormAccountRecoveryDialog`, `AccountRecoveryService`, `FormCommunityQrDialog` |

---

## 3. Tính năng nổi bật

- **Sơ đồ 30 máy trạm trực quan & Chế độ Danh sách:** Theo dõi thời gian thực 30 máy (`PC-01` đến `PC-30`) chia theo 3 khu vực Standard / Master / Maximum; chuyển đổi nhanh giữa dạng sơ đồ thẻ máy và chế độ bảng **Danh sách**, hỗ trợ lọc theo trạng thái (`Available`, `InUse`, `Maintenance`, `TournamentLocked`), khu vực và tìm kiếm tức thì.
- **Bộ phím tắt thu ngân chuyên dụng tại `Form1`:**
  - `F2`: Mở máy / bắt đầu phiên chơi cho máy đang chọn.
  - `F3`: Mở hộp thoại gọi món F&B (`FormOrderServiceDialog`).
  - `F4`: Đóng máy & chốt tiền phiên chơi.
  - `F5`: Làm mới dữ liệu toàn bộ sơ đồ phòng máy.
  - `Ctrl + F`: Chuyển nhanh tiêu điểm vào ô tìm kiếm máy trạm.
  - `Esc`: Xóa nhanh các bộ lọc đang áp dụng.
- **Chế độ Máy Trạm Client (`FormClientDashboard`):** Giao diện riêng cho hội viên xem thời lượng chơi, số dư ví, gọi đồ ăn/nước uống, gửi yêu cầu gọi nhân viên (lưu bảng `StaffCallLog`), tạo mã VietQR nạp tiền nhanh, nhắn tin trực tiếp với quầy, **tự động hiện popup quảng bá giải đấu cộng đồng đang mở và cho phép hội viên đăng ký thi đấu ngay trong tab Giải Đấu Cộng Đồng**.
- **Điều khiển máy trạm từ xa (`FormStationRemoteControl`):** Khóa/mở khóa cưỡng chế, chuyển phiên máy, phát cảnh báo Pop-up tới 1 máy hoặc toàn bộ phòng máy (Broadcast), đóng tiến trình/game từ xa, tắt/khởi động lại và chụp màn hình kiểm tra anti-cheat.
- **Chat 2 chiều Quầy thu ngân — Máy trạm (`FormCashierChatHub`):** Hỗ trợ tin nhắn mẫu nhanh cho cả khách và thu ngân, theo dõi trạng thái tin chưa đọc theo từng máy trạm.
- **Thanh toán & Nạp tiền VietQR (`VietQrHelper`):** Tạo mã QR chuyển khoản động chuẩn Napas247/EMVCo với cú pháp tự động (`NAP <MÁY> <TÀI_KHOẢN>` hoặc `ORDER <MÁY> #<MÃ_ĐƠN>`).
- **Combo F&B & Hóa đơn nhiệt POS:** Đặt nhanh các gói combo (`Combo Cày Đêm` 40.000đ, `Combo Năng Lượng` 50.000đ) tự động trừ tồn kho trong giao dịch SQL; xuất và in hóa đơn nhiệt khổ 40 ký tự có tính thuế GTGT (`ThermalReceiptFormatter`).
- **Phiếu Chốt Ca & Bàn Giao Ca (`FormShiftHandoverDialog`):** Chọn ca làm việc (`Ca Sáng`, `Ca Chiều`, `Ca Đêm`), tổng hợp số phiên, doanh thu giờ chơi, F&B, tiền nạp thực thu (tách riêng tiền thưởng KM), đối chiếu tiền mặt thực đếm trong két để tính chênh lệch (Khớp / Thừa / Thiếu), xuất biên bản `.txt` (UTF-8) và xem trước/in phiếu bàn giao.
- **Cấu hình SQL Server linh hoạt (`FormSqlConfigDialog`):** Mở ẩn bằng phím tắt kỹ thuật `Ctrl+Shift+S` tại màn hình đăng nhập (không hiển thị công khai với khách), cho phép chọn nhanh máy chủ (`.\SQLEXPRESS`, `.`, `(localdb)\MSSQLLocalDB`) và kiểm tra kết nối với thời gian chờ ngắn (3 giây) để tránh treo ứng dụng trên máy không cài sẵn SQLEXPRESS.
- **Trợ lý AI Quản trị Gemini (`FormAiAdvisorDialog`):** Phân tích dữ liệu vận hành trực tiếp (tỷ lệ lấp đầy, Happy Hours, doanh thu hôm nay, tồn kho F&B sắp hết, quỹ ví hội viên, lịch giải đấu), tích hợp sẵn bộ câu hỏi gợi ý nhanh cho chủ quán và tự động chuyển sang bộ phân tích cục bộ khi chưa có API Key.
- **Quản trị Giải đấu Cộng đồng & Vinh danh MVP (`FormTournament`, `FormTournamentRegistrationsDialog`, `FormTournamentLeaderboard`):** Mở giải đấu mới và **phát popup quảng bá trực tiếp tới máy trạm**, duyệt danh sách đội đăng ký từ hội viên hoặc tại quầy (`dbo.TournamentRegistration`), **tự động xếp cặp Vòng 1 từ danh sách đăng ký**, khóa nguyên cụm 5/10 máy hoặc cả dàn cho trận thi đấu, tự động sinh cặp đấu vòng tiếp theo (xử lý số đội lẻ bằng vé `BYE`), xuất biên bản cơ cấu giải thưởng và lưu bảng xếp hạng MVP (`TournamentMvp`).

---

## 4. Cấu trúc dự án

```text
GamingCenterManagementSystem/
├── Database.sql                             # Kịch bản tạo 13 bảng SQL Server + dữ liệu mẫu (idempotent)
├── GamingCenterManagementSystem.sln         # Solution chính (.NET 10)
├── GamingCenterManagementSystem/            # Ứng dụng WinForms chính
│   ├── DAL/                                 # DBStation, DBUser, DBBilling, DBTournament
│   ├── Models/                              # Thực thể dữ liệu & các service (AI, Chat, Remote, VietQR, Receipt...)
│   ├── OOP/                                 # IRepository<T>, TariffCalculatorBase và 4 lớp tính cước đa hình
│   ├── Exceptions/                          # InsufficientBalanceException, StationInUseException
│   ├── Form*.cs / Form*.Designer.cs         # Hệ thống màn hình POS, Client, Quản trị, Báo cáo
│   └── *Engine.cs / *Manager.cs             # HappyHourPricingEngine, DepositPromotionEngine, ServiceComboManager...
└── GamingCenterManagementSystem.Tests/      # Dự án kiểm thử tự động xUnit
```

### Danh sách 13 bảng trong `Database.sql`
1. `StationZone` — Khu vực dàn máy & đơn giá giờ gốc.
2. `ComputerStation` — Danh sách 30 máy trạm (`PC-01` – `PC-30`), IP và trạng thái.
3. `AppUser` — Tài khoản Admin, Staff, Member (mật khẩu, số dư ví, hạng hội viên, SĐT, CCCD, trạng thái hoạt động).
4. `TariffPlan` — Danh mục gói cước (`Hourly`, `NightCombo`, `Tournament`, `MemberTier`).
5. `GamingSession` — Lịch sử và phiên chơi đang hoạt động.
6. `Tournament` — Thông tin giải đấu phòng máy.
7. `TournamentMatch` — Chi tiết trận đấu, tỉ số, đội thắng, cụm máy được gán.
8. `ServiceItem` — Danh mục đồ ăn, đồ uống F&B và số lượng tồn kho.
9. `SessionService` — Chi tiết các món/combo F&B đã gọi theo từng phiên chơi.
10. `WalletTransaction` — Sổ cái giao dịch ví hội viên (nạp tiền, khuyến mãi, thanh toán phiên, hoàn tiền).
11. `StaffCallLog` — Nhật ký yêu cầu gọi nhân viên từ máy trạm.
12. `StationMaintenanceLog` — Nhật ký kiểm kê thiết bị ngoại vi (chuột, bàn phím, tai nghe) và trạng thái bảo trì máy trạm.
13. `TournamentMvp` — Bảng vinh danh tuyển thủ MVP các giải đấu phòng máy.

---

## 5. Hướng dẫn cài đặt và chạy ứng dụng

### Yêu cầu hệ thống
- Hệ điều hành **Windows 10 / 11**.
- **.NET 10 SDK** (`net10.0-windows`).
- **Microsoft SQL Server** (Express, Developer hoặc LocalDB) — *tùy chọn; ứng dụng vẫn chạy đầy đủ ở chế độ Demo Offline nếu không có SQL Server*.

### Cách 1: Chạy đầy đủ với SQL Server
1. Mở **SQL Server Management Studio (SSMS)** (hoặc `sqlcmd`) và thực thi toàn bộ tệp [Database.sql](Database.sql). Kịch bản hoàn toàn idempotent (có thể chạy lại nhiều lần mà không gây lỗi trùng bảng hay trùng dữ liệu mẫu).
2. Khởi chạy ứng dụng bằng Visual Studio 2022/2026 hoặc dòng lệnh:
   ```powershell
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```
3. **Cấu hình chuỗi kết nối linh hoạt** (hệ thống tự đọc theo thứ tự ưu tiên):
   - **Ưu tiên 1 — Biến môi trường:** đặt `GCMS_SQL_CONNECTION_STRING`.
   - **Ưu tiên 2 — Giao diện Cấu hình SQL (phím tắt quản trị):** nhấn `Ctrl+Shift+S` tại màn hình đăng nhập (`FormLogin`) để mở hộp thoại chọn máy chủ (`.\SQLEXPRESS`, `.`, `(localdb)\MSSQLLocalDB`), kiểm tra kết nối và lưu vào `%LocalAppData%\MasterGame\db_config.json`.
   - **Ưu tiên 3 — Mặc định:** `Server=.\SQLEXPRESS;Database=GamingCenterDB;Integrated Security=True;TrustServerCertificate=True;Connection Timeout=3;`.

### Cách 2: Chạy ngay ở chế độ Demo Offline (không cần SQL Server)
Chỉ cần chạy `dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj`. Khi không kết nối được SQL Server trong 3 giây, màn hình đăng nhập tự động hiển thị trạng thái **Chế độ Demo Offline** và toàn bộ các phân hệ (30 máy trạm, hội viên, phiên chơi, F&B, giải đấu, MVP, bảo trì Gear, bàn giao ca) sẽ hoạt động trên bộ dữ liệu mẫu nội bộ.

### Tài khoản demo mặc định
Màn hình đăng nhập hỗ trợ sẵn các nút điền nhanh cho 3 vai trò chính:

| Vai trò | Tên đăng nhập | Mật khẩu | Ghi chú |
| :--- | :---: | :---: | :--- |
| **Quản trị viên (Admin)** | `admin` | `123456` | Toàn quyền quản trị, cấu hình, báo cáo, bàn giao ca, Trợ lý AI |
| **Thu ngân (Staff)** | `staff01` | `123456` | Vận hành sơ đồ máy, thu ngân, gọi món, chat, điều khiển máy, bàn giao ca |
| **Hội viên (Member)** | `gamer01` | `123456` | Hạng Standard (số dư mẫu `50.000đ`), truy cập Máy Trạm Client |
| **Hội viên Silver** | `gamer02` | `123456` | Hạng Silver (số dư mẫu `120.000đ`, chiết khấu 10%) |
| **Hội viên Gold** | `gamer03` | `123456` | Hạng Gold (số dư mẫu `300.000đ`, chiết khấu 15%) |

### Cấu hình Gemini API Key cho Trợ lý AI
Trợ lý AI (`FormAiAdvisorDialog`) hỗ trợ 2 cách cấu hình khóa API miễn phí từ [Google AI Studio](https://aistudio.google.com):
1. **Nhập trực tiếp trên giao diện:** Đăng nhập bằng tài khoản `Admin` hoặc `Staff`, mở **Trợ lý AI**, dán API Key vào ô cài đặt, chọn model (`gemini-2.5-flash` khuyến nghị) và bấm **Lưu**. Cấu hình được lưu cục bộ tại `%AppData%\MasterGame\ai_settings.json` (không đẩy lên Git).
2. **Đặt biến môi trường hệ thống / phiên PowerShell:**
   ```powershell
   $env:GEMINI_API_KEY = "YOUR_GEMINI_API_KEY"
   dotnet run --project GamingCenterManagementSystem/GamingCenterManagementSystem.csproj
   ```
   *Lưu ý:* Nếu chưa cấu hình API Key hoặc máy không có Internet, Trợ lý AI tự động chuyển sang **Bộ phân tích cục bộ (Offline Fallback)** dựa trên dữ liệu thực tế của phòng máy.

---

## 6. Xây dựng & Kiểm thử tự động (Unit Tests)

Bộ kiểm thử sử dụng **xUnit** bao phủ toàn bộ nghiệp vụ trọng yếu (đăng nhập/PBKDF2, tính cước đa hình, Happy Hours, chuyển máy, bảo trì Gear, F&B & Combo, hóa đơn nhiệt, khuyến mãi nạp ví, giải đấu & MVP, chat 2 chiều, VietQR, điều khiển từ xa, Trợ lý AI, cấu hình SQL, bàn giao ca và kiểm tra bố cục WinForms không chồng lấn).

Chạy biên dịch và toàn bộ bộ kiểm thử tự động:

```powershell
dotnet build GamingCenterManagementSystem.sln
dotnet test GamingCenterManagementSystem.Tests/GamingCenterManagementSystem.Tests.csproj
```
