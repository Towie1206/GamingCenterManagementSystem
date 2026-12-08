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

        /// <summary>Net wallet top-ups received from customers (EXCLUDING promotional bonus credits).</summary>
        public decimal WalletTopUpCashReceived { get; set; }

        /// <summary>Cash wallet top-ups collected at the counter (excluding bank transfer / VietQR).</summary>
        public decimal WalletTopUpCashDrawer { get; set; }

        /// <summary>Wallet top-ups received via bank transfer / VietQR.</summary>
        public decimal WalletTopUpTransfer { get; set; }

        /// <summary>Promotional bonus wallet credits (tracked separately, excluded from cash drawer).</summary>
        public decimal WalletTopUpPromoBonus { get; set; }

        /// <summary>Direct cash revenue from walk-in guests (sessions without member accounts).</summary>
        public decimal WalkInCashRevenue { get; set; }

        /// <summary>Expected cash in drawer = Counter Cash Top-Ups + Walk-in Cash Revenue.</summary>
        public decimal ExpectedCashInDrawer => WalletTopUpCashDrawer + WalkInCashRevenue;
    }

    public sealed class CashVarianceResult
    {
        public decimal ExpectedCash { get; init; }
        public decimal ActualCash { get; init; }
        public decimal Variance { get; init; }
        public string StatusLabel { get; init; } = "Balanced";
        public Color StatusColor { get; init; } = UiThemeHelper.StatusAvailable;
        public string DisplayText { get; init; } = string.Empty;
    }

    /// <summary>
    /// Commercial POS Shift Closure &amp; Cashier Handover dialog.
    /// Summarizes play revenue, F&amp;B revenue, net wallet top-ups (separating promo bonuses),
    /// cash drawer reconciliation, and supports UTF-8 BOM .txt export or direct printing.
    /// </summary>
    public class FormShiftHandoverDialog : Form
    {
        public static readonly string[] ShiftOptions =
        {
            "Morning Shift 06:00-14:00",
            "Afternoon Shift 14:00-22:00",
            "Night Shift 22:00-06:00"
        };

        private static readonly CultureInfo VnCulture = CultureInfo.InvariantCulture;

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
                        "Only Administrators (Admin) or Cashiers (Staff) can close and hand over shifts!",
                        "Access Restricted",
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
                    StatusLabel = "Balanced",
                    StatusColor = UiThemeHelper.StatusAvailable,
                    DisplayText = "Balanced (0 VND)"
                };
            }

            if (variance > 0m)
            {
                return new CashVarianceResult
                {
                    ExpectedCash = expectedCash,
                    ActualCash = actualCash,
                    Variance = variance,
                    StatusLabel = "Over",
                    StatusColor = UiThemeHelper.StatusInUse,
                    DisplayText = $"Over (+{variance.ToString("N0", VnCulture)} VND)"
                };
            }

            return new CashVarianceResult
            {
                ExpectedCash = expectedCash,
                ActualCash = actualCash,
                Variance = variance,
                StatusLabel = "Short",
                StatusColor = UiThemeHelper.StatusMaintenance,
                DisplayText = $"Short ({variance.ToString("N0", VnCulture)} VND)"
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
                CashierName = string.IsNullOrWhiteSpace(cashierName) ? "On-Duty Cashier" : cashierName.Trim(),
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
                || m.Contains("transfer", StringComparison.OrdinalIgnoreCase)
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
                ? "(Incoming cashier not specified)"
                : summary.ReceiverName.Trim();
            string cleanNotes = string.IsNullOrWhiteSpace(notes)
                ? "No station issues or inventory notes."
                : notes.Trim();

            var profile = CenterProfileService.Current;
            var sb = new StringBuilder();
            sb.AppendLine("========================================================================");
            sb.AppendLine($"               {profile.ReceiptHeader}");
            sb.AppendLine($"            {profile.DisplayAddress.ToUpperInvariant()} | CASHIER DESK");
            sb.AppendLine("========================================================================");
            sb.AppendLine("               SHIFT CLOSURE & CASHIER HANDOVER REPORT");
            sb.AppendLine("------------------------------------------------------------------------");
            sb.AppendLine($"Report Date        : {summary.ReportDate:dd/MM/yyyy HH:mm:ss}");
            sb.AppendLine($"Work Shift         : {summary.ShiftName}");
            sb.AppendLine($"Outgoing Cashier   : {summary.CashierName}");
            sb.AppendLine($"Incoming Cashier   : {receiver}");
            sb.AppendLine("------------------------------------------------------------------------");
            sb.AppendLine("1. SESSIONS & STATION STATUS");
            sb.AppendLine($"   - Completed Sessions Today       : {summary.CompletedSessionCount} sessions");
            sb.AppendLine($"   - Active Sessions                : {summary.ActiveSessionCount} sessions");
            sb.AppendLine($"   - Station Status                 : {summary.AvailableStationCount}/{summary.TotalStationsCount} ready | {summary.MaintenanceStationCount} maintenance");
            sb.AppendLine();
            sb.AppendLine("2. REVENUE & MEMBER WALLET TOP-UP SUMMARY");
            sb.AppendLine($"   - Play Time Revenue              : {summary.PlayRevenue.ToString("N0", VnCulture)} VND");
            sb.AppendLine($"   - F&B Service Revenue            : {summary.ServiceRevenue.ToString("N0", VnCulture)} VND");
            sb.AppendLine($"   - Total Closed Session Revenue   : {summary.TotalSessionRevenue.ToString("N0", VnCulture)} VND");
            sb.AppendLine($"   - Net Wallet Top-Up Received     : {summary.WalletTopUpCashReceived.ToString("N0", VnCulture)} VND");
            sb.AppendLine($"     + Cash Top-Ups at Counter      : {summary.WalletTopUpCashDrawer.ToString("N0", VnCulture)} VND");
            sb.AppendLine($"     + Bank Transfer / VietQR       : {summary.WalletTopUpTransfer.ToString("N0", VnCulture)} VND");
            sb.AppendLine($"   - Promotional Bonus Credits      : {summary.WalletTopUpPromoBonus.ToString("N0", VnCulture)} VND (tracked separately, excluded from cash)");
            sb.AppendLine($"   - Walk-in Cash Revenue           : {summary.WalkInCashRevenue.ToString("N0", VnCulture)} VND");
            sb.AppendLine();
            sb.AppendLine("3. CASH DRAWER RECONCILIATION");
            sb.AppendLine($"   - Expected Cash in Drawer        : {summary.ExpectedCashInDrawer.ToString("N0", VnCulture)} VND");
            sb.AppendLine($"   - Actual Cash Counted            : {actualCash.ToString("N0", VnCulture)} VND");
            sb.AppendLine($"   - Reconciliation Result          : {variance.DisplayText}");
            sb.AppendLine();
            sb.AppendLine("4. STATION ISSUES / F&B INVENTORY HANDOVER NOTES");
            foreach (string line in cleanNotes.Replace("\r\n", "\n").Split('\n'))
            {
                sb.AppendLine($"   {line}");
            }
            sb.AppendLine("------------------------------------------------------------------------");
            sb.AppendLine("   OUTGOING CASHIER              INCOMING CASHIER            MANAGER");
            sb.AppendLine("   (Signature & Full Name)       (Signature & Full Name)     (Verified)");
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
            Text = $"Shift Closure & Cashier Handover - {profile.DisplayCenterName}";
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
                Text = "SHIFT CLOSURE & CASHIER HANDOVER"
            };

            var lblSub = new Label
            {
                AutoSize = true,
                Location = new Point(20, 39),
                Font = new Font("Segoe UI", 8.75F, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184),
                Text = $"{CenterProfileService.Current.FullVenueLabel}  |  Revenue & Cash Drawer Reconciliation"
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
                Text = "Refresh Data",
                Location = new Point(16, 11),
                Size = new Size(130, 36),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(_btnLamMoi);
            _btnLamMoi.Click += (s, e) => { LoadShiftData(); LoadShiftHistory(); };

            _btnLuuChotCa = new Button
            {
                Name = "btnLuuChotCa",
                Text = "Save Shift to DB",
                Location = new Point(154, 11),
                Size = new Size(176, 36),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            UiThemeHelper.StylePrimaryButton(_btnLuuChotCa);
            _btnLuuChotCa.Click += BtnLuuChotCa_Click;

            _btnDong = new Button
            {
                Name = "btnDong",
                Text = "Close",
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
                Text = "Print Report",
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
                Text = "Export Report (.txt)",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(526, 11),
                Size = new Size(158, 36),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(_btnXuatBienBan);
            _btnXuatBienBan.Click += BtnXuatBienBan_Click;

            pnlActions.Controls.AddRange(new Control[] { _btnLamMoi, _btnLuuChotCa, _btnXuatBienBan, _btnInBienBan, _btnDong });
            CancelButton = _btnDong;

            // TabControl: Tab 1 = Current Shift Handover, Tab 2 = Shift Handover History (SQL)
            _tabShiftMain = new TabControl
            {
                Name = "tabShiftMain",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
            };
            _tabChotCa = new TabPage("Current Shift Handover")
            {
                Name = "tabChotCa",
                BackColor = UiThemeHelper.CanvasLight
            };
            _tabLichSuCa = new TabPage("Handover History (SQL)")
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
                Text = "Shift Details & Handover Staff",
                Location = new Point(16, 12),
                Size = new Size(848, 92),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = UiThemeHelper.SurfaceWhite,
                ForeColor = UiThemeHelper.TextPrimary
            };

            var lblCa = new Label
            {
                Text = "Work Shift:",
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
                Text = "Outgoing Cashier:",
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
                Text = "Incoming Cashier:",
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
                PlaceholderText = "Enter incoming cashier's full name..."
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

            tblKpi.Controls.Add(CreateKpiCard("TODAY'S SESSIONS", UiThemeHelper.AccentBlue, out _lblKpiSessionsVal, out _lblKpiSessionsSub), 0, 0);
            tblKpi.Controls.Add(CreateKpiCard("PLAY TIME REVENUE", UiThemeHelper.StatusAvailable, out _lblKpiPlayVal, out var lblPlaySub), 1, 0);
            lblPlaySub.Text = "Total play charges from closed sessions";

            tblKpi.Controls.Add(CreateKpiCard("F&B SERVICE REVENUE", UiThemeHelper.StatusInUse, out _lblKpiServiceVal, out var lblSvcSub), 2, 0);
            lblSvcSub.Text = "Paid food & beverage orders";

            tblKpi.Controls.Add(CreateKpiCard("NET WALLET TOP-UPS", UiThemeHelper.AccentBlue, out _lblKpiTopUpVal, out _lblKpiTopUpSub), 0, 1);
            tblKpi.Controls.Add(CreateKpiCard("EXPECTED CASH IN DRAWER", UiThemeHelper.HeaderDark, out _lblKpiExpectedCashVal, out _lblKpiExpectedCashSub, highlightCard: true), 1, 1);
            tblKpi.Controls.Add(CreateKpiCard("STATION STATUS", UiThemeHelper.StatusAvailable, out _lblKpiStationVal, out _lblKpiStationSub), 2, 1);

            // Section 3: Cash reconciliation & notes
            var grpCash = new GroupBox
            {
                Name = "grpDoiSoatKet",
                Text = "Cash Drawer Reconciliation & Handover Notes",
                Location = new Point(16, 302),
                Size = new Size(848, 250),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = UiThemeHelper.SurfaceWhite,
                ForeColor = UiThemeHelper.TextPrimary
            };

            var lblDuKienTitle = new Label
            {
                Text = "Expected Cash in Drawer:",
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
                Text = "0 VND"
            };

            var lblThucDemTitle = new Label
            {
                Text = "Actual Cash Counted (VND):",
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
                Text = "Drawer Variance:",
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
                Text = "Balanced (0 VND)"
            };

            var lblGhiChuTitle = new Label
            {
                Text = "Station issues, hardware faults, or F&B inventory notes for the next shift:",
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
                PlaceholderText = "Note stations under maintenance, low F&B stock, or reminders for the next shift..."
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

            var lblFrom = new Label { Text = "From:", Location = new Point(12, 17), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
            _dtpHistFrom = new DateTimePicker
            {
                Name = "dtpLichSuTu",
                Format = DateTimePickerFormat.Short,
                Location = new Point(76, 13),
                Width = 115,
                Font = new Font("Segoe UI", 9F),
                Value = DateTime.Today.AddDays(-30)
            };

            var lblTo = new Label { Text = "To:", Location = new Point(202, 17), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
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
                Text = "Filter",
                Location = new Point(398, 11),
                Size = new Size(98, 30),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StylePrimaryButton(btnLocLichSu);
            btnLocLichSu.Click += (_, _) => LoadShiftHistory();

            var btnXemBienBanCu = new Button
            {
                Name = "btnXemLaiBienBanCa",
                Text = "Re-export Report (.txt)",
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
                Text = "0 shift handovers"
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
                message = "Unable to save shift handover record to the database.";
                return false;
            }

            LoadShiftHistory();
            message = $"Shift handover #{record.HandoverId} ({record.ShiftName} - {record.StatusLabel}) saved successfully!";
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
                    DoanhThu = $"{r.TotalSessionRevenue:N0} VND",
                    DuKienKet = $"{r.ExpectedCash:N0} VND",
                    ThucDem = $"{r.ActualCash:N0} VND",
                    ChenhLech = $"{r.Variance:+#,0;-#,0;0} VND",
                    TrangThai = r.StatusLabel,
                    GhiChu = r.Notes ?? string.Empty
                }).ToList();

                SetHistHeader("MaPhieu", "ID");
                SetHistHeader("ThoiGian", "Closed At");
                SetHistHeader("CaTruc", "Shift");
                SetHistHeader("BanGiao", "Outgoing");
                SetHistHeader("NhanCa", "Incoming");
                SetHistHeader("Phien", "Sessions");
                SetHistHeader("DoanhThu", "Session Rev.");
                SetHistHeader("DuKienKet", "Expected");
                SetHistHeader("ThucDem", "Counted");
                SetHistHeader("ChenhLech", "Variance");
                SetHistHeader("TrangThai", "Status");
                SetHistHeader("GhiChu", "Notes");

                foreach (DataGridViewRow row in _dgvLichSuCa.Rows)
                {
                    string st = row.Cells["TrangThai"].Value?.ToString() ?? string.Empty;
                    if (st.Contains("Short", StringComparison.OrdinalIgnoreCase) || st.Contains("Thiếu", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 242, 242);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
                    }
                    else if (st.Contains("Over", StringComparison.OrdinalIgnoreCase) || st.Contains("Thừa", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(255, 247, 237);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(154, 52, 18);
                    }
                }

                _lblHistSummary.Text = $"{_historyRecords.Count} shift handovers";
            }
            catch (Exception ex)
            {
                _lblHistSummary.Text = $"Error loading history: {ex.Message}";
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
                    MessageBox.Show(this, msg, "Shift Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    _tabShiftMain.SelectedTab = _tabLichSuCa;
                }
                else
                {
                    MessageBox.Show(this, msg, "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Error saving shift handover history: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportSelectedHistoricalHandover()
        {
            if (_dgvLichSuCa.CurrentRow == null || !_dgvLichSuCa.Columns.Contains("MaPhieu"))
            {
                MessageBox.Show(this, "Please select a shift handover record from the history list.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                Title = $"Re-export Shift Handover Report #{rec.HandoverId}",
                Filter = "Text Files (*.txt)|*.txt",
                DefaultExt = "txt",
                FileName = $"ShiftHandover_{rec.HandoverId}_{rec.HandoverTime:yyyyMMdd_HHmm}.txt"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                File.WriteAllText(sfd.FileName, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show(this, $"Shift handover report #{rec.HandoverId} exported to:\n{sfd.FileName}", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"Unable to save file: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            return "On-Duty Cashier";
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

            _lblKpiSessionsVal.Text = $"{CurrentSummary.CompletedSessionCount} closed";
            _lblKpiSessionsSub.Text = $"Active: {CurrentSummary.ActiveSessionCount} sessions";

            _lblKpiPlayVal.Text = $"{CurrentSummary.PlayRevenue.ToString("N0", VnCulture)} VND";
            _lblKpiServiceVal.Text = $"{CurrentSummary.ServiceRevenue.ToString("N0", VnCulture)} VND";

            _lblKpiTopUpVal.Text = $"{CurrentSummary.WalletTopUpCashReceived.ToString("N0", VnCulture)} VND";
            _lblKpiTopUpSub.Text = $"Promo bonus (excl.): {CurrentSummary.WalletTopUpPromoBonus.ToString("N0", VnCulture)} VND";

            _lblKpiExpectedCashVal.Text = $"{CurrentSummary.ExpectedCashInDrawer.ToString("N0", VnCulture)} VND";
            _lblKpiExpectedCashSub.Text = $"Cash: {CurrentSummary.WalletTopUpCashDrawer.ToString("N0", VnCulture)} | Walk-in: {CurrentSummary.WalkInCashRevenue.ToString("N0", VnCulture)}";

            _lblKpiStationVal.Text = $"{CurrentSummary.AvailableStationCount}/{CurrentSummary.TotalStationsCount} ready";
            _lblKpiStationSub.Text = $"Maintenance: {CurrentSummary.MaintenanceStationCount} PCs";

            _lblDuKienTrongKet.Text = $"{CurrentSummary.ExpectedCashInDrawer.ToString("N0", VnCulture)} VND";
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
                notes.Add($"Stations under maintenance ({maintenanceStations.Count}): {string.Join(", ", maintenanceStations)}.");
            }

            try
            {
                var lowStock = _dbBilling.GetLowStockItems(5);
                if (lowStock.Count > 0)
                {
                    string items = string.Join(", ", lowStock.Take(5).Select(i => $"{i.ServiceName} ({i.StockQuantity} left)"));
                    notes.Add($"Low F&B stock alert: {items}.");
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
                ? "On-Duty Cashier"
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
                Title = "Export Shift Closure & Handover Report",
                Filter = "Text Files (*.txt)|*.txt",
                DefaultExt = "txt",
                FileName = $"ShiftHandover_{DateTime.Now:yyyyMMdd_HHmm}.txt"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                File.WriteAllText(sfd.FileName, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show(
                    this,
                    $"Shift handover report exported successfully to:\n{sfd.FileName}",
                    "Export Complete",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(
                    this,
                    $"Unable to save shift handover report. {ex.Message}",
                    "File Save Error",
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
                DocumentName = $"ShiftHandover_{DateTime.Now:yyyyMMdd_HHmm}"
            };
            printDoc.PrintPage += PrintDocument_PrintPage;

            using var preview = new PrintPreviewDialog
            {
                Document = printDoc,
                Width = 820,
                Height = 640,
                StartPosition = FormStartPosition.CenterParent,
                Text = "Print Preview - Shift Handover Report"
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
                    $"Unable to open print preview. {ex.Message}",
                    "Print Error",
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
