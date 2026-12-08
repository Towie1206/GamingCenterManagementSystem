using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Exceptions;
using GamingCenterManagementSystem.Models;
using GamingCenterManagementSystem.OOP;

namespace GamingCenterManagementSystem
{
    public partial class Form1 : Form
    {
        private readonly DBStation _dbStation;
        private readonly DBUser _dbUser;
        private readonly DBBilling _dbBilling;

        private List<ComputerStation> _stations = new();
        private List<StationZone> _zones = new();
        private List<AppUser> _users = new();
        private List<TariffPlan> _tariffPlans = new();
        private readonly List<AppUser> _selectableUsers = new();
        private ComputerStation? _selectedStation = null;
        private readonly Dictionary<int, GamingSession> _activeSessions = new();
        private readonly Dictionary<int, Button> _stationButtons = new();
        private readonly System.Windows.Forms.Timer _realtimeTimer = new();
        private readonly System.Windows.Forms.Timer _toastTimer = new();
        private readonly Font _stationButtonFont = new("Segoe UI", 8.5F, FontStyle.Bold);
        private readonly ToolTip _stationToolTip = new();
        private int? _selectedZoneFilterId = null;
        private string _selectedStatusFilter = "All";
        private string _searchQuery = string.Empty;
        private int? _hoveredStationId = null;
        private bool _isSyncingTableSelection = false;

        private Button _btnViewFloorplan = null!;
        private Button _btnViewTable = null!;
        private ComboBox _cboStatusFilter = null!;
        private TextBox _txtStationSearch = null!;
        private Button _btnClearFilter = null!;
        private Button _btnOrderQueue = null!;
        private DataGridView _dgvStationTable = null!;
        private Panel _pnlToast = null!;
        private Label _lblToastMessage = null!;

        private Func<string, string, MessageBoxButtons, MessageBoxIcon, DialogResult>? _promptHandler;
        private Action<FormPosThermalReceiptDialog>? _receiptDialogLauncher;
        private Action<ChatMessage>? _onChatMessageSentHandler;
        private Action<int>? _onChatUnreadChangedHandler;
        private Action<CenterProfile>? _onProfileChangedHandler;
        private FormCashierChatHub? _activeChatHub;

        public bool IsLogoutRequested { get; private set; }
        public bool IsTableViewMode { get; private set; }
        public string LastToastMessage { get; private set; } = string.Empty;

        public Form1() : this(new DBStation(), new DBUser(), new DBBilling())
        {
        }

        public Form1(DBStation dbStation, DBUser dbUser, DBBilling dbBilling)
        {
            ArgumentNullException.ThrowIfNull(dbStation);
            ArgumentNullException.ThrowIfNull(dbUser);
            ArgumentNullException.ThrowIfNull(dbBilling);

            _dbStation = dbStation;
            _dbUser = dbUser;
            _dbBilling = dbBilling;

            InitializeComponent();
            UiThemeHelper.ApplyAppIcon(this);
            ApplyCenterBranding();
            DoubleBuffered = true;
            KeyPreview = true;
            SetupCenterToolbarAndTableView();
            SetupToastBanner();
            SetupNavigation();
            SetupStationControls();
            SetupRealtimeTimer();
            LoadDashboardData();
            ApplyRolePermissions();
            Shown += (s, e) => AdjustFloorplanCardWidths();
            SizeChanged += (s, e) => AdjustFloorplanCardWidths();
        }

