using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public sealed class ShiftHandoverSummary
    {
        public DateTime ReportDate { get; set; } = DateTime.Now;
        public string ShiftName { get; set; } = string.Empty;
        public string CashierName { get; set; } = string.Empty;
        public string ReceiverName { get; set; } = string.Empty;

        public int CompletedSessionCount { get; set; }
        public int ActiveSessionCount { get; set; }
        public int TotalStationsCount { get; set; }
        public int AvailableStationCount { get; set; }
        public int MaintenanceStationCount { get; set; }

        public decimal PlayRevenue { get; set; }
        public decimal ServiceRevenue { get; set; }
        public decimal TotalSessionRevenue => PlayRevenue + ServiceRevenue;

        /// <summary>Tổng tiền nạp ví thực thu từ khách (KHÔNG bao gồm tiền thưởng khuyến mãi).</summary>
        public decimal WalletTopUpCashReceived { get; set; }

        /// <summary>Tổng tiền nạp ví bằng tiền mặt tại quầy (không tính chuyển khoản / VietQR).</summary>
        public decimal WalletTopUpCashDrawer { get; set; }

        /// <summary>Tổng tiền nạp ví qua chuyển khoản / VietQR.</summary>
        public decimal WalletTopUpTransfer { get; set; }

        /// <summary>Tổng tiền thưởng khuyến mãi nạp ví (tách riêng, không cộng vào tiền mặt két).</summary>
        public decimal WalletTopUpPromoBonus { get; set; }

        /// <summary>Doanh thu tiền mặt thu trực tiếp từ khách vãng lai (phiên không gắn hội viên).</summary>
        public decimal WalkInCashRevenue { get; set; }

        /// <summary>Tổng tiền mặt dự kiến trong két = Nạp ví tiền mặt + Phiên khách vãng lai.</summary>
        public decimal ExpectedCashInDrawer => WalletTopUpCashDrawer + WalkInCashRevenue;
    }

    public sealed class CashVarianceResult
    {
        public decimal ExpectedCash { get; init; }
        public decimal ActualCash { get; init; }
        public decimal Variance { get; init; }
        public string StatusLabel { get; init; } = "Khớp két";
        public Color StatusColor { get; init; } = UiThemeHelper.StatusAvailable;
        public string DisplayText { get; init; } = string.Empty;
    }

    /// <summary>
    /// Phiếu Chốt Ca & Bàn Giao Ca Thu Ngân chuẩn POS thương mại cho Master Game.
    /// Tổng hợp doanh thu giờ chơi, F&B, nạp ví thực thu (tách riêng thưởng KM),
    /// đối soát két tiền mặt và hỗ trợ xuất biên bản (.txt UTF-8 BOM) hoặc in trực tiếp.
    /// </summary>
    public class FormShiftHandoverDialog : Form
    {
        public static readonly string[] ShiftOptions =
        {
            "Ca Sáng 06:00-14:00",
            "Ca Chiều 14:00-22:00",
            "Ca Đêm 22:00-06:00"
        };

        private static readonly CultureInfo VnCulture = CultureInfo.GetCultureInfo("vi-VN");

        private readonly DBBilling _dbBilling;
        private readonly DBStation _dbStation;
        private readonly DBUser _dbUser;
        private readonly DBShiftHandover _dbShiftHandover;

        private TabControl _tabShiftMain = null!;
        private TabPage _tabChotCa = null!;
        private TabPage _tabLichSuCa = null!;
        private DateTimePicker _dtpHistFrom = null!;
        private DateTimePicker _dtpHistTo = null!;
        private DataGridView _dgvLichSuCa = null!;
        private Label _lblHistSummary = null!;
        private List<ShiftHandoverRecord> _historyRecords = new();

        private ComboBox _cboCaLamViec = null!;
        private Label _lblThoiGianChot = null!;
        private TextBox _txtNhanVienBanGiao = null!;
        private TextBox _txtNhanVienNhanCa = null!;

        private Label _lblKpiSessionsVal = null!;
        private Label _lblKpiSessionsSub = null!;
        private Label _lblKpiPlayVal = null!;
        private Label _lblKpiServiceVal = null!;
        private Label _lblKpiTopUpVal = null!;
        private Label _lblKpiTopUpSub = null!;
        private Label _lblKpiExpectedCashVal = null!;
        private Label _lblKpiExpectedCashSub = null!;
        private Label _lblKpiStationVal = null!;
        private Label _lblKpiStationSub = null!;

        private Label _lblDuKienTrongKet = null!;
        private TextBox _txtTienMatThucDem = null!;
        private Label _lblChenhLechKet = null!;
        private TextBox _txtGhiChuBanGiao = null!;

        private Button _btnLuuChotCa = null!;
        private Button _btnXuatBienBan = null!;
        private Button _btnInBienBan = null!;
        private Button _btnLamMoi = null!;
        private Button _btnDong = null!;

        private string[] _printLines = Array.Empty<string>();
        private int _printLineIndex;

        public ShiftHandoverSummary CurrentSummary { get; private set; } = new();
        public IReadOnlyList<ShiftHandoverRecord> HistoryRecords => _historyRecords;

        public FormShiftHandoverDialog()
            : this(new DBBilling(), new DBStation(), new DBUser(), new DBShiftHandover())
        {
        }

        public FormShiftHandoverDialog(DBBilling dbBilling, DBStation dbStation, DBUser dbUser)
            : this(dbBilling, dbStation, dbUser, new DBShiftHandover())
        {
        }

        public FormShiftHandoverDialog(DBBilling dbBilling, DBStation dbStation, DBUser dbUser, DBShiftHandover dbShiftHandover)
        {
            ArgumentNullException.ThrowIfNull(dbBilling);
            ArgumentNullException.ThrowIfNull(dbStation);
            ArgumentNullException.ThrowIfNull(dbUser);
            ArgumentNullException.ThrowIfNull(dbShiftHandover);

            _dbBilling = dbBilling;
            _dbStation = dbStation;
            _dbUser = dbUser;
            _dbShiftHandover = dbShiftHandover;

            InitializeLayout();
            UiThemeHelper.StyleSecondaryForm(this);
            Load += (_, _) =>
            {
                if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.CanManageOperations)
                {
                    MessageBox.Show(
                        this,
                        "Chỉ Quản trị viên (Admin) hoặc Nhân viên thu ngân (Staff) mới có quyền chốt ca & bàn giao ca!",
                        "Giới hạn phân quyền",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
            LoadShiftData();
            LoadShiftHistory();
        }

        public static string DetectShiftName(DateTime timestamp)
        {
            int hour = timestamp.Hour;
            if (hour >= 6 && hour < 14)
                return ShiftOptions[0];
            if (hour >= 14 && hour < 22)
                return ShiftOptions[1];
            return ShiftOptions[2];
        }

        public static CashVarianceResult CalculateVariance(decimal expectedCash, decimal actualCash)
        {
            decimal variance = actualCash - expectedCash;
            if (variance == 0m)
            {
                return new CashVarianceResult
                {
                    ExpectedCash = expectedCash,
                    ActualCash = actualCash,
                    Variance = 0m,
                    StatusLabel = "Khớp két",
                    StatusColor = UiThemeHelper.StatusAvailable,
                    DisplayText = "Khớp két (0 VNĐ)"
                };
            }

            if (variance > 0m)
            {
                return new CashVarianceResult
                {
                    ExpectedCash = expectedCash,
                    ActualCash = actualCash,
                    Variance = variance,
                    StatusLabel = "Thừa két",
                    StatusColor = UiThemeHelper.StatusInUse,
                    DisplayText = $"Thừa két (+{variance.ToString("N0", VnCulture)} VNĐ)"
                };
            }

            return new CashVarianceResult
            {
                ExpectedCash = expectedCash,
                ActualCash = actualCash,
                Variance = variance,
                StatusLabel = "Thiếu két",
                StatusColor = UiThemeHelper.StatusMaintenance,
                DisplayText = $"Thiếu két ({variance.ToString("N0", VnCulture)} VNĐ)"
            };
        }

        public static ShiftHandoverSummary ComputeSummary(
            DateTime reportDate,
            string shiftName,
            string cashierName,
            string receiverName,
            IEnumerable<GamingSession> allSessions,
            IEnumerable<ComputerStation> allStations,
            IEnumerable<WalletTransaction> allTransactions)
        {
            ArgumentNullException.ThrowIfNull(allSessions);
            ArgumentNullException.ThrowIfNull(allStations);
            ArgumentNullException.ThrowIfNull(allTransactions);

            DateTime day = reportDate.Date;
            var sessionList = allSessions.ToList();
            var stationList = allStations.ToList();
            var txList = allTransactions.ToList();

            var completedToday = sessionList
                .Where(s => string.Equals(s.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                            && s.EndTime.HasValue
                            && s.EndTime.Value.Date == day)
                .ToList();

            int activeCount = sessionList
                .Count(s => string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase));

            decimal playRevenue = completedToday.Sum(s => s.PlayCost);
            decimal serviceRevenue = completedToday.Sum(s => s.ServiceCost);
            decimal walkInCash = completedToday
                .Where(s => !s.UserId.HasValue)
                .Sum(s => s.TotalCost);

            var topUpsToday = txList
                .Where(tx => string.Equals(tx.TransactionType, "TopUp", StringComparison.OrdinalIgnoreCase)
                             && tx.CreatedAt.Date == day
                             && tx.Amount > 0m)
                .ToList();

            decimal promoBonus = topUpsToday
                .Where(tx => DBUser.IsPromoBonusTransaction(tx.PaymentMethod))
                .Sum(tx => tx.Amount);

            var realTopUps = topUpsToday
                .Where(tx => !DBUser.IsPromoBonusTransaction(tx.PaymentMethod))
                .ToList();

            decimal totalRealTopUp = realTopUps.Sum(tx => tx.Amount);
            decimal transferTopUp = realTopUps
                .Where(tx => IsNonCashTransferMethod(tx.PaymentMethod))
                .Sum(tx => tx.Amount);
            decimal cashDrawerTopUp = totalRealTopUp - transferTopUp;

            return new ShiftHandoverSummary
            {
                ReportDate = reportDate,
                ShiftName = string.IsNullOrWhiteSpace(shiftName) ? DetectShiftName(reportDate) : shiftName.Trim(),
                CashierName = string.IsNullOrWhiteSpace(cashierName) ? "Thu ngân trực quầy" : cashierName.Trim(),
                ReceiverName = receiverName?.Trim() ?? string.Empty,
                CompletedSessionCount = completedToday.Count,
                ActiveSessionCount = activeCount,
                TotalStationsCount = stationList.Count,
                AvailableStationCount = stationList.Count(s => string.Equals(s.Status, "Available", StringComparison.OrdinalIgnoreCase)),
                MaintenanceStationCount = stationList.Count(s => string.Equals(s.Status, "Maintenance", StringComparison.OrdinalIgnoreCase)),
                PlayRevenue = playRevenue,
                ServiceRevenue = serviceRevenue,
                WalletTopUpCashReceived = totalRealTopUp,
                WalletTopUpCashDrawer = cashDrawerTopUp,
                WalletTopUpTransfer = transferTopUp,
                WalletTopUpPromoBonus = promoBonus,
                WalkInCashRevenue = walkInCash
            };
        }

        private static bool IsNonCashTransferMethod(string? paymentMethod)
        {
            if (string.IsNullOrWhiteSpace(paymentMethod))
                return false;

            string m = paymentMethod.Trim();
            return m.Contains("chuyển khoản", StringComparison.OrdinalIgnoreCase)
                || m.Contains("vietqr", StringComparison.OrdinalIgnoreCase)
                || m.Contains("ngân hàng", StringComparison.OrdinalIgnoreCase)
                || m.Contains("momo", StringComparison.OrdinalIgnoreCase)
                || m.Contains("bank", StringComparison.OrdinalIgnoreCase)
                || m.Contains("qr", StringComparison.OrdinalIgnoreCase);
        }

        public static string BuildHandoverReportText(
            ShiftHandoverSummary summary,
            decimal actualCash,
            string? notes = null)
        {
            ArgumentNullException.ThrowIfNull(summary);

            CashVarianceResult variance = CalculateVariance(summary.ExpectedCashInDrawer, actualCash);
            string receiver = string.IsNullOrWhiteSpace(summary.ReceiverName)
                ? "(Chưa điền nhân viên nhận ca)"
                : summary.ReceiverName.Trim();
            string cleanNotes = string.IsNullOrWhiteSpace(notes)
                ? "Không có sự cố máy trạm hoặc ghi chú tồn kho."
                : notes.Trim();

            var profile = CenterProfileService.Current;
            var sb = new StringBuilder();
            sb.AppendLine("========================================================================");
            sb.AppendLine($"               {profile.ReceiptHeader}");
            sb.AppendLine($"            {profile.DisplayAddress.ToUpperInvariant()} | QUẦY THU NGÂN");
            sb.AppendLine("========================================================================");
            sb.AppendLine("            BIÊN BẢN CHỐT CA & BÀN GIAO CA THU NGÂN");
            sb.AppendLine("------------------------------------------------------------------------");
            sb.AppendLine($"Ngày lập biên bản  : {summary.ReportDate:dd/MM/yyyy HH:mm:ss}");
            sb.AppendLine($"Ca làm việc        : {summary.ShiftName}");
            sb.AppendLine($"Nhân viên bàn giao : {summary.CashierName}");
            sb.AppendLine($"Nhân viên nhận ca  : {receiver}");
            sb.AppendLine("------------------------------------------------------------------------");
            sb.AppendLine("1. TÌNH HÌNH PHIÊN CHƠI & PHÒNG MÁY");
            sb.AppendLine($"   - Số phiên đã chốt trong ngày    : {summary.CompletedSessionCount} phiên");
            sb.AppendLine($"   - Số phiên đang hoạt động        : {summary.ActiveSessionCount} phiên");
            sb.AppendLine($"   - Tình trạng máy trạm            : {summary.AvailableStationCount}/{summary.TotalStationsCount} sẵn sàng | {summary.MaintenanceStationCount} bảo trì");
            sb.AppendLine();
            sb.AppendLine("2. TỔNG HỢP DOANH THU & NẠP VÍ HỘI VIÊN");
            sb.AppendLine($"   - Doanh thu giờ chơi             : {summary.PlayRevenue.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine($"   - Doanh thu dịch vụ F&B          : {summary.ServiceRevenue.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine($"   - Tổng doanh thu phiên đã chốt   : {summary.TotalSessionRevenue.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine($"   - Tổng tiền nạp ví thực thu      : {summary.WalletTopUpCashReceived.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine($"     + Nạp ví tiền mặt tại quầy     : {summary.WalletTopUpCashDrawer.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine($"     + Nạp ví chuyển khoản / VietQR : {summary.WalletTopUpTransfer.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine($"   - Tiền thưởng khuyến mãi (KM)    : {summary.WalletTopUpPromoBonus.ToString("N0", VnCulture)} VNĐ (tách riêng, không tính tiền mặt)");
            sb.AppendLine($"   - Thu tiền mặt khách vãng lai    : {summary.WalkInCashRevenue.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine();
            sb.AppendLine("3. ĐỐI SOÁT KÉT TIỀN MẶT");
            sb.AppendLine($"   - Tiền mặt dự kiến trong két     : {summary.ExpectedCashInDrawer.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine($"   - Tiền mặt thực đếm trong két    : {actualCash.ToString("N0", VnCulture)} VNĐ");
            sb.AppendLine($"   - Kết quả đối soát (Chênh lệch)  : {variance.DisplayText}");
            sb.AppendLine();
            sb.AppendLine("4. GHI CHÚ SỰ CỐ MÁY TRẠM / TỒN KHO BÀN GIAO CHO CA SAU");
            foreach (string line in cleanNotes.Replace("\r\n", "\n").Split('\n'))
            {
                sb.AppendLine($"   {line}");
            }
            sb.AppendLine("------------------------------------------------------------------------");
            sb.AppendLine("   NGƯỜI BÀN GIAO                NGƯỜI NHẬN CA               QUẢN LÝ");
            sb.AppendLine("   (Ký & ghi rõ họ tên)          (Ký & ghi rõ họ tên)        (Xác nhận)");
            sb.AppendLine();
            sb.AppendLine();
            sb.AppendLine($"   {summary.CashierName,-29} {receiver}");
            sb.AppendLine("========================================================================");

            return sb.ToString();
        }

        public string GetGeneratedReportText()
        {
            SyncHeaderFieldsIntoSummary();
            decimal actualCash = ParseActualCashInput();
            return BuildHandoverReportText(CurrentSummary, actualCash, _txtGhiChuBanGiao.Text);
        }

        private void InitializeLayout()
        {
            var profile = CenterProfileService.Current;
            Text = $"Chốt Ca & Bàn Giao Ca Thu Ngân - {profile.DisplayCenterName}";
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(920, 730);
            MinimumSize = new Size(880, 680);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = UiThemeHelper.CanvasLight;
            ForeColor = UiThemeHelper.TextPrimary;

            // Header
            var pnlHeader = new Panel
            {
                Name = "pnlHeader",
                Dock = DockStyle.Top,
                Height = 66,
                BackColor = UiThemeHelper.HeaderDark,
                Padding = new Padding(18, 10, 18, 10)
            };

            var lblTitle = new Label
            {
                AutoSize = true,
                Location = new Point(18, 10),
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                ForeColor = Color.White,
                Text = "PHIẾU CHỐT CA & BÀN GIAO CA THU NGÂN"
            };

            var lblSub = new Label
            {
                AutoSize = true,
                Location = new Point(20, 39),
                Font = new Font("Segoe UI", 8.75F, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184),
                Text = $"{CenterProfileService.Current.FullVenueLabel}  |  Đối soát doanh thu & két tiền mặt"
            };

            _lblThoiGianChot = new Label
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(620, 20),
                Size = new Size(240, 26),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = UiThemeHelper.AccentSky,
                TextAlign = ContentAlignment.MiddleRight,
                Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm")
            };

            pnlHeader.Controls.Add(_lblThoiGianChot);
            pnlHeader.Controls.Add(lblSub);
            pnlHeader.Controls.Add(lblTitle);

            // Bottom action bar
            var pnlActions = new Panel
            {
                Name = "pnlActions",
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(16, 10, 16, 10)
            };
            pnlActions.Paint += (s, e) =>
            {
                using var pen = new Pen(UiThemeHelper.BorderLight, 1);
                e.Graphics.DrawLine(pen, 0, 0, pnlActions.Width, 0);
            };

            _btnLamMoi = new Button
            {
                Name = "btnLamMoiSoLieu",
                Text = "Làm mới số liệu",
                Location = new Point(16, 11),
                Size = new Size(130, 36),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(_btnLamMoi);
            _btnLamMoi.Click += (s, e) => { LoadShiftData(); LoadShiftHistory(); };

            _btnLuuChotCa = new Button
            {
                Name = "btnLuuChotCa",
                Text = "Lưu chốt ca vào CSDL",
                Location = new Point(154, 11),
                Size = new Size(176, 36),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            UiThemeHelper.StylePrimaryButton(_btnLuuChotCa);
            _btnLuuChotCa.Click += BtnLuuChotCa_Click;

            _btnDong = new Button
            {
                Name = "btnDong",
                Text = "Đóng",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(814, 11),
                Size = new Size(90, 36),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            UiThemeHelper.StyleSecondaryButton(_btnDong);
            _btnDong.Click += (s, e) => Close();

            _btnInBienBan = new Button
            {
                Name = "btnInBienBan",
                Text = "In biên bản",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(692, 11),
                Size = new Size(114, 36),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(_btnInBienBan);
            _btnInBienBan.Click += BtnInBienBan_Click;

            _btnXuatBienBan = new Button
            {
                Name = "btnXuatBienBan",
                Text = "Xuất biên bản (.txt)",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(526, 11),
                Size = new Size(158, 36),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(_btnXuatBienBan);
            _btnXuatBienBan.Click += BtnXuatBienBan_Click;

            pnlActions.Controls.AddRange(new Control[] { _btnLamMoi, _btnLuuChotCa, _btnXuatBienBan, _btnInBienBan, _btnDong });
            CancelButton = _btnDong;

            // TabControl: Tab 1 = Chốt ca hiện tại, Tab 2 = Lịch sử chốt ca (SQL)
            _tabShiftMain = new TabControl
            {
                Name = "tabShiftMain",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
            };
            _tabChotCa = new TabPage("Chốt Ca Hiện Tại")
            {
                Name = "tabChotCa",
                BackColor = UiThemeHelper.CanvasLight
            };
            _tabLichSuCa = new TabPage("Lịch Sử Bàn Giao Ca (SQL)")
            {
                Name = "tabLichSuChotCa",
                BackColor = UiThemeHelper.CanvasLight
            };
            _tabShiftMain.SelectedIndexChanged += (_, _) =>
            {
                if (_tabShiftMain.SelectedTab == _tabLichSuCa)
                    LoadShiftHistory();
            };

            // Main content panel inside Tab 1
            var pnlBody = new Panel
            {
                Name = "pnlBody",
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(12, 8, 12, 8),
                BackColor = UiThemeHelper.CanvasLight
            };

            // Section 1: Shift info card
            var grpShiftInfo = new GroupBox
            {
                Name = "grpThongTinCa",
                Text = "Thông Tin Ca Trực & Nhân Sự Bàn Giao",
                Location = new Point(16, 12),
                Size = new Size(848, 92),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = UiThemeHelper.SurfaceWhite,
                ForeColor = UiThemeHelper.TextPrimary
            };

            var lblCa = new Label
            {
                Text = "Ca làm việc:",
                Location = new Point(14, 30),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextSecondary
            };
            _cboCaLamViec = new ComboBox
            {
                Name = "cboCaLamViec",
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(14, 52),
                Size = new Size(230, 24),
                Font = new Font("Segoe UI", 9F)
            };
            _cboCaLamViec.Items.AddRange(ShiftOptions);
            _cboCaLamViec.SelectedItem = DetectShiftName(DateTime.Now);
            _cboCaLamViec.SelectedIndexChanged += (s, e) => SyncHeaderFieldsIntoSummary();

            var lblGiao = new Label
            {
                Text = "Nhân viên bàn giao:",
                Location = new Point(268, 30),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextSecondary
            };
            _txtNhanVienBanGiao = new TextBox
            {
                Name = "txtNhanVienBanGiao",
                Location = new Point(268, 52),
                Size = new Size(265, 24),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ReadOnly = true,
                BackColor = UiThemeHelper.SurfaceMuted,
                ForeColor = UiThemeHelper.TextPrimary,
                Text = ResolveDefaultCashierName()
            };

            var lblNhan = new Label
            {
                Text = "Nhân viên nhận ca:",
                Location = new Point(556, 30),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextSecondary
            };
            _txtNhanVienNhanCa = new TextBox
            {
                Name = "txtNhanVienNhanCa",
                Location = new Point(556, 52),
                Size = new Size(276, 24),
                Font = new Font("Segoe UI", 9F),
                PlaceholderText = "Nhập họ tên nhân viên ca tiếp theo..."
            };
            _txtNhanVienNhanCa.TextChanged += (s, e) => SyncHeaderFieldsIntoSummary();

            grpShiftInfo.Controls.AddRange(new Control[]
            {
                lblCa, _cboCaLamViec,
                lblGiao, _txtNhanVienBanGiao,
                lblNhan, _txtNhanVienNhanCa
            });

            // Section 2: KPI summary grid (2 rows x 3 cols)
            var tblKpi = new TableLayoutPanel
            {
                Name = "tblKpiSummary",
                Location = new Point(16, 114),
                Size = new Size(848, 178),
                ColumnCount = 3,
                RowCount = 2,
                BackColor = UiThemeHelper.CanvasLight
            };
            tblKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tblKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tblKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            tblKpi.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tblKpi.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

            tblKpi.Controls.Add(CreateKpiCard("PHIÊN CHƠI HÔM NAY", UiThemeHelper.AccentBlue, out _lblKpiSessionsVal, out _lblKpiSessionsSub), 0, 0);
            tblKpi.Controls.Add(CreateKpiCard("DOANH THU GIỜ CHƠI", UiThemeHelper.StatusAvailable, out _lblKpiPlayVal, out var lblPlaySub), 1, 0);
            lblPlaySub.Text = "Tổng tiền giờ các phiên đã chốt";

            tblKpi.Controls.Add(CreateKpiCard("DOANH THU DỊCH VỤ F&B", UiThemeHelper.StatusInUse, out _lblKpiServiceVal, out var lblSvcSub), 2, 0);
            lblSvcSub.Text = "Đồ ăn, nước uống đã thanh toán";

            tblKpi.Controls.Add(CreateKpiCard("NẠP VÍ THỰC THU", UiThemeHelper.AccentBlue, out _lblKpiTopUpVal, out _lblKpiTopUpSub), 0, 1);
            tblKpi.Controls.Add(CreateKpiCard("TIỀN MẶT DỰ KIẾN TRONG KÉT", UiThemeHelper.HeaderDark, out _lblKpiExpectedCashVal, out _lblKpiExpectedCashSub, highlightCard: true), 1, 1);
            tblKpi.Controls.Add(CreateKpiCard("TRẠNG THÁI PHÒNG MÁY", UiThemeHelper.StatusAvailable, out _lblKpiStationVal, out _lblKpiStationSub), 2, 1);

            // Section 3: Cash reconciliation & notes
            var grpCash = new GroupBox
            {
                Name = "grpDoiSoatKet",
                Text = "Đối Soát Két Tiền Mặt & Ghi Chú Bàn Giao",
                Location = new Point(16, 302),
                Size = new Size(848, 250),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = UiThemeHelper.SurfaceWhite,
                ForeColor = UiThemeHelper.TextPrimary
            };

            var lblDuKienTitle = new Label
            {
                Text = "Tiền mặt dự kiến trong két:",
                Location = new Point(16, 30),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextSecondary
            };
            _lblDuKienTrongKet = new Label
            {
                Name = "lblDuKienTrongKet",
                Location = new Point(16, 52),
                Size = new Size(240, 28),
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = UiThemeHelper.AccentBlue,
                Text = "0 VNĐ"
            };

            var lblThucDemTitle = new Label
            {
                Text = "Tiền mặt thực đếm trong két (VNĐ):",
                Location = new Point(276, 30),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextSecondary
            };
            _txtTienMatThucDem = new TextBox
            {
                Name = "txtTienMatThucDem",
                Location = new Point(276, 52),
                Size = new Size(245, 28),
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Right,
                Text = "0"
            };
            _txtTienMatThucDem.TextChanged += (s, e) => UpdateVarianceDisplay();

            var lblChenhLechTitle = new Label
            {
                Text = "Chênh lệch két:",
                Location = new Point(544, 30),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextSecondary
            };
            _lblChenhLechKet = new Label
            {
                Name = "lblChenhLechKet",
                Location = new Point(544, 51),
                Size = new Size(286, 30),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = UiThemeHelper.SurfaceMuted,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = UiThemeHelper.StatusAvailable,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "Khớp két (0 VNĐ)"
            };

            var lblGhiChuTitle = new Label
            {
                Text = "Ghi chú sự cố máy trạm, thiết bị hoặc tồn kho F&B bàn giao cho ca sau:",
                Location = new Point(16, 94),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextSecondary
            };
            _txtGhiChuBanGiao = new TextBox
            {
                Name = "txtGhiChuBanGiao",
                Location = new Point(16, 118),
                Size = new Size(814, 116),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Segoe UI", 9.5F),
                BorderStyle = BorderStyle.FixedSingle,
                PlaceholderText = "Ghi rõ máy đang bảo trì, tồn kho đồ uống/đồ ăn sắp hết, hoặc khoản cần lưu ý cho ca sau..."
            };

            grpCash.Controls.AddRange(new Control[]
            {
                lblDuKienTitle, _lblDuKienTrongKet,
                lblThucDemTitle, _txtTienMatThucDem,
                lblChenhLechTitle, _lblChenhLechKet,
                lblGhiChuTitle, _txtGhiChuBanGiao
            });

            pnlBody.Controls.Add(grpCash);
            pnlBody.Controls.Add(tblKpi);
            pnlBody.Controls.Add(grpShiftInfo);
            _tabChotCa.Controls.Add(pnlBody);

            // Build Tab 2: History view
            BuildHistoryTabLayout();

            _tabShiftMain.TabPages.Add(_tabChotCa);
            _tabShiftMain.TabPages.Add(_tabLichSuCa);

            Controls.Add(_tabShiftMain);
            Controls.Add(pnlActions);
            Controls.Add(pnlHeader);
        }

        private void BuildHistoryTabLayout()
        {
            var pnlHistFilter = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(12, 12, 12, 8)
            };

            var lblFrom = new Label { Text = "Từ ngày:", Location = new Point(12, 17), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
            _dtpHistFrom = new DateTimePicker
            {
                Name = "dtpLichSuTu",
                Format = DateTimePickerFormat.Short,
                Location = new Point(76, 13),
                Width = 115,
                Font = new Font("Segoe UI", 9F),
                Value = DateTime.Today.AddDays(-30)
            };

            var lblTo = new Label { Text = "Đến ngày:", Location = new Point(202, 17), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
            _dtpHistTo = new DateTimePicker
            {
                Name = "dtpLichSuDen",
                Format = DateTimePickerFormat.Short,
                Location = new Point(272, 13),
                Width = 115,
                Font = new Font("Segoe UI", 9F),
                Value = DateTime.Today
            };

            var btnLocLichSu = new Button
            {
                Name = "btnLocLichSuCa",
                Text = "Lọc lịch sử",
                Location = new Point(398, 11),
                Size = new Size(98, 30),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StylePrimaryButton(btnLocLichSu);
            btnLocLichSu.Click += (_, _) => LoadShiftHistory();

            var btnXemBienBanCu = new Button
            {
                Name = "btnXemLaiBienBanCa",
                Text = "Xuất lại biên bản (.txt)",
                Location = new Point(504, 11),
                Size = new Size(165, 30),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(btnXemBienBanCu);
            btnXemBienBanCu.Click += (_, _) => ExportSelectedHistoricalHandover();

            _lblHistSummary = new Label
            {
                Name = "lblLichSuCaSummary",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(678, 16),
                Size = new Size(216, 22),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = UiThemeHelper.AccentBlue,
                Text = "0 phiếu chốt ca"
            };

            pnlHistFilter.Controls.AddRange(new Control[] { lblFrom, _dtpHistFrom, lblTo, _dtpHistTo, btnLocLichSu, btnXemBienBanCu, _lblHistSummary });

            var pnlHistGrid = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 8, 12, 10)
            };
            _dgvLichSuCa = new DataGridView
            {
                Name = "dgvLichSuChotCa",
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            UiThemeHelper.StyleDataGridView(_dgvLichSuCa);
            pnlHistGrid.Controls.Add(_dgvLichSuCa);

            _tabLichSuCa.Controls.Add(pnlHistGrid);
            _tabLichSuCa.Controls.Add(pnlHistFilter);
        }

        public bool SaveCurrentShiftHandover(out string message)
        {
            SyncHeaderFieldsIntoSummary();
            decimal actualCash = ParseActualCashInput();
            CashVarianceResult variance = CalculateVariance(CurrentSummary.ExpectedCashInDrawer, actualCash);

            var record = new ShiftHandoverRecord
            {
                HandoverTime = DateTime.Now,
                ShiftName = CurrentSummary.ShiftName,
                CashierUserId = CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null,
                CashierName = CurrentSummary.CashierName,
                ReceiverName = string.IsNullOrWhiteSpace(CurrentSummary.ReceiverName) ? null : CurrentSummary.ReceiverName,
                CompletedSessionCount = CurrentSummary.CompletedSessionCount,
                ActiveSessionCount = CurrentSummary.ActiveSessionCount,
                PlayRevenue = CurrentSummary.PlayRevenue,
                ServiceRevenue = CurrentSummary.ServiceRevenue,
                WalletTopUpCashReceived = CurrentSummary.WalletTopUpCashReceived,
                WalletTopUpCashDrawer = CurrentSummary.WalletTopUpCashDrawer,
                WalletTopUpTransfer = CurrentSummary.WalletTopUpTransfer,
                WalletTopUpPromoBonus = CurrentSummary.WalletTopUpPromoBonus,
                WalkInCashRevenue = CurrentSummary.WalkInCashRevenue,
                ExpectedCash = CurrentSummary.ExpectedCashInDrawer,
                ActualCash = actualCash,
                Variance = variance.Variance,
                StatusLabel = variance.StatusLabel,
                Notes = string.IsNullOrWhiteSpace(_txtGhiChuBanGiao.Text) ? null : _txtGhiChuBanGiao.Text.Trim()
            };

            bool ok = _dbShiftHandover.SaveHandover(record);
            if (!ok)
            {
                message = "Không thể lưu phiếu bàn giao ca vào cơ sở dữ liệu.";
                return false;
            }

            LoadShiftHistory();
            message = $"Đã lưu phiếu bàn giao ca #{record.HandoverId} ({record.ShiftName} — {record.StatusLabel}) thành công!";
            return true;
        }

        public void LoadShiftHistory()
        {
            if (_dgvLichSuCa == null || _dgvLichSuCa.IsDisposed)
                return;

            try
            {
                if (_dtpHistFrom.Value.Date > _dtpHistTo.Value.Date)
                    return;

                _historyRecords = _dbShiftHandover.GetHistory(_dtpHistFrom.Value.Date, _dtpHistTo.Value.Date);
                _dgvLichSuCa.DataSource = _historyRecords.Select(r => new
                {
                    MaPhieu = r.HandoverId,
                    ThoiGian = r.HandoverTime.ToString("dd/MM/yyyy HH:mm"),
                    CaTruc = r.ShiftName,
                    BanGiao = r.CashierName,
                    NhanCa = string.IsNullOrWhiteSpace(r.ReceiverName) ? "--" : r.ReceiverName,
                    Phien = r.CompletedSessionCount,
                    DoanhThu = $"{r.TotalSessionRevenue:N0} đ",
                    DuKienKet = $"{r.ExpectedCash:N0} đ",
                    ThucDem = $"{r.ActualCash:N0} đ",
                    ChenhLech = $"{r.Variance:+#,0;-#,0;0} đ",
                    TrangThai = r.StatusLabel,
                    GhiChu = r.Notes ?? string.Empty
                }).ToList();

                SetHistHeader("MaPhieu", "Mã");
                SetHistHeader("ThoiGian", "Thời gian chốt");
                SetHistHeader("CaTruc", "Ca trực");
                SetHistHeader("BanGiao", "Người bàn giao");
                SetHistHeader("NhanCa", "Người nhận ca");
                SetHistHeader("Phien", "Phiên");
                SetHistHeader("DoanhThu", "DT phiên");
                SetHistHeader("DuKienKet", "Dự kiến két");
                SetHistHeader("ThucDem", "Thực đếm");
                SetHistHeader("ChenhLech", "Chênh lệch");
                SetHistHeader("TrangThai", "Đối soát");
                SetHistHeader("GhiChu", "Ghi chú");

                foreach (DataGridViewRow row in _dgvLichSuCa.Rows)
                {
                    string st = row.Cells["TrangThai"].Value?.ToString() ?? string.Empty;
                    if (st.Contains("Thiếu", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 242, 242);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
                    }
                    else if (st.Contains("Thừa", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(255, 247, 237);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(154, 52, 18);
                    }
                }

                _lblHistSummary.Text = $"{_historyRecords.Count} phiếu chốt ca";
            }
            catch (Exception ex)
            {
                _lblHistSummary.Text = $"Lỗi tải lịch sử: {ex.Message}";
            }
        }

        private void SetHistHeader(string name, string header)
        {
            if (_dgvLichSuCa.Columns[name] is DataGridViewColumn col)
                col.HeaderText = header;
        }

        private void BtnLuuChotCa_Click(object? sender, EventArgs e)
        {
            try
            {
                if (SaveCurrentShiftHandover(out string msg))
                {
                    MessageBox.Show(this, msg, "Lưu chốt ca thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    _tabShiftMain.SelectedTab = _tabLichSuCa;
                }
                else
                {
                    MessageBox.Show(this, msg, "Lưu chốt ca thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Lỗi lưu lịch sử bàn giao ca: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportSelectedHistoricalHandover()
        {
            if (_dgvLichSuCa.CurrentRow == null || !_dgvLichSuCa.Columns.Contains("MaPhieu"))
            {
                MessageBox.Show(this, "Vui lòng chọn một phiếu chốt ca trong danh sách lịch sử.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int id = Convert.ToInt32(_dgvLichSuCa.CurrentRow.Cells["MaPhieu"].Value);
            var rec = _historyRecords.FirstOrDefault(r => r.HandoverId == id);
            if (rec == null) return;

            var summary = new ShiftHandoverSummary
            {
                ReportDate = rec.HandoverTime,
                ShiftName = rec.ShiftName,
                CashierName = rec.CashierName,
                ReceiverName = rec.ReceiverName ?? string.Empty,
                CompletedSessionCount = rec.CompletedSessionCount,
                ActiveSessionCount = rec.ActiveSessionCount,
                PlayRevenue = rec.PlayRevenue,
                ServiceRevenue = rec.ServiceRevenue,
                WalletTopUpCashReceived = rec.WalletTopUpCashReceived,
                WalletTopUpCashDrawer = rec.WalletTopUpCashDrawer,
                WalletTopUpTransfer = rec.WalletTopUpTransfer,
                WalletTopUpPromoBonus = rec.WalletTopUpPromoBonus,
                WalkInCashRevenue = rec.WalkInCashRevenue
            };
            string report = BuildHandoverReportText(summary, rec.ActualCash, rec.Notes);

            using var sfd = new SaveFileDialog
            {
                Title = $"Xuất lại biên bản chốt ca #{rec.HandoverId}",
                Filter = "Tệp văn bản (*.txt)|*.txt",
                DefaultExt = "txt",
                FileName = $"BienBanBanGiaoCa_{rec.HandoverId}_{rec.HandoverTime:yyyyMMdd_HHmm}.txt"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                File.WriteAllText(sfd.FileName, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show(this, $"Đã xuất lại biên bản chốt ca #{rec.HandoverId} tại:\n{sfd.FileName}", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"Không thể lưu tệp: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static Panel CreateKpiCard(
            string title,
            Color accentColor,
            out Label valueLabel,
            out Label subLabel,
            bool highlightCard = false)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(4),
                BackColor = highlightCard ? Color.FromArgb(239, 246, 255) : UiThemeHelper.SurfaceWhite,
                Padding = new Padding(12, 8, 10, 8)
            };

            card.Paint += (s, e) =>
            {
                using var borderPen = new Pen(highlightCard ? UiThemeHelper.AccentBlue : UiThemeHelper.BorderLight, 1);
                e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
                using var stripBrush = new SolidBrush(accentColor);
                e.Graphics.FillRectangle(stripBrush, 0, 0, 4, card.Height);
            };

            var lblTitle = new Label
            {
                Location = new Point(12, 8),
                Size = new Size(245, 16),
                Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextSecondary,
                Text = title
            };

            valueLabel = new Label
            {
                Location = new Point(12, 27),
                Size = new Size(245, 28),
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = highlightCard ? UiThemeHelper.AccentBlue : UiThemeHelper.TextPrimary,
                AutoEllipsis = true,
                Text = "0"
            };

            subLabel = new Label
            {
                Location = new Point(12, 57),
                Size = new Size(245, 18),
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                ForeColor = UiThemeHelper.TextMuted,
                AutoEllipsis = true,
                Text = string.Empty
            };

            card.Controls.Add(lblTitle);
            card.Controls.Add(valueLabel);
            card.Controls.Add(subLabel);
            return card;
        }

        private static string ResolveDefaultCashierName()
        {
            if (CurrentUserSession.IsLoggedIn)
            {
                if (!string.IsNullOrWhiteSpace(CurrentUserSession.FullName))
                    return $"{CurrentUserSession.FullName} ({CurrentUserSession.Username})";
                if (!string.IsNullOrWhiteSpace(CurrentUserSession.Username))
                    return CurrentUserSession.Username;
            }
            return "Thu ngân trực quầy";
        }

        public void LoadShiftData()
        {
            DateTime now = DateTime.Now;
            _lblThoiGianChot.Text = now.ToString("dd/MM/yyyy HH:mm");

            List<GamingSession> sessions = _dbBilling.GetAllSessions();
            List<ComputerStation> stations = _dbStation.GetAll();
            List<WalletTransaction> transactions = _dbUser.GetWalletTransactions();

            string selectedShift = _cboCaLamViec.SelectedItem?.ToString() ?? DetectShiftName(now);
            CurrentSummary = ComputeSummary(
                now,
                selectedShift,
                _txtNhanVienBanGiao.Text,
                _txtNhanVienNhanCa.Text,
                sessions,
                stations,
                transactions);

            _lblKpiSessionsVal.Text = $"{CurrentSummary.CompletedSessionCount} đã chốt";
            _lblKpiSessionsSub.Text = $"Đang chơi: {CurrentSummary.ActiveSessionCount} phiên";

            _lblKpiPlayVal.Text = $"{CurrentSummary.PlayRevenue.ToString("N0", VnCulture)} đ";
            _lblKpiServiceVal.Text = $"{CurrentSummary.ServiceRevenue.ToString("N0", VnCulture)} đ";

            _lblKpiTopUpVal.Text = $"{CurrentSummary.WalletTopUpCashReceived.ToString("N0", VnCulture)} đ";
            _lblKpiTopUpSub.Text = $"Thưởng KM tách riêng: {CurrentSummary.WalletTopUpPromoBonus.ToString("N0", VnCulture)} đ";

            _lblKpiExpectedCashVal.Text = $"{CurrentSummary.ExpectedCashInDrawer.ToString("N0", VnCulture)} đ";
            _lblKpiExpectedCashSub.Text = $"Nạp TM: {CurrentSummary.WalletTopUpCashDrawer.ToString("N0", VnCulture)} đ | Vãng lai: {CurrentSummary.WalkInCashRevenue.ToString("N0", VnCulture)} đ";

            _lblKpiStationVal.Text = $"{CurrentSummary.AvailableStationCount}/{CurrentSummary.TotalStationsCount} sẵn sàng";
            _lblKpiStationSub.Text = $"Đang bảo trì: {CurrentSummary.MaintenanceStationCount} máy";

            _lblDuKienTrongKet.Text = $"{CurrentSummary.ExpectedCashInDrawer.ToString("N0", VnCulture)} VNĐ";
            _txtTienMatThucDem.Text = CurrentSummary.ExpectedCashInDrawer.ToString("N0", VnCulture);

            if (string.IsNullOrWhiteSpace(_txtGhiChuBanGiao.Text))
            {
                PopulateSuggestedHandoverNotes(stations);
            }

            UpdateVarianceDisplay();
        }

        private void PopulateSuggestedHandoverNotes(List<ComputerStation> stations)
        {
            var notes = new List<string>();
            var maintenanceStations = stations
                .Where(s => string.Equals(s.Status, "Maintenance", StringComparison.OrdinalIgnoreCase))
                .Select(s => s.StationName)
                .ToList();
            if (maintenanceStations.Count > 0)
            {
                notes.Add($"Máy đang bảo trì ({maintenanceStations.Count}): {string.Join(", ", maintenanceStations)}.");
            }

            try
            {
                var lowStock = _dbBilling.GetLowStockItems(5);
                if (lowStock.Count > 0)
                {
                    string items = string.Join(", ", lowStock.Take(5).Select(i => $"{i.ServiceName} (còn {i.StockQuantity})"));
                    notes.Add($"Cảnh báo tồn kho F&B thấp: {items}.");
                }
            }
            catch
            {
                // Ignore non-fatal low-stock hint failures
            }

            if (notes.Count > 0)
            {
                _txtGhiChuBanGiao.Text = string.Join(Environment.NewLine, notes);
            }
        }

        private void SyncHeaderFieldsIntoSummary()
        {
            if (CurrentSummary == null) return;
            CurrentSummary.ShiftName = _cboCaLamViec.SelectedItem?.ToString() ?? DetectShiftName(DateTime.Now);
            CurrentSummary.CashierName = string.IsNullOrWhiteSpace(_txtNhanVienBanGiao.Text)
                ? "Thu ngân trực quầy"
                : _txtNhanVienBanGiao.Text.Trim();
            CurrentSummary.ReceiverName = _txtNhanVienNhanCa.Text.Trim();
        }

        private decimal ParseActualCashInput()
        {
            if (DBUser.TryParseCurrencyAmount(_txtTienMatThucDem.Text, out decimal parsed) && parsed >= 0m)
            {
                return parsed;
            }
            return 0m;
        }

        private void UpdateVarianceDisplay()
        {
            decimal actualCash = ParseActualCashInput();
            CashVarianceResult result = CalculateVariance(CurrentSummary.ExpectedCashInDrawer, actualCash);
            _lblChenhLechKet.Text = result.DisplayText;
            _lblChenhLechKet.ForeColor = result.StatusColor;
        }

        private void BtnXuatBienBan_Click(object? sender, EventArgs e)
        {
            string report = GetGeneratedReportText();
            using var sfd = new SaveFileDialog
            {
                Title = "Xuất biên bản chốt ca & bàn giao ca thu ngân",
                Filter = "Tệp văn bản (*.txt)|*.txt",
                DefaultExt = "txt",
                FileName = $"BienBanBanGiaoCa_{DateTime.Now:yyyyMMdd_HHmm}.txt"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                File.WriteAllText(sfd.FileName, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show(
                    this,
                    $"Đã xuất biên bản bàn giao ca thành công tại:\n{sfd.FileName}",
                    "Xuất biên bản bàn giao",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(
                    this,
                    $"Không thể lưu biên bản bàn giao ca. {ex.Message}",
                    "Lỗi lưu tệp",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void BtnInBienBan_Click(object? sender, EventArgs e)
        {
            string report = GetGeneratedReportText();
            _printLines = report.Replace("\r\n", "\n").Split('\n');
            _printLineIndex = 0;

            using var printDoc = new PrintDocument
            {
                DocumentName = $"BienBanBanGiaoCa_{DateTime.Now:yyyyMMdd_HHmm}"
            };
            printDoc.PrintPage += PrintDocument_PrintPage;

            using var preview = new PrintPreviewDialog
            {
                Document = printDoc,
                Width = 820,
                Height = 640,
                StartPosition = FormStartPosition.CenterParent,
                Text = "Xem trước khi in - Biên bản bàn giao ca"
            };
            UiThemeHelper.ApplyAppIcon(preview);

            try
            {
                preview.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Không thể mở xem trước bản in. {ex.Message}",
                    "Lỗi in biên bản",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private void PrintDocument_PrintPage(object? sender, PrintPageEventArgs e)
        {
            if (e.Graphics == null) return;

            using var printFont = new Font("Consolas", 9.5F, FontStyle.Regular);
            float lineHeight = printFont.GetHeight(e.Graphics) + 2f;
            float leftMargin = e.MarginBounds.Left;
            float y = e.MarginBounds.Top;

            while (_printLineIndex < _printLines.Length)
            {
                if (y + lineHeight > e.MarginBounds.Bottom)
                {
                    e.HasMorePages = true;
                    return;
                }

                e.Graphics.DrawString(_printLines[_printLineIndex], printFont, Brushes.Black, leftMargin, y);
                y += lineHeight;
                _printLineIndex++;
            }

            e.HasMorePages = false;
            _printLineIndex = 0;
        }
    }
}