        private void SetupNavigation()
        {
            btnNavStation.Click += (s, e) =>
            {
                if (!EnsureStaffOrAdminAccess("Quản lý máy trạm & khu vực"))
                    return;

                FormStation form = new FormStation();
                form.OnStationNotification += msg => LoadDashboardData();
                form.Show(this);
            };

            btnNavMember.Click += (s, e) =>
            {
                if (!EnsureStaffOrAdminAccess("Quản lý hội viên & nạp ví"))
                    return;

                FormMember form = new FormMember();
                form.OnBalanceTopUpSuccess += (user, amt) => LoadDashboardData();
                form.OnMemberChanged += msg => LoadDashboardData();
                form.Show(this);
            };

            btnNavTournament.Click += (s, e) =>
            {
                if (!EnsureStaffOrAdminAccess("Quản lý giải đấu phòng máy"))
                    return;

                FormTournament form = new FormTournament();
                form.OnTournamentEvent += msg => LoadDashboardData();
                form.Show(this);
            };

            btnNavBilling.Click += (s, e) =>
            {
                if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
                {
                    ShowNotification(
                        "Chỉ tài khoản Quản trị viên (Admin) mới được phép truy cập báo cáo doanh thu & cấu hình gói cước!",
                        "Giới hạn phân quyền",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                FormBilling form = new FormBilling();
                form.OnBillingNotification += msg => LoadDashboardData();
                form.Show(this);
            };

            btnLamMoiSoDo.Click += (s, e) =>
            {
                LoadDashboardData();
                ShowToast("Đã làm mới dữ liệu phòng máy.");
            };

            btnClientMode.Click += (s, e) =>
            {
                int stationId = _selectedStation?.StationId ?? 1;
                using var clientForm = new FormClientDashboard(_dbStation, _dbBilling, _dbUser, stationId);
                clientForm.ShowDialog(this);
                LoadDashboardData();
            };

            btnChatHub.Click += (s, e) => OpenChatHub(_selectedStation?.StationId);
            btnChatStation.Click += (s, e) => OpenChatHub(_selectedStation?.StationId ?? 1);
            btnAiAdvisor.Click += (s, e) => OpenAiAdvisorDialog();
            btnBanGiaoCa.Click += (s, e) => OpenShiftHandoverDialog();
            btnCenterSettings.Click += (s, e) => OpenCenterSettingsDialog();

            _onProfileChangedHandler = _ =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        ApplyCenterBranding();
                        RenderStationGrid();
                        if (_selectedStation != null) SelectStation(_selectedStation);
                    }));
                }
                catch { }
            };
            CenterProfileService.OnProfileChanged += _onProfileChangedHandler;

            _onChatMessageSentHandler = msg =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        UpdateChatHubBadge();
                        int unread = StationChatService.GetUnreadCountForStaff();
                        if (unread > 0)
                        {
                            lblRealtimeSummary.Text = $"[{msg.StationName}] {msg.SenderDisplayName}: {msg.MessageText} (Nhấn để xem)";
                            ShowToast($"Tin nhắn mới từ {msg.StationName}: {msg.MessageText}");
                        }
                    }));
                }
                catch { }
            };

            _onChatUnreadChangedHandler = stId =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(UpdateChatHubBadge));
                }
                catch { }
            };

            StationChatService.OnMessageSent += _onChatMessageSentHandler;
            StationChatService.OnUnreadCountChanged += _onChatUnreadChangedHandler;

            StaffCallQueue.OnCallReceived += call =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        lblRealtimeSummary.Text = $"Máy {call.StationName} gọi quầy: {call.Reason} ({call.Timestamp:HH:mm:ss}) [Nhấn xử lý]";
                        ShowToast($"Yêu cầu hỗ trợ từ {call.StationName}: {call.Reason}", isWarning: true);
                    }));
                }
                catch { }
            };

            StaffCallQueue.OnCallResolved += call =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        lblRealtimeSummary.Text = $"Đã xử lý yêu cầu từ {call.StationName} ({call.ResolvedBy} lúc {call.ResolvedAt:HH:mm:ss})";
                    }));
                }
                catch { }
            };

            lblRealtimeSummary.Cursor = Cursors.Hand;
            lblRealtimeSummary.Click += (s, e) =>
            {
                if (StationChatService.GetUnreadCountForStaff() > 0)
                {
                    OpenChatHub(_selectedStation?.StationId);
                    return;
                }

                var pending = StaffCallQueue.GetPendingCalls();
                if (pending.Count == 0)
                {
                    ShowToast("Hiện không có yêu cầu hỗ trợ nào đang chờ xử lý.");
                    return;
                }

                var latest = pending.Last();
                var ans = ShowNotification(
                    $"Yêu cầu từ máy {latest.StationName} ({latest.MemberUsername}):\nLý do: {latest.Reason}\nThời gian: {latest.Timestamp:HH:mm:ss}\n\nXác nhận nhân viên '{CurrentUserSession.Username}' đã xử lý xong yêu cầu này?",
                    "Xử lý cuộc gọi máy trạm",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (ans == DialogResult.Yes)
                {
                    StaffCallQueue.ResolveCall(latest.CallId, CurrentUserSession.Username);
                }
            };

            btnDangXuat.Click += (s, e) =>
            {
                var confirm = ShowNotification(
                    $"Bạn có chắc chắn muốn đăng xuất tài khoản '{CurrentUserSession.Username}'?",
                    "Xác nhận đăng xuất",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (confirm == DialogResult.Yes)
                {
                    IsLogoutRequested = true;
                    Close();
                }
            };
        }

        internal void SetPromptHandler(Func<string, string, MessageBoxButtons, MessageBoxIcon, DialogResult>? handler)
        {
            _promptHandler = handler;
        }

        internal void SetReceiptDialogLauncher(Action<FormPosThermalReceiptDialog>? launcher)
        {
            _receiptDialogLauncher = launcher;
        }

        public FormPosThermalReceiptDialog BuildSessionClosureReceiptDialog(
            SessionCloseResult result,
            IEnumerable<SessionServiceDetail>? sessionServices = null)
        {
            ArgumentNullException.ThrowIfNull(result);
            string cashier = CurrentUserSession.IsLoggedIn && !string.IsNullOrWhiteSpace(CurrentUserSession.Username)
                ? CurrentUserSession.Username
                : "Thu ngân";
            return new FormPosThermalReceiptDialog(result, sessionServices, cashier);
        }

        public void OpenAuditLogDialog()
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                ShowNotification(
                    "Chỉ tài khoản Quản trị viên (Admin) mới được phép xem Nhật ký hệ thống (Audit Log)!",
                    "Giới hạn phân quyền",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            using var dlg = new FormAuditLogDialog();
            dlg.ShowDialog(this);
        }

        public void OpenOrderQueueDialog()
        {
            if (!EnsureStaffOrAdminAccess("Hàng đợi duyệt đơn F&B")) return;

            using var dlg = new FormFnBOrderQueueDialog(_dbBilling);
            dlg.OrderStatusUpdated += () => LoadDashboardData();
            dlg.ShowDialog(this);
            LoadDashboardData();
        }

        private DialogResult ShowNotification(
            string text,
            string caption,
            MessageBoxButtons buttons,
            MessageBoxIcon icon)
        {
            if (_promptHandler != null)
                return _promptHandler(text, caption, buttons, icon);

            return MessageBox.Show(this, text, caption, buttons, icon);
        }

        private void DisposeManagedResources()
        {
            _realtimeTimer.Stop();
            _realtimeTimer.Dispose();
            _stationButtonFont.Dispose();
            _stationToolTip.Dispose();
        }

        private void SetupStationControls()
        {
            btnMoMay.Click += BtnMoMay_Click;
            btnGoiMon.Click += BtnGoiMon_Click;
            btnDongMay.Click += BtnDongMay_Click;
            btnBaoTri.Click += BtnBaoTri_Click;
            btnDieuKhienMay.Click += (s, e) => OpenRemoteControlDialog(_selectedStation?.StationId);
            flpDanhSachMay.SizeChanged += (s, e) => AdjustFloorplanCardWidths();
            cboGoiCuoc.SelectedIndex = 0;
        }

        public void OpenAiAdvisorDialog()
        {
            if (!EnsureStaffOrAdminAccess("Trợ lý AI quản trị phòng máy")) return;

            using var dlg = new FormAiAdvisorDialog(
                new CyberAiAdvisorService(),
                _dbStation,
                _dbBilling,
                _dbUser,
                new DBTournament());
            dlg.ShowDialog(this);
        }

        public void ApplyCenterBranding()
        {
            var profile = CenterProfileService.Current;
            lblMainTitle.Text = $"{profile.DisplayCenterName.ToUpperInvariant()} — QUẢN LÝ PHÒNG MÁY";
            lblLeaderRole.Text = profile.HeaderSubtitle;
            Text = $"{profile.DisplayCenterName} — Quản lý phòng máy | CyberPOS";
        }

        public void OpenCenterSettingsDialog()
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                ShowNotification(
                    "Chỉ tài khoản Quản trị viên (Admin) mới được phép cấu hình thông tin quán và tài khoản VietQR!",
                    "Giới hạn phân quyền",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            using var dlg = new FormCenterSettingsDialog();
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.IsSaved)
            {
                ApplyCenterBranding();
                RenderStationGrid();
                if (_selectedStation != null) SelectStation(_selectedStation);
                ShowToast($"Đã cập nhật thương hiệu quán: {CenterProfileService.Current.DisplayCenterName}.");
            }
        }

        public void OpenShiftHandoverDialog()
        {
            if (!EnsureStaffOrAdminAccess("Chốt ca & Bàn giao ca thu ngân")) return;

            using var dlg = new FormShiftHandoverDialog(_dbBilling, _dbStation, _dbUser);
            dlg.ShowDialog(this);
            LoadDashboardData();
        }

        public void OpenRemoteControlDialog(int? stationId = null)
        {
            if (!EnsureStaffOrAdminAccess("Điều khiển máy trạm từ xa")) return;

            int targetId = stationId ?? _selectedStation?.StationId ?? 1;
            var targetStation = _stations.FirstOrDefault(s => s.StationId == targetId) ?? _selectedStation;
            if (targetStation == null)
            {
                ShowNotification("Vui lòng chọn một máy trạm để điều khiển!", "Chưa chọn máy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var dlg = new FormStationRemoteControl(targetStation, _stations, _zones, _dbBilling, _dbStation);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                LoadDashboardData();
                if (dlg.TargetStationId.HasValue)
                {
                    var newSt = _stations.FirstOrDefault(s => s.StationId == dlg.TargetStationId.Value);
                    if (newSt != null) SelectStation(newSt);
                }
            }
        }

        private void SetupCenterToolbarAndTableView()
        {
            var pnlToolbar = new Panel
            {
                Name = "pnlCenterToolbar",
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(10, 7, 10, 7)
            };
            pnlToolbar.Paint += (s, e) =>
            {
                using var pen = new Pen(UiThemeHelper.BorderLight, 1);
                e.Graphics.DrawLine(pen, 0, pnlToolbar.Height - 1, pnlToolbar.Width, pnlToolbar.Height - 1);
            };

            _btnViewFloorplan = new Button
            {
                Name = "btnViewFloorplan",
                Text = "Sơ đồ",
                Location = new Point(10, 7),
                Size = new Size(76, 30),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            _btnViewTable = new Button
            {
                Name = "btnViewTable",
                Text = "Danh sách",
                Location = new Point(88, 7),
                Size = new Size(88, 30),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            _btnViewFloorplan.Click += (s, e) => SwitchViewMode(false);
            _btnViewTable.Click += (s, e) => SwitchViewMode(true);

            _cboStatusFilter = new ComboBox
            {
                Name = "cboStatusFilter",
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(190, 9),
                Size = new Size(142, 24)
            };
            _cboStatusFilter.Items.AddRange(new object[]
            {
                "Tất cả trạng thái",
                "Sẵn sàng",
                "Đang chơi",
                "Bảo trì",
                "Khóa giải đấu"
            });
            _cboStatusFilter.SelectedIndex = 0;
            _cboStatusFilter.SelectedIndexChanged += (s, e) =>
            {
                _selectedStatusFilter = _cboStatusFilter.SelectedIndex switch
                {
                    1 => "Available",
                    2 => "InUse",
                    3 => "Maintenance",
                    4 => "TournamentLocked",
                    _ => "All"
                };
                UpdateClearFilterVisibility();
                RenderStationGrid();
            };

            _txtStationSearch = new TextBox
            {
                Name = "txtStationSearch",
                Font = new Font("Segoe UI", 9F),
                BorderStyle = BorderStyle.FixedSingle,
                PlaceholderText = "Tìm máy, IP hoặc khách (Ctrl+F)...",
                Location = new Point(342, 9),
                Size = new Size(230, 24)
            };
            _txtStationSearch.TextChanged += (s, e) =>
            {
                _searchQuery = _txtStationSearch.Text.Trim();
                UpdateClearFilterVisibility();
                RenderStationGrid();
            };

            _btnClearFilter = new Button
            {
                Name = "btnClearFilter",
                Text = "Xóa lọc",
                Location = new Point(580, 8),
                Size = new Size(72, 28),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Visible = false
            };
            UiThemeHelper.StyleSecondaryButton(_btnClearFilter);
            _btnClearFilter.Click += (s, e) => ClearFilters();

            _btnOrderQueue = new Button
            {
                Name = "btnOrderQueue",
                Text = "Đơn F&B (0)",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(822, 7),
                Size = new Size(112, 30),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(_btnOrderQueue);
            _btnOrderQueue.Click += (s, e) => OpenOrderQueueDialog();

            pnlToolbar.Controls.AddRange(new Control[]
            {
                _btnViewFloorplan, _btnViewTable, _cboStatusFilter, _txtStationSearch, _btnClearFilter, _btnOrderQueue
            });

            _dgvStationTable = new DataGridView
            {
                Name = "dgvStationTable",
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Visible = false
            };
            UiThemeHelper.StyleDataGridView(_dgvStationTable);

            _dgvStationTable.Columns.Add("StationId", "ID");
            _dgvStationTable.Columns["StationId"]!.Visible = false;
            _dgvStationTable.Columns.Add("StationName", "Mã máy");
            _dgvStationTable.Columns.Add("ZoneName", "Dàn máy");
            _dgvStationTable.Columns.Add("HourlyRate", "Đơn giá");
            _dgvStationTable.Columns.Add("StatusText", "Trạng thái");
            _dgvStationTable.Columns.Add("Customer", "Khách đang chơi");
            _dgvStationTable.Columns.Add("Elapsed", "Thời gian");
            _dgvStationTable.Columns.Add("TempCost", "Tạm tính");
            _dgvStationTable.Columns.Add("IpAddress", "IP");

            _dgvStationTable.Columns["StationName"]!.FillWeight = 65;
            _dgvStationTable.Columns["ZoneName"]!.FillWeight = 115;
            _dgvStationTable.Columns["HourlyRate"]!.FillWeight = 75;
            _dgvStationTable.Columns["StatusText"]!.FillWeight = 85;
            _dgvStationTable.Columns["Customer"]!.FillWeight = 115;
            _dgvStationTable.Columns["Elapsed"]!.FillWeight = 75;
            _dgvStationTable.Columns["TempCost"]!.FillWeight = 85;
            _dgvStationTable.Columns["IpAddress"]!.FillWeight = 95;
            _dgvStationTable.Columns["HourlyRate"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _dgvStationTable.Columns["TempCost"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            _dgvStationTable.SelectionChanged += (s, e) =>
            {
                if (_isSyncingTableSelection || _dgvStationTable.SelectedRows.Count == 0) return;
                if (_dgvStationTable.SelectedRows[0].Tag is ComputerStation st)
                {
                    SelectStation(st);
                }
            };
            _dgvStationTable.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                if (_dgvStationTable.Rows[e.RowIndex].Tag is ComputerStation st)
                {
                    SelectStation(st);
                    HandleStationDoubleClick(st);
                }
            };
            _dgvStationTable.CellMouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
                {
                    _dgvStationTable.ClearSelection();
                    _dgvStationTable.Rows[e.RowIndex].Selected = true;
                    if (_dgvStationTable.Rows[e.RowIndex].Tag is ComputerStation st)
                    {
                        SelectStation(st);
                        var menu = BuildStationContextMenu(st);
                        menu.Show(Cursor.Position);
                    }
                }
            };

            pnlCenter.Controls.Add(_dgvStationTable);
            pnlCenter.Controls.Add(pnlToolbar);
            pnlToolbar.SendToBack();
            flpDanhSachMay.BringToFront();

            ApplyViewToggleVisual();
        }

        private void SetupToastBanner()
        {
            _pnlToast = new Panel
            {
                Name = "pnlToastBanner",
                Dock = DockStyle.Bottom,
                Height = 34,
                BackColor = UiThemeHelper.SubHeaderDark,
                Padding = new Padding(16, 0, 12, 0),
                Visible = false
            };

            _lblToastMessage = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var btnCloseToast = new Button
            {
                Text = "×",
                Dock = DockStyle.Right,
                Width = 30,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(203, 213, 225),
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCloseToast.FlatAppearance.BorderSize = 0;
            btnCloseToast.Click += (s, e) => _pnlToast.Visible = false;

            _pnlToast.Controls.Add(_lblToastMessage);
            _pnlToast.Controls.Add(btnCloseToast);
            Controls.Add(_pnlToast);

            _toastTimer.Interval = 4000;
            _toastTimer.Tick += (s, e) =>
            {
                _toastTimer.Stop();
                if (!IsDisposed) _pnlToast.Visible = false;
            };
        }

        public void ShowToast(string message, bool isWarning = false)
        {
            if (IsDisposed || string.IsNullOrWhiteSpace(message)) return;
            LastToastMessage = message;
            _pnlToast.BackColor = isWarning ? Color.FromArgb(180, 83, 9) : UiThemeHelper.SubHeaderDark;
            _lblToastMessage.Text = message;
            _pnlToast.Visible = true;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void UpdateChatHubBadge()
        {
            int unread = StationChatService.GetUnreadCountForStaff();
            if (unread > 0)
            {
                btnChatHub.Text = $"Chat quầy ({unread})";
                btnChatHub.BackColor = Color.FromArgb(234, 88, 12);
                btnChatHub.ForeColor = Color.White;
                btnChatHub.FlatAppearance.BorderSize = 0;
            }
            else
            {
                btnChatHub.Text = "Chat quầy";
                btnChatHub.BackColor = Color.White;
                btnChatHub.ForeColor = UiThemeHelper.TextPrimary;
                btnChatHub.FlatAppearance.BorderSize = 1;
                btnChatHub.FlatAppearance.BorderColor = UiThemeHelper.BorderSubtle;
            }
        }

        public void SwitchViewMode(bool tableView)
        {
            IsTableViewMode = tableView;
            ApplyViewToggleVisual();

            flpDanhSachMay.Visible = !tableView;
            _dgvStationTable.Visible = tableView;
            if (tableView)
            {
                _dgvStationTable.BringToFront();
                BindStationTable();
            }
            else
            {
                flpDanhSachMay.BringToFront();
                AdjustFloorplanCardWidths();
            }
        }

        private void ApplyViewToggleVisual()
        {
            if (IsTableViewMode)
            {
                UiThemeHelper.StyleSecondaryButton(_btnViewFloorplan);
                UiThemeHelper.StylePrimaryButton(_btnViewTable);
            }
            else
            {
                UiThemeHelper.StylePrimaryButton(_btnViewFloorplan);
                UiThemeHelper.StyleSecondaryButton(_btnViewTable);
            }
        }

        public void ClearFilters()
        {
            _selectedZoneFilterId = null;
            _selectedStatusFilter = "All";
            _searchQuery = string.Empty;
            if (_cboStatusFilter.SelectedIndex != 0) _cboStatusFilter.SelectedIndex = 0;
            if (!string.IsNullOrEmpty(_txtStationSearch.Text)) _txtStationSearch.Text = string.Empty;
            UpdateClearFilterVisibility();
            RenderStationGrid();
            ShowToast("Đã xóa bộ lọc tìm kiếm.");
        }

        private void UpdateClearFilterVisibility()
        {
            _btnClearFilter.Visible = _selectedZoneFilterId.HasValue
                || !string.Equals(_selectedStatusFilter, "All", StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(_searchQuery);
        }

        private List<ComputerStation> GetFilteredStations()
        {
            IEnumerable<ComputerStation> query = _stations;

            if (_selectedZoneFilterId.HasValue)
            {
                query = query.Where(s => s.ZoneId == _selectedZoneFilterId.Value);
            }

            if (!string.Equals(_selectedStatusFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(s => string.Equals(s.Status, _selectedStatusFilter, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(_searchQuery))
            {
                string kw = _searchQuery;
                query = query.Where(s =>
                {
                    if (s.StationName.Contains(kw, StringComparison.OrdinalIgnoreCase)) return true;
                    if (!string.IsNullOrWhiteSpace(s.IpAddress) && s.IpAddress.Contains(kw, StringComparison.OrdinalIgnoreCase)) return true;
                    var z = _zones.FirstOrDefault(x => x.ZoneId == s.ZoneId);
                    if (z != null && z.ZoneName.Contains(kw, StringComparison.OrdinalIgnoreCase)) return true;
                    if (_activeSessions.TryGetValue(s.StationId, out var sess) && sess.UserId.HasValue)
                    {
                        var u = _users.FirstOrDefault(x => x.UserId == sess.UserId.Value);
                        if (u != null && (u.Username.Contains(kw, StringComparison.OrdinalIgnoreCase)
                            || u.FullName.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                            return true;
                    }
                    return false;
                });
            }

            return query.OrderBy(s => s.StationId).ToList();
        }

        private string GetActiveCustomerShortName(ComputerStation station)
        {
            if (!_activeSessions.TryGetValue(station.StationId, out var sess))
                return "—";
            if (!sess.UserId.HasValue)
                return "Khách vãng lai";
            if (CurrentUserSession.IsMember && sess.UserId != CurrentUserSession.UserId)
                return "Đang sử dụng";
            var u = _users.FirstOrDefault(x => x.UserId == sess.UserId.Value);
            return u != null ? u.Username : "Hội viên";
        }

        private static string GetVietnameseStatusLabel(ComputerStation station)
        {
            if (StationRemoteControlService.IsStationLocked(station.StationId, out _))
                return "Bị khóa từ xa";

            return station.Status switch
            {
                "InUse" => "Đang chơi",
                "Maintenance" => "Bảo trì",
                "TournamentLocked" => "Khóa giải đấu",
                _ => "Sẵn sàng"
            };
        }

        private void BindStationTable()
        {
            if (_dgvStationTable == null || _dgvStationTable.IsDisposed) return;

            _isSyncingTableSelection = true;
            try
            {
                var filtered = GetFilteredStations();
                _dgvStationTable.Rows.Clear();
                DateTime now = DateTime.Now;

                foreach (var st in filtered)
                {
                    var zone = _zones.FirstOrDefault(z => z.ZoneId == st.ZoneId);
                    decimal price = zone?.BasePricePerHour ?? 10000m;
                    string zoneName = zone?.ZoneName ?? $"Khu {st.ZoneId}";
                    string statusLabel = GetVietnameseStatusLabel(st);
                    string customer = "—";
                    string elapsedText = "—";
                    string tempCostText = "—";

                    if (string.Equals(st.Status, "InUse", StringComparison.OrdinalIgnoreCase)
                        && _activeSessions.TryGetValue(st.StationId, out var active))
                    {
                        customer = GetActiveCustomerShortName(st);
                        TimeSpan elapsed = now - active.StartTime;
                        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
                        elapsedText = $"{(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";

                        string tier = "Standard";
                        if (active.UserId.HasValue)
                        {
                            var u = _users.FirstOrDefault(x => x.UserId == active.UserId.Value);
                            if (u != null) tier = u.MemberTier;
                        }
                        var plan = _tariffPlans
                            .Where(p => string.Equals(p.TariffType, active.TariffType, StringComparison.OrdinalIgnoreCase))
                            .OrderByDescending(p => p.PlanId)
                            .FirstOrDefault();
                        decimal effectivePrice = DBBilling.ResolveEffectiveHourlyRate(active.TariffType, price, now, out _);
                        var calc = DBBilling.CreateTariffCalculator(active.TariffType, tier, plan, now);
                        decimal totalEst = calc.CalculateCost(active.StartTime, now, effectivePrice) + active.ServiceCost;
                        tempCostText = $"{totalEst:N0} đ";
                    }

                    int idx = _dgvStationTable.Rows.Add(
                        st.StationId,
                        st.StationName,
                        zoneName,
                        $"{price:N0} đ/h",
                        statusLabel,
                        customer,
                        elapsedText,
                        tempCostText,
                        st.IpAddress);

                    var row = _dgvStationTable.Rows[idx];
                    row.Tag = st;

                    Color statusColor = StationRemoteControlService.IsStationLocked(st.StationId, out _)
                        ? UiThemeHelper.StatusLocked
                        : st.Status switch
                        {
                            "InUse" => UiThemeHelper.StatusInUse,
                            "Maintenance" => UiThemeHelper.StatusMaintenance,
                            "TournamentLocked" => UiThemeHelper.StatusTournament,
                            _ => UiThemeHelper.StatusAvailable
                        };
                    row.Cells["StatusText"].Style.ForeColor = statusColor;
                    row.Cells["StatusText"].Style.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

                    if (_selectedStation != null && st.StationId == _selectedStation.StationId)
                    {
                        row.Selected = true;
                    }
                }
            }
            finally
            {
                _isSyncingTableSelection = false;
            }
        }

        private void HandleStationDoubleClick(ComputerStation station)
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.CanManageOperations)
                return;

            if (string.Equals(station.Status, "Available", StringComparison.OrdinalIgnoreCase) && btnMoMay.Enabled)
            {
                BtnMoMay_Click(this, EventArgs.Empty);
            }
            else if (string.Equals(station.Status, "InUse", StringComparison.OrdinalIgnoreCase) && btnGoiMon.Enabled)
            {
                BtnGoiMon_Click(this, EventArgs.Empty);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                _txtStationSearch.Focus();
                _txtStationSearch.SelectAll();
                return true;
            }

            if (keyData == Keys.F5)
            {
                LoadDashboardData();
                ShowToast("Đã làm mới dữ liệu phòng máy (F5).");
                return true;
            }

            if (keyData == Keys.F2 && btnMoMay.Enabled)
            {
                BtnMoMay_Click(this, EventArgs.Empty);
                return true;
            }

            if (keyData == Keys.F3 && btnGoiMon.Enabled)
            {
                BtnGoiMon_Click(this, EventArgs.Empty);
                return true;
            }

            if (keyData == Keys.F4 && btnDongMay.Enabled)
            {
                BtnDongMay_Click(this, EventArgs.Empty);
                return true;
            }

            if (keyData == (Keys.Control | Keys.Shift | Keys.L))
            {
                OpenAuditLogDialog();
                return true;
            }

            if (keyData == Keys.Escape && _btnClearFilter.Visible)
            {
                ClearFilters();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void SetupRealtimeTimer()
        {
            _realtimeTimer.Interval = 1000;
            _realtimeTimer.Tick += (s, e) => UpdateRealtimeDisplay();
            _realtimeTimer.Start();

            FormClosed += (s, e) =>
            {
                if (_onChatMessageSentHandler != null)
                    StationChatService.OnMessageSent -= _onChatMessageSentHandler;
                if (_onChatUnreadChangedHandler != null)
                    StationChatService.OnUnreadCountChanged -= _onChatUnreadChangedHandler;
                if (_onProfileChangedHandler != null)
                    CenterProfileService.OnProfileChanged -= _onProfileChangedHandler;

                _realtimeTimer.Stop();
                _realtimeTimer.Dispose();
                _toastTimer.Stop();
                _toastTimer.Dispose();
            };
        }

        private bool EnsureStaffOrAdminAccess(string moduleName)
        {
            if (!CurrentUserSession.IsLoggedIn || CurrentUserSession.CanManageOperations)
                return true;

            ShowNotification(
                $"Tài khoản hội viên ({CurrentUserSession.Username}) không có quyền truy cập chức năng '{moduleName}'.",
                "Không đủ quyền truy cập",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        public void ApplyRolePermissions()
        {
            if (!CurrentUserSession.IsLoggedIn)
            {
                lblCurrentUser.Text = "Chế độ xem trước\n(Chưa đăng nhập)";
                btnDangXuat.Visible = false;
                btnNavStation.Enabled = true;
                btnNavMember.Enabled = true;
                btnNavTournament.Enabled = true;
                btnNavBilling.Enabled = true;
                btnNavBilling.Text = "Dịch vụ & Doanh thu";
                btnChatHub.Enabled = true;
                btnChatStation.Enabled = true;
                btnDieuKhienMay.Enabled = true;
                btnAiAdvisor.Visible = true;
                btnAiAdvisor.Enabled = true;
                btnBanGiaoCa.Visible = true;
                btnBanGiaoCa.Enabled = true;
                btnCenterSettings.Visible = true;
                btnCenterSettings.Enabled = true;
                btnCenterSettings.Text = "Cài đặt quán";
                if (_btnOrderQueue != null) { _btnOrderQueue.Visible = true; _btnOrderQueue.Enabled = true; }
                cboKhachHang.Enabled = true;
                cboGoiCuoc.Enabled = true;
                return;
            }

            btnDangXuat.Visible = true;

            if (CurrentUserSession.IsAdmin)
            {
                lblCurrentUser.Text = $"{CurrentUserSession.FullName} ({CurrentUserSession.Username})\nVai trò: Admin | Toàn quyền";
                lblCurrentUser.ForeColor = Color.FromArgb(134, 239, 172);
                btnNavStation.Enabled = true;
                btnNavMember.Enabled = true;
                btnNavTournament.Enabled = true;
                btnNavBilling.Enabled = true;
                btnNavBilling.Text = "Dịch vụ & Doanh thu";
                btnClientMode.Enabled = true;
                btnChatHub.Enabled = true;
                btnChatStation.Enabled = true;
                btnDieuKhienMay.Enabled = true;
                btnAiAdvisor.Visible = true;
                btnAiAdvisor.Enabled = true;
                btnBanGiaoCa.Visible = true;
                btnBanGiaoCa.Enabled = true;
                btnCenterSettings.Visible = true;
                btnCenterSettings.Enabled = true;
                btnCenterSettings.Text = "Cài đặt quán";
                if (_btnOrderQueue != null) { _btnOrderQueue.Visible = true; _btnOrderQueue.Enabled = true; }
                cboKhachHang.Enabled = true;
                cboGoiCuoc.Enabled = true;
            }
            else if (CurrentUserSession.IsStaff)
            {
                lblCurrentUser.Text = $"{CurrentUserSession.FullName} ({CurrentUserSession.Username})\nVai trò: Staff | Vận hành quầy";
                lblCurrentUser.ForeColor = Color.FromArgb(125, 211, 252);
                btnNavStation.Enabled = true;
                btnNavMember.Enabled = true;
                btnNavTournament.Enabled = true;
                btnNavBilling.Enabled = false;
                btnNavBilling.Text = "Doanh thu (Chỉ Admin)";
                btnClientMode.Enabled = true;
                btnChatHub.Enabled = true;
                btnChatStation.Enabled = true;
                btnDieuKhienMay.Enabled = true;
                btnAiAdvisor.Visible = true;
                btnAiAdvisor.Enabled = true;
                btnBanGiaoCa.Visible = true;
                btnBanGiaoCa.Enabled = true;
                btnCenterSettings.Visible = true;
                btnCenterSettings.Enabled = false;
                btnCenterSettings.Text = "Cài đặt (Admin)";
                if (_btnOrderQueue != null) { _btnOrderQueue.Visible = true; _btnOrderQueue.Enabled = true; }
                cboKhachHang.Enabled = true;
                cboGoiCuoc.Enabled = true;
            }
            else
            {
                lblCurrentUser.Text = $"{CurrentUserSession.FullName} ({CurrentUserSession.Username})\nHội viên {CurrentUserSession.MemberTier} | Ví: {CurrentUserSession.Balance:N0} VNĐ";
                lblCurrentUser.ForeColor = Color.FromArgb(253, 224, 71);
                btnNavStation.Enabled = false;
                btnNavMember.Enabled = false;
                btnNavTournament.Enabled = false;
                btnNavBilling.Enabled = false;
                btnNavBilling.Text = "Dịch vụ & Doanh thu";
                btnClientMode.Enabled = true;
                btnChatHub.Enabled = false;
                btnChatStation.Enabled = false;
                btnDieuKhienMay.Enabled = false;
                btnAiAdvisor.Visible = false;
                btnAiAdvisor.Enabled = false;
                btnBanGiaoCa.Visible = false;
                btnBanGiaoCa.Enabled = false;
                btnCenterSettings.Visible = false;
                btnCenterSettings.Enabled = false;
                if (_btnOrderQueue != null) { _btnOrderQueue.Visible = false; _btnOrderQueue.Enabled = false; }
                btnMoMay.Enabled = false;
                btnGoiMon.Enabled = false;
                btnDongMay.Enabled = false;
                btnBaoTri.Enabled = false;
                cboKhachHang.Enabled = false;
                cboGoiCuoc.Enabled = false;
            }

            if (_selectedStation != null)
            {
                SelectStation(_selectedStation);
            }
        }

        public FormCashierChatHub? OpenChatHub(int? stationId = null)
        {
            if (!EnsureStaffOrAdminAccess("Chat quầy thu ngân"))
                return null;

            int targetStationId = stationId ?? _selectedStation?.StationId ?? 1;

            if (_activeChatHub != null && !_activeChatHub.IsDisposed)
            {
                _activeChatHub.SelectStation(targetStationId);
                if (_activeChatHub.WindowState == FormWindowState.Minimized)
                {
                    _activeChatHub.WindowState = FormWindowState.Normal;
                }
                _activeChatHub.BringToFront();
                _activeChatHub.Focus();
                return _activeChatHub;
            }

            _activeChatHub = new FormCashierChatHub(_dbStation, targetStationId);
            _activeChatHub.Show(this);
            return _activeChatHub;
        }

        public void LoadDashboardData()
        {
            try
            {
                _zones = _dbStation.GetAllZones();
                _stations = _dbStation.GetAll();
                _users = _dbUser.GetAll();
                _tariffPlans = _dbBilling.GetAllPlans();

                if (CurrentUserSession.IsLoggedIn)
                {
                    var latestCurrentUser = _users.FirstOrDefault(u => u.UserId == CurrentUserSession.UserId);
                    if (latestCurrentUser != null)
                    {
                        CurrentUserSession.RefreshUser(latestCurrentUser);
                    }
                }

                // Sync active sessions from database
                _activeSessions.Clear();
                var activeList = _dbBilling.GetActiveSessions();
                foreach (var s in activeList)
                {
                    _activeSessions[s.StationId] = s;
                }

                // Populate users in combo (mask other members' balances when logged in as Member)
                cboKhachHang.Items.Clear();
                _selectableUsers.Clear();

                if (CurrentUserSession.IsMember)
                {
                    var self = _users.FirstOrDefault(u => u.UserId == CurrentUserSession.UserId);
                    if (self != null)
                    {
                        _selectableUsers.Add(self);
                        cboKhachHang.Items.Add($"{self.Username} - {self.FullName} ({self.Balance:N0}đ)");
                        cboKhachHang.SelectedIndex = 0;
                    }
                    else
                    {
                        cboKhachHang.Items.Add($"{CurrentUserSession.Username} - {CurrentUserSession.FullName}");
                        cboKhachHang.SelectedIndex = 0;
                    }
                }
                else
                {
                    cboKhachHang.Items.Add("Khách vãng lai (Tiền mặt)");
                    foreach (var user in _users)
                    {
                        _selectableUsers.Add(user);
                        string lockedTag = user.IsActive ? string.Empty : " [BỊ KHÓA]";
                        cboKhachHang.Items.Add($"{user.Username} - {user.FullName} ({user.Balance:N0}đ){lockedTag}");
                    }
                    cboKhachHang.SelectedIndex = 0;
                }

                RenderStationGrid();
                ApplyRolePermissions();
                UpdateOrderQueueBadge();
            }
            catch (Exception ex)
            {
                ShowNotification($"Lỗi tải dữ liệu phòng máy: {ex.Message}", "Lỗi CSDL", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateOrderQueueBadge()
        {
            if (_btnOrderQueue == null || _btnOrderQueue.IsDisposed)
                return;
            try
            {
                int pending = _dbBilling.GetPendingServiceOrders(includeAllActiveSessionOrders: false).Count;
                _btnOrderQueue.Text = $"Đơn F&B ({pending})";
                if (pending > 0)
                {
                    _btnOrderQueue.BackColor = Color.FromArgb(234, 88, 12);
                    _btnOrderQueue.ForeColor = Color.White;
                    _btnOrderQueue.FlatAppearance.BorderSize = 0;
                }
                else
                {
                    UiThemeHelper.StyleSecondaryButton(_btnOrderQueue);
                }
            }
            catch
            {
                // Non-fatal badge update
            }
        }

        // Sơ đồ phòng máy Master Game trực quan theo 3 dàn máy (Maximum / Master / Standard) & đồng bộ chế độ Bảng
        private void RenderStationGrid()
        {
            var filteredStations = GetFilteredStations();

            flpDanhSachMay.SuspendLayout();
            var oldControls = flpDanhSachMay.Controls.Cast<Control>().ToList();
            flpDanhSachMay.Controls.Clear();
            foreach (var oldCtrl in oldControls)
            {
                oldCtrl.Dispose();
            }
            _stationButtons.Clear();

            int cardWidth = GetFloorplanCardWidth();

            // 1. Thanh chọn nhanh dàn máy & thông tin khung giờ
            flpDanhSachMay.Controls.Add(BuildFilterAndPromoCard(cardWidth));

            // 2. Sắp xếp các dàn máy: Maximum (15K) -> Master (13K) -> Standard (10K) -> Khu khác
            var orderedZones = _zones
                .OrderBy(z => GetZoneDisplayOrder(z.ZoneName))
                .ThenBy(z => z.ZoneId)
                .ToList();

            var filteredZones = _selectedZoneFilterId.HasValue
                ? orderedZones.Where(z => z.ZoneId == _selectedZoneFilterId.Value).ToList()
                : orderedZones;

            bool hasActiveFilter = !string.Equals(_selectedStatusFilter, "All", StringComparison.OrdinalIgnoreCase)
                                   || !string.IsNullOrWhiteSpace(_searchQuery);

            foreach (var zone in filteredZones)
            {
                var zoneStations = filteredStations
                    .Where(s => s.ZoneId == zone.ZoneId)
                    .OrderBy(s => s.StationId)
                    .ToList();

                if (hasActiveFilter && zoneStations.Count == 0)
                    continue;

                flpDanhSachMay.Controls.Add(BuildZoneSectionCard(zone, zoneStations, cardWidth));
            }

            if (!_selectedZoneFilterId.HasValue)
            {
                var knownZoneIds = new HashSet<int>(_zones.Select(z => z.ZoneId));
                var orphanStations = filteredStations.Where(s => !knownZoneIds.Contains(s.ZoneId)).OrderBy(s => s.StationId).ToList();
                if (orphanStations.Count > 0)
                {
                    var fallbackZone = new StationZone { ZoneId = 0, ZoneName = "Khu vực khác", BasePricePerHour = 10000m };
                    flpDanhSachMay.Controls.Add(BuildZoneSectionCard(fallbackZone, orphanStations, cardWidth));
                }
            }

            if (hasActiveFilter && filteredStations.Count == 0)
            {
                flpDanhSachMay.Controls.Add(new Label
                {
                    Width = cardWidth,
                    Height = 60,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Italic),
                    ForeColor = UiThemeHelper.TextSecondary,
                    Text = "Không tìm thấy máy trạm nào khớp bộ lọc hiện tại. Nhấn Esc hoặc Xóa lọc để xem toàn bộ."
                });
            }

            flpDanhSachMay.ResumeLayout(true);

            if (IsTableViewMode)
            {
                BindStationTable();
            }

            // Reselect current station if still present
            if (_selectedStation != null)
            {
                var refreshed = _stations.FirstOrDefault(s => s.StationId == _selectedStation.StationId);
                if (refreshed != null)
                    SelectStation(refreshed);
                else if (_stations.Count > 0)
                    SelectStation(_stations[0]);
            }
            else if (_stations.Count > 0)
            {
                SelectStation(_stations[0]);
            }

            UpdateRealtimeDisplay();
        }

        private int GetFloorplanCardWidth()
        {
            int available = flpDanhSachMay.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 18;
            return Math.Max(520, available);
        }

        private void AdjustFloorplanCardWidths()
        {
            if (IsDisposed || WindowState == FormWindowState.Minimized || flpDanhSachMay.Controls.Count == 0)
                return;

            if (flpDanhSachMay.ClientSize.Width < 200)
                return;

            int cardWidth = GetFloorplanCardWidth();
            flpDanhSachMay.SuspendLayout();
            foreach (Control ctrl in flpDanhSachMay.Controls)
            {
                ctrl.Width = cardWidth;

                if (ctrl.Tag is string tag && tag == "FilterCard")
                {
                    ResizeFilterCard(ctrl, cardWidth);
                }
                else if (ctrl.Tag is FlowLayoutPanel zoneGrid)
                {
                    ResizeZoneCard(ctrl, zoneGrid, cardWidth);
                }

                ctrl.Invalidate();
            }
            flpDanhSachMay.ResumeLayout(true);
            flpDanhSachMay.PerformLayout();
        }

        private static void ResizeFilterCard(Control card, int cardWidth)
        {
            int innerW = Math.Max(300, cardWidth - 24);
            FlowLayoutPanel? flpFilter = null;
            Label? lblPromo = null;

            foreach (Control child in card.Controls)
            {
                if (child is FlowLayoutPanel flp) flpFilter = flp;
                else if (child is Label lbl) lblPromo = lbl;
            }

            int filterH = 34;
            if (flpFilter != null)
            {
                flpFilter.MaximumSize = new Size(innerW, 0);
                flpFilter.Width = innerW;
                flpFilter.PerformLayout();
                filterH = Math.Max(32, flpFilter.GetPreferredSize(new Size(innerW, 0)).Height);
                flpFilter.Height = filterH;
            }

            int promoH = 24;
            if (lblPromo != null)
            {
                lblPromo.MaximumSize = new Size(innerW, 0);
                lblPromo.Width = innerW;
                promoH = Math.Max(24, lblPromo.GetPreferredSize(new Size(innerW, 0)).Height + 6);
                lblPromo.Height = promoH;
            }

            card.Height = filterH + promoH + 22;
        }

        private static void ResizeZoneCard(Control card, FlowLayoutPanel zoneGrid, int cardWidth)
        {
            int stationCount = zoneGrid.Controls.OfType<Button>().Count();
            const int headerHeight = 54;
            const int tileOuterW = 128 + 12; // Width (128) + Margin.Left/Right (6+6)
            const int tileOuterH = 82 + 12;  // Height (82) + Margin.Top/Bottom (6+6)

            int innerGridW = Math.Max(tileOuterW, cardWidth - 24);
            int cols = Math.Max(1, innerGridW / tileOuterW);
            int rows = stationCount == 0 ? 1 : Math.Max(1, (int)Math.Ceiling(stationCount / (double)cols));
            int gridHeight = stationCount == 0 ? 44 : (rows * tileOuterH + 16);

            zoneGrid.Height = gridHeight;
            card.Height = headerHeight + gridHeight + 6;
        }

        private static int GetZoneDisplayOrder(string? zoneName)
        {
            string name = zoneName ?? string.Empty;
            if (name.Contains("Maximum", StringComparison.OrdinalIgnoreCase)) return 1;
            if (name.Contains("Master", StringComparison.OrdinalIgnoreCase)) return 2;
            if (name.Contains("Standard", StringComparison.OrdinalIgnoreCase)) return 3;
            return 4;
        }

        private Panel BuildFilterAndPromoCard(int width)
        {
            var card = new Panel
            {
                Width = width,
                Height = 82,
                Tag = "FilterCard",
                BackColor = UiThemeHelper.SurfaceWhite,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(12, 8, 12, 8)
            };

            card.Paint += (s, e) =>
            {
                using var pen = new Pen(UiThemeHelper.BorderSubtle, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };

            var flpFilter = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 34,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = Color.Transparent
            };

            flpFilter.Controls.Add(CreateZoneFilterButton($"Tất cả ({_stations.Count})", null, UiThemeHelper.AccentBlue));

            foreach (var z in _zones.OrderBy(z => GetZoneDisplayOrder(z.ZoneName)).ThenBy(z => z.ZoneId))
            {
                int count = _stations.Count(s => s.ZoneId == z.ZoneId);
                var meta = UiThemeHelper.GetZoneVisualMeta(z.ZoneId, z.ZoneName, z.BasePricePerHour, z.Description);
                string label = $"{z.ZoneName} ({z.BasePricePerHour / 1000m:0}K • {count})";
                flpFilter.Controls.Add(CreateZoneFilterButton(label, z.ZoneId, meta.Accent));
            }

            var profile = CenterProfileService.Current;
            string zonePromoPreview = _zones.Count > 0
                ? string.Join(" • ", _zones.Take(5).Select(z =>
                {
                    var m = UiThemeHelper.GetZoneVisualMeta(z.ZoneId, z.ZoneName, z.BasePricePerHour, z.Description);
                    return $"{z.ZoneName} {(profile.HappyHourEnabled ? m.HappyHourPriceText : $"{z.BasePricePerHour / 1000m:0}K/h")}";
                }))
                : "Chưa cấu hình khu vực (mở Máy trạm & Dàn để thiết lập)";

            var lblPromo = new Label
            {
                Dock = DockStyle.Bottom,
                AutoSize = false,
                Height = 22,
                Font = new Font("Segoe UI", 8.25F, FontStyle.Regular),
                ForeColor = UiThemeHelper.TextSecondary,
                BackColor = UiThemeHelper.SurfaceMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 2, 8, 2),
                Text = $"{profile.HappyHourSummary}: {zonePromoPreview}   |   Thưởng nạp: 500K +20% • 1M +50% • 2M +100%"
            };

            card.Controls.Add(lblPromo);
            card.Controls.Add(flpFilter);
            ResizeFilterCard(card, width);
            return card;
        }

        private Button CreateZoneFilterButton(string text, int? zoneId, Color accent)
        {
            bool active = _selectedZoneFilterId == zoneId;
            var btn = new Button
            {
                AutoSize = true,
                MinimumSize = new Size(92, 28),
                Height = 28,
                Margin = new Padding(0, 0, 8, 4),
                Padding = new Padding(8, 0, 8, 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Text = text,
                BackColor = active ? accent : Color.FromArgb(248, 250, 252),
                ForeColor = active ? Color.White : UiThemeHelper.TextPrimary
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = active ? accent : UiThemeHelper.BorderSubtle;
            btn.Click += (s, e) =>
            {
                _selectedZoneFilterId = zoneId;
                UpdateClearFilterVisibility();
                RenderStationGrid();
            };
            return btn;
        }

        private static Panel BuildReceptionDivider(int width)
        {
            var bar = new Panel
            {
                Width = width,
                Height = 32,
                BackColor = UiThemeHelper.SubHeaderDark,
                Margin = new Padding(0, 2, 0, 10)
            };

            var lbl = new Label
            {
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(226, 232, 240),
                Text = $"QUẦY LỄ TÂN (RECEPTION) — {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()} • SƠ ĐỒ MÁY TRẠM ĐỘNG"
            };
            bar.Controls.Add(lbl);
            return bar;
        }

        private Panel BuildZoneSectionCard(StationZone zone, List<ComputerStation> zoneStations, int width)
        {
            var meta = UiThemeHelper.GetZoneVisualMeta(zone.ZoneId, zone.ZoneName, zone.BasePricePerHour, zone.Description);
            string specSummary = !string.IsNullOrWhiteSpace(zone.Description)
                ? zone.Description
                : meta.ShortSpec;

            int available = zoneStations.Count(s => string.Equals(s.Status, "Available", StringComparison.OrdinalIgnoreCase));
            int inUse = zoneStations.Count(s => string.Equals(s.Status, "InUse", StringComparison.OrdinalIgnoreCase));

            var card = new Panel
            {
                Width = width,
                BackColor = UiThemeHelper.SurfaceWhite,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(0, 0, 0, 4)
            };

            card.Paint += (s, e) =>
            {
                using var borderPen = new Pen(UiThemeHelper.BorderSubtle, 1);
                e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
                using var accentBrush = new SolidBrush(meta.Accent);
                e.Graphics.FillRectangle(accentBrush, 0, 0, 5, card.Height);
            };

            // Header của Dàn Máy
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                BackColor = meta.SoftBg,
                Padding = new Padding(14, 6, 14, 6)
            };

            var lblZoneHeader = new Label
            {
                Dock = DockStyle.Top,
                Height = 22,
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = meta.Accent,
                Text = $"{zone.ZoneName.ToUpperInvariant()}  —  {zone.BasePricePerHour:N0}đ/h (Happy: {meta.HappyHourPriceText})  •  Trống {available}/{zoneStations.Count} | Đang chơi {inUse}"
            };

            var lblZoneSpec = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 18,
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                ForeColor = UiThemeHelper.TextSecondary,
                AutoEllipsis = true,
                Text = specSummary
            };

            pnlTop.Controls.Add(lblZoneSpec);
            pnlTop.Controls.Add(lblZoneHeader);

            // Lưới nút máy trạm bên trong dàn máy (chiều cao tính chuẩn xác theo số cột/hàng khi resize)
            var flpZoneGrid = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(12, 8, 8, 4)
            };

            foreach (var station in zoneStations)
            {
                Button btn = CreateStationTileButton(station, zone, specSummary);
                _stationButtons[station.StationId] = btn;
                flpZoneGrid.Controls.Add(btn);
            }

            if (zoneStations.Count == 0)
            {
                flpZoneGrid.Controls.Add(new Label
                {
                    AutoSize = true,
                    Padding = new Padding(6, 10, 6, 10),
                    Font = new Font("Segoe UI", 9F, FontStyle.Italic),
                    ForeColor = UiThemeHelper.TextSecondary,
                    Text = "Chưa có máy trạm nào trong dàn này."
                });
            }

            card.Tag = flpZoneGrid;
            ResizeZoneCard(card, flpZoneGrid, width);

            // Thứ tự add Dock.Top: add grid trước, header sau để header nằm trên cùng
            card.Controls.Add(flpZoneGrid);
            card.Controls.Add(pnlTop);
            return card;
        }

        private ContextMenuStrip BuildStationContextMenu(ComputerStation station)
        {
            var cms = new ContextMenuStrip();
            var itemRemote = new ToolStripMenuItem("Điều khiển máy từ xa...", null, (s, e) => OpenRemoteControlDialog(station.StationId));
            var itemChat = new ToolStripMenuItem("Chat với máy này", null, (s, e) => OpenChatHub(station.StationId));
            var itemForceLock = new ToolStripMenuItem("Khóa cưỡng chế máy này", null, (s, e) =>
            {
                string op = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                StationRemoteControlService.SendForceLock(station.StationId, station.StationName, "Khóa nhanh từ sơ đồ quầy", op);
                LoadDashboardData();
                ShowToast($"Đã khóa cưỡng chế máy {station.StationName}.", isWarning: true);
            });
            var itemUnlock = new ToolStripMenuItem("Mở khóa máy", null, (s, e) =>
            {
                string op = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                StationRemoteControlService.SendUnlock(station.StationId, station.StationName, op);
                LoadDashboardData();
                ShowToast($"Đã mở khóa máy {station.StationName}.");
            });
            var itemKillApp = new ToolStripMenuItem("Tắt ứng dụng / game đang chạy", null, (s, e) =>
            {
                string op = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                StationRemoteControlService.SendKillApp(station.StationId, station.StationName, "all", op);
                ShowToast($"Đã gửi lệnh đóng ứng dụng đến {station.StationName}.");
            });

            cms.Items.AddRange(new ToolStripItem[] { itemRemote, itemChat, new ToolStripSeparator(), itemForceLock, itemUnlock, itemKillApp });
            return cms;
        }

        private Button CreateStationTileButton(ComputerStation station, StationZone zone, string specSummary)
        {
            Button btn = new Button
            {
                Width = 128,
                Height = 82,
                Margin = new Padding(6),
                Tag = station,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = _stationButtonFont,
                ForeColor = UiThemeHelper.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.ContextMenuStrip = BuildStationContextMenu(station);

            ApplyStationTileVisual(btn, station, zone.ZoneName, isSelected: _selectedStation?.StationId == station.StationId);

            btn.Paint += (s, e) =>
            {
                if (btn.Tag is not ComputerStation st) return;
                bool isSel = _selectedStation?.StationId == st.StationId;
                bool isHover = _hoveredStationId == st.StationId;
                bool isRemoteLocked = StationRemoteControlService.IsStationLocked(st.StationId, out _);

                Color accent;
                Color fill;
                string statusText;
                string subLine = zone.ZoneName.Replace("Dàn Máy ", "", StringComparison.OrdinalIgnoreCase);
                string liveMetric = string.Empty;

                if (isRemoteLocked)
                {
                    accent = UiThemeHelper.StatusLocked;
                    fill = Color.FromArgb(254, 242, 242);
                    statusText = "Bị khóa";
                }
                else
                {
                    switch (st.Status)
                    {
                        case "InUse":
                            accent = UiThemeHelper.StatusInUse;
                            fill = isSel ? Color.FromArgb(255, 237, 213) : Color.FromArgb(255, 247, 237);
                            statusText = "Đang chơi";
                            subLine = GetActiveCustomerShortName(st);
                            if (_activeSessions.TryGetValue(st.StationId, out var act))
                            {
                                var el = DateTime.Now - act.StartTime;
                                if (el < TimeSpan.Zero) el = TimeSpan.Zero;
                                liveMetric = $"{(int)el.TotalHours:D2}:{el.Minutes:D2}:{el.Seconds:D2}";
                            }
                            break;
                        case "Maintenance":
                            accent = UiThemeHelper.StatusMaintenance;
                            fill = Color.FromArgb(254, 242, 242);
                            statusText = "Bảo trì";
                            break;
                        case "TournamentLocked":
                            accent = UiThemeHelper.StatusTournament;
                            fill = Color.FromArgb(254, 252, 232);
                            statusText = "Giải đấu";
                            break;
                        default:
                            accent = UiThemeHelper.StatusAvailable;
                            fill = isSel ? Color.FromArgb(239, 246, 255) : UiThemeHelper.SurfaceWhite;
                            statusText = "Sẵn sàng";
                            break;
                    }
                }

                UiThemeHelper.DrawStationPosCard(
                    e.Graphics,
                    btn.ClientRectangle,
                    st.StationName,
                    subLine,
                    statusText,
                    liveMetric,
                    accent,
                    fill,
                    isSel,
                    isHover);
            };

            btn.MouseEnter += (s, e) =>
            {
                _hoveredStationId = station.StationId;
                btn.Invalidate();
            };
            btn.MouseLeave += (s, e) =>
            {
                if (_hoveredStationId == station.StationId) _hoveredStationId = null;
                btn.Invalidate();
            };

            string tooltipText = $"{station.StationName} ({zone.ZoneName})\nIP: {station.IpAddress} | Giá: {zone.BasePricePerHour:N0}đ/h\nCấu hình: {specSummary}\nClick đúp: Thao tác nhanh | Chuột phải: Điều khiển từ xa";
            _stationToolTip.SetToolTip(btn, tooltipText);

            btn.Click += StationButton_Click;
            btn.DoubleClick += (s, e) =>
            {
                SelectStation(station);
                HandleStationDoubleClick(station);
            };
            return btn;
        }

        private void ApplyStationTileVisual(Button btn, ComputerStation station, string zoneName, bool isSelected)
        {
            btn.FlatAppearance.BorderSize = isSelected ? 3 : 2;

            if (StationRemoteControlService.IsStationLocked(station.StationId, out string? _))
            {
                btn.BackColor = isSelected ? Color.FromArgb(254, 226, 226) : Color.FromArgb(254, 242, 242);
                btn.FlatAppearance.BorderColor = isSelected ? UiThemeHelper.AccentBlue : Color.FromArgb(220, 38, 38);
                btn.ForeColor = Color.FromArgb(185, 28, 28);
                btn.Text = $"⛔ {station.StationName}\n{zoneName}\n[BỊ KHÓA]";
                return;
            }

            switch (station.Status)
            {
                case "InUse":
                    btn.BackColor = isSelected ? Color.FromArgb(255, 237, 213) : Color.FromArgb(255, 247, 237);
                    btn.FlatAppearance.BorderColor = isSelected ? UiThemeHelper.AccentBlue : Color.FromArgb(234, 88, 12);
                    btn.ForeColor = Color.FromArgb(154, 52, 18);
                    btn.Text = BuildInUseButtonText(station, zoneName);
                    break;
                case "Maintenance":
                    btn.BackColor = Color.FromArgb(254, 242, 242);
                    btn.FlatAppearance.BorderColor = isSelected ? UiThemeHelper.AccentBlue : Color.FromArgb(220, 38, 38);
                    btn.ForeColor = Color.FromArgb(153, 27, 27);
                    btn.Text = $"🛠️ {station.StationName}\n{zoneName}\n[BẢO TRÌ]";
                    break;
                case "TournamentLocked":
                    btn.BackColor = Color.FromArgb(254, 252, 232);
                    btn.FlatAppearance.BorderColor = isSelected ? UiThemeHelper.AccentBlue : Color.FromArgb(202, 138, 4);
                    btn.ForeColor = Color.FromArgb(133, 77, 14);
                    btn.Text = $"🏆 {station.StationName}\n{zoneName}\n[GIẢI ĐẤU]";
                    break;
                case "Available":
                default:
                    btn.BackColor = isSelected ? Color.FromArgb(239, 246, 255) : UiThemeHelper.SurfaceWhite;
                    btn.FlatAppearance.BorderColor = isSelected ? UiThemeHelper.AccentBlue : Color.FromArgb(16, 185, 129);
                    btn.ForeColor = Color.FromArgb(15, 23, 42);
                    btn.Text = $"🟢 {station.StationName}\n{zoneName}\n[SẴN SÀNG]";
                    break;
            }
        }

        private string BuildInUseButtonText(ComputerStation station, string zoneName)
        {
            if (_activeSessions.TryGetValue(station.StationId, out var active))
            {
                TimeSpan elapsed = DateTime.Now - active.StartTime;
                if (elapsed < TimeSpan.Zero)
                    elapsed = TimeSpan.Zero;

                string elapsedText = $"{(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
                return $"🖥️ {station.StationName}\n⏱️ {elapsedText}\n[ĐANG CHƠI]";
            }

            return $"🖥️ {station.StationName}\n{zoneName}\n[ĐANG CHƠI]";
        }

        private string BuildActiveSessionRealtimeText(ComputerStation station, GamingSession active, decimal basePrice)
        {
            DateTime now = DateTime.Now;
            TimeSpan elapsed = now - active.StartTime;
            if (elapsed < TimeSpan.Zero)
                elapsed = TimeSpan.Zero;

            string cust = "Khách vãng lai";
            string memberTier = "Standard";
            if (active.UserId.HasValue)
            {
                var u = _users.FirstOrDefault(x => x.UserId == active.UserId.Value);
                if (u != null)
                {
                    memberTier = u.MemberTier;
                    cust = (CurrentUserSession.IsMember && active.UserId != CurrentUserSession.UserId)
                        ? "Đang có khách sử dụng"
                        : $"{u.Username} ({u.MemberTier} | Ví: {u.Balance:N0}đ)";
                }
                else if (CurrentUserSession.IsMember && active.UserId != CurrentUserSession.UserId)
                {
                    cust = "Đang có khách sử dụng";
                }
            }

            var plan = _tariffPlans
                .Where(p => string.Equals(p.TariffType, active.TariffType, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.PlanId)
                .FirstOrDefault();
            decimal effectiveRate = DBBilling.ResolveEffectiveHourlyRate(active.TariffType, basePrice, now, out bool isHappy);
            TariffCalculatorBase calculator = DBBilling.CreateTariffCalculator(active.TariffType, memberTier, plan, now);
            decimal estimatedPlay = calculator.CalculateCost(active.StartTime, now, effectiveRate);
            decimal estimatedTotal = estimatedPlay + active.ServiceCost;
            string rateHint = isHappy ? $" | Happy: {effectiveRate:N0}đ/h" : string.Empty;

            return $"Phiên đang chạy | Bắt đầu: {active.StartTime:HH:mm:ss}\n" +
                   $"Thời lượng: {(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2} | Gói: {active.TariffType}{rateHint}\n" +
                   $"Khách: {cust}\n" +
                   $"Tạm tính: Giờ {estimatedPlay:N0}đ + DV {active.ServiceCost:N0}đ = {estimatedTotal:N0}đ";
        }

        private void UpdateRealtimeDisplay()
        {
            if (IsDisposed)
                return;

            int availableCount = _stations.Count(s => string.Equals(s.Status, "Available", StringComparison.OrdinalIgnoreCase));
            int inUseCount = _stations.Count(s => string.Equals(s.Status, "InUse", StringComparison.OrdinalIgnoreCase));
            lblRealtimeSummary.Text = $"Trống: {availableCount}  |  Đang chơi: {inUseCount}  |  {DateTime.Now:HH:mm:ss}";

            foreach (var station in _stations)
            {
                if (!string.Equals(station.Status, "InUse", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (_stationButtons.TryGetValue(station.StationId, out Button? btn))
                {
                    var zone = _zones.FirstOrDefault(z => z.ZoneId == station.ZoneId);
                    string zoneName = zone?.ZoneName ?? $"Khu {station.ZoneId}";
                    string updatedText = BuildInUseButtonText(station, zoneName);
                    if (btn.Text != updatedText)
                    {
                        btn.Text = updatedText;
                        btn.Invalidate();
                    }
                }
            }

            if (IsTableViewMode && _dgvStationTable != null && !_dgvStationTable.IsDisposed && _dgvStationTable.Rows.Count > 0)
            {
                DateTime now = DateTime.Now;
                foreach (DataGridViewRow row in _dgvStationTable.Rows)
                {
                    if (row.Tag is ComputerStation st
                        && string.Equals(st.Status, "InUse", StringComparison.OrdinalIgnoreCase)
                        && _activeSessions.TryGetValue(st.StationId, out var active))
                    {
                        TimeSpan elapsed = now - active.StartTime;
                        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
                        string elStr = $"{(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
                        if (!Equals(row.Cells["Elapsed"].Value, elStr))
                            row.Cells["Elapsed"].Value = elStr;
                    }
                }
            }

            if (_selectedStation != null &&
                string.Equals(_selectedStation.Status, "InUse", StringComparison.OrdinalIgnoreCase) &&
                _activeSessions.TryGetValue(_selectedStation.StationId, out var selectedActive))
            {
                var zone = _zones.FirstOrDefault(z => z.ZoneId == _selectedStation.ZoneId);
                decimal price = zone?.BasePricePerHour ?? 8000m;
                string nextText = BuildActiveSessionRealtimeText(_selectedStation, selectedActive, price);
                if (lblKetQuaTinhTien.Text != nextText)
                {
                    lblKetQuaTinhTien.Text = nextText;
                }
            }
        }

        private void StationButton_Click(object? sender, EventArgs e)
        {
            if (sender is Button btn && btn.Tag is ComputerStation station)
            {
                SelectStation(station);
            }
        }

        private void SelectStation(ComputerStation station)
        {
            var previousStation = _selectedStation;
            _selectedStation = station;
            var zone = _zones.FirstOrDefault(z => z.ZoneId == station.ZoneId);
            decimal price = zone?.BasePricePerHour ?? 10000m;
            var meta = UiThemeHelper.GetZoneVisualMeta(station.ZoneId, zone?.ZoneName, price, zone?.Description);
            var profile = CenterProfileService.Current;
            bool canOperateStations = !CurrentUserSession.IsLoggedIn || CurrentUserSession.CanManageOperations;

            // Cập nhật viền chọn nổi bật trên sơ đồ máy
            if (previousStation != null && previousStation.StationId != station.StationId &&
                _stationButtons.TryGetValue(previousStation.StationId, out var prevBtn))
            {
                var prevZone = _zones.FirstOrDefault(z => z.ZoneId == previousStation.ZoneId);
                ApplyStationTileVisual(prevBtn, previousStation, prevZone?.ZoneName ?? $"Khu {previousStation.ZoneId}", isSelected: false);
                prevBtn.Invalidate();
            }

            if (_stationButtons.TryGetValue(station.StationId, out var curBtn))
            {
                ApplyStationTileVisual(curBtn, station, zone?.ZoneName ?? $"Khu {station.ZoneId}", isSelected: true);
                curBtn.Invalidate();
            }

            lblMayDangChon.Text = $"Máy trạm: {station.StationName}";
            lblTrangThaiMay.Text = $"Trạng thái: {GetVietnameseStatusLabel(station)}";
            lblKhuVucMay.Text = $"Dàn máy: {zone?.ZoneName ?? "Mặc định"}";
            lblGiaGio.Text = profile.HappyHourEnabled && profile.HappyHourDiscountPercent > 0m
                ? $"Đơn giá: {price:N0}đ/h  (Happy Hours: {meta.HappyHourPriceText})"
                : $"Đơn giá: {price:N0}đ/h";
            string specText = !string.IsNullOrWhiteSpace(zone?.Description) ? zone!.Description! : meta.ShortSpec;
            lblCauHinhMay.Text = string.IsNullOrWhiteSpace(specText)
                ? $"IP: {station.IpAddress}"
                : specText;

            switch (station.Status)
            {
                case "InUse":
                    lblTrangThaiMay.ForeColor = Color.OrangeRed;
                    btnMoMay.Enabled = false;
                    btnGoiMon.Enabled = canOperateStations;
                    btnDongMay.Enabled = canOperateStations;
                    btnBaoTri.Enabled = false;

                    if (_activeSessions.TryGetValue(station.StationId, out var active))
                    {
                        lblKetQuaTinhTien.Text = BuildActiveSessionRealtimeText(station, active, price);

                        if (active.UserId.HasValue && canOperateStations)
                        {
                            int uIdx = _selectableUsers.FindIndex(u => u.UserId == active.UserId.Value);
                            if (uIdx >= 0 && cboKhachHang.Items.Count > uIdx + 1)
                            {
                                cboKhachHang.SelectedIndex = uIdx + 1;
                            }
                        }
                    }
                    else
                    {
                        lblKetQuaTinhTien.Text = $"Máy {station.StationName} đang ở trạng thái ĐANG CHƠI.";
                    }
                    break;

                case "Maintenance":
                    lblTrangThaiMay.ForeColor = Color.Crimson;
                    btnMoMay.Enabled = false;
                    btnGoiMon.Enabled = false;
                    btnDongMay.Enabled = false;
                    btnBaoTri.Enabled = canOperateStations;
                    btnBaoTri.Text = "Mở lại sẵn sàng";
                    lblKetQuaTinhTien.Text = $"Máy {station.StationName} đang trong chế độ BẢO TRÌ kỹ thuật.";
                    break;

                case "TournamentLocked":
                    lblTrangThaiMay.ForeColor = Color.DarkGoldenrod;
                    btnMoMay.Enabled = false;
                    btnGoiMon.Enabled = false;
                    btnDongMay.Enabled = false;
                    btnBaoTri.Enabled = false;
                    lblKetQuaTinhTien.Text = $"Máy {station.StationName} đang KHÓA phục vụ giải đấu phòng máy.";
                    break;

                case "Available":
                default:
                    lblTrangThaiMay.ForeColor = Color.Green;
                    btnMoMay.Enabled = canOperateStations;
                    btnGoiMon.Enabled = false;
                    btnDongMay.Enabled = false;
                    btnBaoTri.Enabled = canOperateStations;
                    btnBaoTri.Text = "Chuyển bảo trì";
                    lblKetQuaTinhTien.Text = canOperateStations
                        ? $"Máy {station.StationName} đang SẴN SÀNG đón khách. Chọn khách hàng & gói cước rồi bấm MỞ MÁY."
                        : $"Máy {station.StationName} đang SẴN SÀNG. Vui lòng liên hệ nhân viên quầy để mở máy.";
                    break;
            }
        }

        private string ResolveSelectedTariffType() => cboGoiCuoc.SelectedIndex switch
        {
            1 => "NightCombo",
            2 => "Tournament",
            3 => "MemberTier",
            _ => "Hourly"
        };

        private AppUser? GetSelectedCustomer()
        {
            if (CurrentUserSession.IsMember)
                return _selectableUsers.FirstOrDefault();

            if (cboKhachHang.SelectedIndex > 0 && _selectableUsers.Count >= cboKhachHang.SelectedIndex)
                return _selectableUsers[cboKhachHang.SelectedIndex - 1];

            return null;
        }

        private void BtnMoMay_Click(object? sender, EventArgs e)
        {
            if (_selectedStation == null) return;
            if (!EnsureStaffOrAdminAccess("Mở máy cho khách")) return;

            var member = GetSelectedCustomer();
            int? userId = member?.UserId;
            string customerName = member != null ? $"{member.Username} - {member.FullName}" : "Khách vãng lai";

            string plan = cboGoiCuoc.SelectedItem?.ToString() ?? "Hourly";
            string tariffType = ResolveSelectedTariffType();

            if (string.Equals(tariffType, "MemberTier", StringComparison.OrdinalIgnoreCase) && !userId.HasValue)
            {
                ShowNotification(
                    "Gói cước Ưu đãi hội viên (MemberTier) chỉ áp dụng khi chọn tài khoản hội viên!",
                    "Chọn tài khoản hội viên",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var zone = _zones.FirstOrDefault(z => z.ZoneId == _selectedStation.ZoneId);
            decimal basePrice = zone?.BasePricePerHour ?? 8000m;
            decimal minimumRequired = Math.Round(basePrice * 0.1m, 0);
            string stationName = _selectedStation.StationName;

            try
            {
                var session = _dbBilling.OpenStationSession(
                    _selectedStation.StationId,
                    userId,
                    tariffType,
                    minimumRequiredBalance: minimumRequired);

                LoadDashboardData();

                lblKetQuaTinhTien.Text = $"Phiên chơi bắt đầu lúc: {session.StartTime:HH:mm:ss}\n" +
                                         $"Máy: {stationName} | Gói: {plan}\n" +
                                         $"Khách hàng: {customerName}\n" +
                                         $"Trạng thái: Đang tính giờ theo thời gian thực.";

                ShowNotification($"Đã mở máy {stationName} thành công cho khách ({customerName})!", "Mở máy thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (StationInUseException ex)
            {
                ShowNotification(ex.Message, "Máy đang được sử dụng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (InsufficientBalanceException ex)
            {
                ShowNotification(
                    $"{ex.Message}\nVui lòng nạp thêm tiền vào ví tại màn hình Quản lý hội viên trước khi mở máy.",
                    "Số dư ví không đủ",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch (InvalidOperationException ex)
            {
                ShowNotification(ex.Message, "Không thể mở máy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (Exception ex)
            {
                ShowNotification($"Lỗi mở máy: {ex.Message}", "Lỗi CSDL", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnDongMay_Click(object? sender, EventArgs e)
        {
            if (_selectedStation == null) return;
            if (!EnsureStaffOrAdminAccess("Đóng máy & thanh toán")) return;

            int? fallbackUserId = GetSelectedCustomer()?.UserId;

            string fallbackTariffType = ResolveSelectedTariffType();
            DateTime endTime = DateTime.Now;
            DateTime fallbackStartTime = endTime.AddHours(-1.5);

            var zone = _zones.FirstOrDefault(z => z.ZoneId == _selectedStation.ZoneId);
            decimal basePrice = zone?.BasePricePerHour ?? 8000m;
            int? processedByUserId = CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null;

            try
            {
                SessionCloseResult result;
                try
                {
                    result = _dbBilling.CloseStationSession(
                        _selectedStation.StationId,
                        basePrice,
                        endTime,
                        allowCashSupplement: false,
                        fallbackUserId: fallbackUserId,
                        fallbackTariffType: fallbackTariffType,
                        fallbackStartTime: fallbackStartTime,
                        processedByUserId: processedByUserId);
                }
                catch (InsufficientBalanceException ex)
                {
                    decimal shortfall = ex.RequiredAmount - ex.CurrentBalance;
                    var confirmCash = ShowNotification(
                        $"{ex.Message}\nSố tiền cần thu thêm bằng tiền mặt tại quầy: {shortfall:N0} VNĐ.\n\n" +
                        "Chọn YES để trừ toàn bộ số dư ví còn lại và thu phần thiếu bằng tiền mặt.\n" +
                        "Chọn NO để giữ nguyên phiên chơi (khách nạp thêm tiền vào ví trước).",
                        "Số dư ví không đủ",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);

                    if (confirmCash != DialogResult.Yes)
                        return;

                    result = _dbBilling.CloseStationSession(
                        _selectedStation.StationId,
                        basePrice,
                        endTime,
                        allowCashSupplement: true,
                        fallbackUserId: fallbackUserId,
                        fallbackTariffType: fallbackTariffType,
                        fallbackStartTime: fallbackStartTime,
                        processedByUserId: processedByUserId);
                }

                string paymentDetail;
                if (result.UserId.HasValue)
                {
                    string acctLabel = string.IsNullOrEmpty(result.Username) ? $"#{result.UserId.Value}" : result.Username;
                    if (result.CashDue > 0m)
                    {
                        paymentDetail = $"\nVí ({acctLabel}): Trừ {result.WalletDeducted:N0}đ. Thu thêm tiền mặt: {result.CashDue:N0} VNĐ!";
                    }
                    else
                    {
                        paymentDetail = $"\nVí ({acctLabel}): Đã trừ {result.WalletDeducted:N0}đ. Còn lại: {result.RemainingBalance ?? 0m:N0} VNĐ.";
                    }
                }
                else
                {
                    paymentDetail = "\nHình thức thanh toán: Tiền mặt tại quầy lễ tân.";
                }

                List<SessionServiceDetail> closedServices = result.SessionId > 0
                    ? _dbBilling.GetSessionServices(result.SessionId)
                    : new List<SessionServiceDetail>();

                string receiptText = $"=== HÓA ĐƠN THANH TOÁN (ĐA HÌNH) ===\n" +
                                     $"Máy: {result.StationName} | Gói: {result.TariffDisplayName}\n" +
                                     $"Thời gian: {result.StartTime:HH:mm} - {result.EndTime:HH:mm}\n" +
                                     $"Tiền giờ: {result.PlayCost:N0}đ | F&B: {result.ServiceCost:N0}đ | TỔNG: {result.TotalCost:N0} VNĐ" +
                                     paymentDetail;

                LoadDashboardData();
                lblKetQuaTinhTien.Text = receiptText;

                using var thermalReceiptDialog = BuildSessionClosureReceiptDialog(result, closedServices);
                if (_receiptDialogLauncher != null)
                {
                    _receiptDialogLauncher(thermalReceiptDialog);
                }

                if (_promptHandler != null)
                {
                    ShowNotification(
                        $"Kết thúc phiên máy {result.StationName}!\n" +
                        $"Tổng tiền thanh toán: {result.TotalCost:N0} VNĐ.{paymentDetail}",
                        "Thanh toán hoàn tất",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    ShowToast($"Đã chốt phiên {result.StationName} — Tổng: {result.TotalCost:N0} VNĐ.");
                    if (_receiptDialogLauncher == null)
                    {
                        thermalReceiptDialog.ShowDialog(this);
                    }
                }
            }
            catch (InvalidOperationException ex)
            {
                ShowNotification(ex.Message, "Không thể đóng máy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (Exception ex)
            {
                ShowNotification($"Lỗi chốt phiên & thanh toán: {ex.Message}", "Lỗi CSDL", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnBaoTri_Click(object? sender, EventArgs e)
        {
            if (_selectedStation == null) return;
            if (!EnsureStaffOrAdminAccess("Chuyển trạng thái bảo trì")) return;

            try
            {
                string stationName = _selectedStation.StationName;
                string nextStatus = _dbBilling.ToggleStationMaintenance(_selectedStation.StationId);
                _selectedStation.Status = nextStatus;
                LoadDashboardData();
                ShowToast(nextStatus == "Maintenance"
                    ? $"Đã chuyển {stationName} sang chế độ Bảo trì."
                    : $"Đã mở lại {stationName} (Sẵn sàng).");
            }
            catch (StationInUseException ex)
            {
                ShowNotification(ex.Message, "Máy đang có khách", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (InvalidOperationException ex)
            {
                ShowNotification(ex.Message, "Không thể thực hiện", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (Exception ex)
            {
                ShowNotification($"Lỗi cập nhật trạng thái bảo trì: {ex.Message}", "Lỗi CSDL", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private Func<DBBilling, int, string, DialogResult>? _orderDialogLauncher;
        internal void SetOrderDialogLauncher(Func<DBBilling, int, string, DialogResult>? launcher)
        {
            _orderDialogLauncher = launcher;
        }

        public Button GetBtnGoiMon() => btnGoiMon;
        public Label GetLblKetQuaTinhTien() => lblKetQuaTinhTien;
        public ComputerStation? GetSelectedStation() => _selectedStation;
        public string GetBillingResultText() => lblKetQuaTinhTien.Text;

        public void SelectStationById(int stationId)
        {
            var st = _stations.FirstOrDefault(s => s.StationId == stationId);
            if (st != null)
            {
                SelectStation(st);
            }
        }

        public GamingSession? GetActiveSession(int stationId)
        {
            return _activeSessions.TryGetValue(stationId, out var session) ? session : null;
        }

        public bool OrderFoodForStation(int stationId, int serviceId, int quantity, string? note = null)
        {
            if (!_activeSessions.TryGetValue(stationId, out var session))
            {
                throw new InvalidOperationException($"Máy {stationId} hiện không có phiên chơi đang hoạt động để gọi món.");
            }

            bool result = _dbBilling.OrderServiceForSession(session.SessionId, serviceId, quantity, note);
            if (result)
            {
                LoadDashboardData();
                var reloaded = _stations.FirstOrDefault(s => s.StationId == stationId);
                if (reloaded != null && _selectedStation?.StationId == stationId)
                {
                    SelectStation(reloaded);
                }
            }
            return result;
        }

        public void PerformGoiMonClick() => BtnGoiMon_Click(btnGoiMon, EventArgs.Empty);

        private void BtnGoiMon_Click(object? sender, EventArgs e)
        {
            if (_selectedStation == null) return;
            if (!EnsureStaffOrAdminAccess("Gọi món F&B cho máy")) return;

            if (!_activeSessions.TryGetValue(_selectedStation.StationId, out var session))
            {
                ShowNotification(
                    $"Máy {_selectedStation.StationName} chưa có phiên chơi đang hoạt động để gọi món!",
                    "Chưa mở máy",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            DialogResult res;
            if (_orderDialogLauncher != null)
            {
                res = _orderDialogLauncher(_dbBilling, session.SessionId, _selectedStation.StationName);
            }
            else
            {
                using var dlg = new FormOrderServiceDialog(_dbBilling, session.SessionId, _selectedStation.StationName);
                res = dlg.ShowDialog(this);
            }

            if (res == DialogResult.OK)
            {
                int stationId = _selectedStation.StationId;
                LoadDashboardData();
                var reloaded = _stations.FirstOrDefault(s => s.StationId == stationId);
                if (reloaded != null)
                {
                    SelectStation(reloaded);
                }
            }
        }
    }
}
