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
            UiThemeHelper.DisableMnemonics(this);
            Shown += (s, e) => AdjustFloorplanCardWidths();
            SizeChanged += (s, e) => AdjustFloorplanCardWidths();
        }

        private void SetupNavigation()
        {
            btnNavStation.Click += (s, e) =>
            {
                if (!EnsureStaffOrAdminAccess("Station & Zone Management"))
                    return;

                FormStation form = new FormStation();
                form.OnStationNotification += msg => LoadDashboardData();
                form.Show(this);
            };

            btnNavMember.Click += (s, e) =>
            {
                if (!EnsureStaffOrAdminAccess("Member & Wallet Management"))
                    return;

                FormMember form = new FormMember();
                form.OnBalanceTopUpSuccess += (user, amt) => LoadDashboardData();
                form.OnMemberChanged += msg => LoadDashboardData();
                form.Show(this);
            };

            btnNavTournament.Click += (s, e) =>
            {
                if (!EnsureStaffOrAdminAccess("Tournament Management"))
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
                        "Only Administrator (Admin) accounts can access revenue reports and tariff plans.",
                        "Access Restricted",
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
                ShowToast("Station floorplan refreshed.");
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
                            lblRealtimeSummary.Text = $"[{msg.StationName}] {msg.SenderDisplayName}: {msg.MessageText} (Click to view)";
                            ShowToast($"New message from {msg.StationName}: {msg.MessageText}");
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
                        lblRealtimeSummary.Text = $"Station {call.StationName} called desk: {call.Reason} ({call.Timestamp:HH:mm:ss}) [Click to resolve]";
                        ShowToast($"Support request from {call.StationName}: {call.Reason}", isWarning: true);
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
                        lblRealtimeSummary.Text = $"Resolved request from {call.StationName} ({call.ResolvedBy} at {call.ResolvedAt:HH:mm:ss})";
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
                    ShowToast("No pending support requests.");
                    return;
                }

                var latest = pending.Last();
                var ans = ShowNotification(
                    $"Request from {latest.StationName} ({latest.MemberUsername}):\nReason: {latest.Reason}\nTime: {latest.Timestamp:HH:mm:ss}\n\nConfirm that staff '{CurrentUserSession.Username}' has resolved this request?",
                    "Resolve Station Support Call",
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
                    $"Are you sure you want to sign out of '{CurrentUserSession.Username}'?",
                    "Confirm Sign Out",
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
                : "Cashier";
            return new FormPosThermalReceiptDialog(result, sessionServices, cashier);
        }

        public void OpenAuditLogDialog()
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                ShowNotification(
                    "Only Administrator (Admin) accounts can view the System Audit Log.",
                    "Access Restricted",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            using var dlg = new FormAuditLogDialog();
            dlg.ShowDialog(this);
        }

        public void OpenOrderQueueDialog()
        {
            if (!EnsureStaffOrAdminAccess("F&B Order Approval Queue")) return;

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
            if (!EnsureStaffOrAdminAccess("AI Operations Advisor")) return;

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
            lblMainTitle.Text = $"{profile.DisplayCenterName.ToUpperInvariant()} — POS MANAGEMENT";
            lblLeaderRole.Text = profile.HeaderSubtitle;
            Text = $"{profile.DisplayCenterName} — POS Management | CyberPOS";
        }

        public void OpenCenterSettingsDialog()
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                ShowNotification(
                    "Only Administrator (Admin) accounts can configure center settings and VietQR payment accounts.",
                    "Access Restricted",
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
                ShowToast($"Center profile updated: {CenterProfileService.Current.DisplayCenterName}.");
            }
        }

        public void OpenShiftHandoverDialog()
        {
            if (!EnsureStaffOrAdminAccess("Shift Close & Cashier Handover")) return;

            using var dlg = new FormShiftHandoverDialog(_dbBilling, _dbStation, _dbUser);
            dlg.ShowDialog(this);
            LoadDashboardData();
        }

        public void OpenRemoteControlDialog(int? stationId = null)
        {
            if (!EnsureStaffOrAdminAccess("Station Remote Control")) return;

            int targetId = stationId ?? _selectedStation?.StationId ?? 1;
            var targetStation = _stations.FirstOrDefault(s => s.StationId == targetId) ?? _selectedStation;
            if (targetStation == null)
            {
                ShowNotification("Please select a station to control.", "No Station Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                Text = "Floorplan",
                Location = new Point(10, 7),
                Size = new Size(82, 30),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            _btnViewTable = new Button
            {
                Name = "btnViewTable",
                Text = "Table",
                Location = new Point(94, 7),
                Size = new Size(76, 30),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            _btnViewFloorplan.Click += (s, e) => SwitchViewMode(false);
            _btnViewTable.Click += (s, e) => SwitchViewMode(true);

            _cboStatusFilter = new ComboBox
            {
                Name = "cboStatusFilter",
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(182, 9),
                Size = new Size(146, 24)
            };
            _cboStatusFilter.Items.AddRange(new object[]
            {
                "All Statuses",
                "Available",
                "In Use",
                "Maintenance",
                "Tournament Lock"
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
                PlaceholderText = "Search station, IP, or customer (Ctrl+F)...",
                Location = new Point(338, 9),
                Size = new Size(236, 24)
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
                Text = "Clear",
                Location = new Point(582, 8),
                Size = new Size(70, 28),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Visible = false
            };
            UiThemeHelper.StyleSecondaryButton(_btnClearFilter);
            _btnClearFilter.Click += (s, e) => ClearFilters();

            _btnOrderQueue = new Button
            {
                Name = "btnOrderQueue",
                Text = "F&B Orders (0)",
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
            _dgvStationTable.Columns.Add("StationName", "Station");
            _dgvStationTable.Columns.Add("ZoneName", "Zone");
            _dgvStationTable.Columns.Add("HourlyRate", "Rate");
            _dgvStationTable.Columns.Add("StatusText", "Status");
            _dgvStationTable.Columns.Add("Customer", "Active Customer");
            _dgvStationTable.Columns.Add("Elapsed", "Elapsed");
            _dgvStationTable.Columns.Add("TempCost", "Est. Total");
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
                btnChatHub.Text = $"Desk Chat ({unread})";
                btnChatHub.BackColor = Color.FromArgb(234, 88, 12);
                btnChatHub.ForeColor = Color.White;
                btnChatHub.FlatAppearance.BorderSize = 0;
            }
            else
            {
                btnChatHub.Text = "Desk Chat";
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
            ShowToast("Search filters cleared.");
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
                return "Walk-in Guest";
            if (CurrentUserSession.IsMember && sess.UserId != CurrentUserSession.UserId)
                return "Occupied";
            var u = _users.FirstOrDefault(x => x.UserId == sess.UserId.Value);
            return u != null ? u.Username : "Member";
        }

        private static string GetVietnameseStatusLabel(ComputerStation station)
        {
            if (StationRemoteControlService.IsStationLocked(station.StationId, out _))
                return "Remote Locked";

            return station.Status switch
            {
                "InUse" => "In Use",
                "Maintenance" => "Maintenance",
                "TournamentLocked" => "Tournament Lock",
                _ => "Available"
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
                    string zoneName = zone?.ZoneName ?? $"Zone {st.ZoneId}";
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
                        tempCostText = $"{totalEst:N0} VND";
                    }

                    int idx = _dgvStationTable.Rows.Add(
                        st.StationId,
                        st.StationName,
                        zoneName,
                        $"{price:N0} VND/h",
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
                ShowToast("Station floorplan refreshed (F5).");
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
                $"Member account ({CurrentUserSession.Username}) does not have permission to access '{moduleName}'.",
                "Insufficient Permissions",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        public void ApplyRolePermissions()
        {
            if (!CurrentUserSession.IsLoggedIn)
            {
                lblCurrentUser.Text = "Preview Mode\n(Not signed in)";
                btnDangXuat.Visible = false;
                btnNavStation.Enabled = true;
                btnNavMember.Enabled = true;
                btnNavTournament.Enabled = true;
                btnNavBilling.Enabled = true;
                btnNavBilling.Text = "F&B & Revenue";
                btnChatHub.Enabled = true;
                btnChatStation.Enabled = true;
                btnDieuKhienMay.Enabled = true;
                btnAiAdvisor.Visible = true;
                btnAiAdvisor.Enabled = true;
                btnBanGiaoCa.Visible = true;
                btnBanGiaoCa.Enabled = true;
                btnCenterSettings.Visible = true;
                btnCenterSettings.Enabled = true;
                btnCenterSettings.Text = "Center Settings";
                if (_btnOrderQueue != null) { _btnOrderQueue.Visible = true; _btnOrderQueue.Enabled = true; }
                cboKhachHang.Enabled = true;
                cboGoiCuoc.Enabled = true;
                return;
            }

            btnDangXuat.Visible = true;

            if (CurrentUserSession.IsAdmin)
            {
                lblCurrentUser.Text = $"{CurrentUserSession.FullName} ({CurrentUserSession.Username})\nRole: Admin | Full Access";
                lblCurrentUser.ForeColor = Color.FromArgb(134, 239, 172);
                btnNavStation.Enabled = true;
                btnNavMember.Enabled = true;
                btnNavTournament.Enabled = true;
                btnNavBilling.Enabled = true;
                btnNavBilling.Text = "F&B & Revenue";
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
                btnCenterSettings.Text = "Center Settings";
                if (_btnOrderQueue != null) { _btnOrderQueue.Visible = true; _btnOrderQueue.Enabled = true; }
                cboKhachHang.Enabled = true;
                cboGoiCuoc.Enabled = true;
            }
            else if (CurrentUserSession.IsStaff)
            {
                lblCurrentUser.Text = $"{CurrentUserSession.FullName} ({CurrentUserSession.Username})\nRole: Staff | Desk Operations";
                lblCurrentUser.ForeColor = Color.FromArgb(125, 211, 252);
                btnNavStation.Enabled = true;
                btnNavMember.Enabled = true;
                btnNavTournament.Enabled = true;
                btnNavBilling.Enabled = false;
                btnNavBilling.Text = "Revenue (Admin)";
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
                btnCenterSettings.Text = "Settings (Admin)";
                if (_btnOrderQueue != null) { _btnOrderQueue.Visible = true; _btnOrderQueue.Enabled = true; }
                cboKhachHang.Enabled = true;
                cboGoiCuoc.Enabled = true;
            }
            else
            {
                lblCurrentUser.Text = $"{CurrentUserSession.FullName} ({CurrentUserSession.Username})\n{CurrentUserSession.MemberTier} Member | Wallet: {CurrentUserSession.Balance:N0} VND";
                lblCurrentUser.ForeColor = Color.FromArgb(253, 224, 71);
                btnNavStation.Enabled = false;
                btnNavMember.Enabled = false;
                btnNavTournament.Enabled = false;
                btnNavBilling.Enabled = false;
                btnNavBilling.Text = "F&B & Revenue";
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
            if (!EnsureStaffOrAdminAccess("Cashier Desk Chat"))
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
                        cboKhachHang.Items.Add($"{self.Username} - {self.FullName} ({self.Balance:N0} VND)");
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
                    cboKhachHang.Items.Add("Walk-in Guest (Cash)");
                    foreach (var user in _users)
                    {
                        _selectableUsers.Add(user);
                        string lockedTag = user.IsActive ? string.Empty : " [LOCKED]";
                        cboKhachHang.Items.Add($"{user.Username} - {user.FullName} ({user.Balance:N0} VND){lockedTag}");
                    }
                    cboKhachHang.SelectedIndex = 0;
                }

                RenderStationGrid();
                ApplyRolePermissions();
                UpdateOrderQueueBadge();
            }
            catch (Exception ex)
            {
                ShowNotification($"Error loading center data: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateOrderQueueBadge()
        {
            if (_btnOrderQueue == null || _btnOrderQueue.IsDisposed)
                return;
            try
            {
                int pending = _dbBilling.GetPendingServiceOrders(includeAllActiveSessionOrders: false).Count;
                _btnOrderQueue.Text = $"F&B Orders ({pending})";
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
                    var fallbackZone = new StationZone { ZoneId = 0, ZoneName = "Other Zones", BasePricePerHour = 10000m };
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
                    Text = "No stations match the current filter. Press Esc or Clear to view all."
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

            flpFilter.Controls.Add(CreateZoneFilterButton($"All ({_stations.Count})", null, UiThemeHelper.AccentBlue));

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
                    return $"{z.ZoneName} {(profile.HappyHourEnabled ? m.HappyHourPriceText : $"{z.BasePricePerHour:N0} VND/h")}";
                }))
                : "No zones configured (open Stations & Zones to set up)";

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
                Text = $"{profile.HappyHourSummary}: {zonePromoPreview}   |   Top-Up Bonus: 500K +20% • 1M +50% • 2M +100%"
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
                Text = $"RECEPTION DESK — {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()} • LIVE FLOORPLAN"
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
                Text = $"{zone.ZoneName.ToUpperInvariant()}  —  {zone.BasePricePerHour:N0} VND/h (Happy: {meta.HappyHourPriceText})  •  Available {available}/{zoneStations.Count} | In Use {inUse}"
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
                    Text = "No stations assigned to this zone yet."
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
            var itemRemote = new ToolStripMenuItem("Remote Control...", null, (s, e) => OpenRemoteControlDialog(station.StationId));
            var itemChat = new ToolStripMenuItem("Chat with Station", null, (s, e) => OpenChatHub(station.StationId));
            var itemForceLock = new ToolStripMenuItem("Force Lock Station", null, (s, e) =>
            {
                string op = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                StationRemoteControlService.SendForceLock(station.StationId, station.StationName, "Quick lock from desk floorplan", op);
                LoadDashboardData();
                ShowToast($"Force-locked station {station.StationName}.", isWarning: true);
            });
            var itemUnlock = new ToolStripMenuItem("Unlock Station", null, (s, e) =>
            {
                string op = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                StationRemoteControlService.SendUnlock(station.StationId, station.StationName, op);
                LoadDashboardData();
                ShowToast($"Unlocked station {station.StationName}.");
            });
            var itemKillApp = new ToolStripMenuItem("Force Close Running App / Game", null, (s, e) =>
            {
                string op = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                StationRemoteControlService.SendKillApp(station.StationId, station.StationName, "all", op);
                ShowToast($"Sent close-app command to {station.StationName}.");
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
                    statusText = "Locked";
                }
                else
                {
                    switch (st.Status)
                    {
                        case "InUse":
                            accent = UiThemeHelper.StatusInUse;
                            fill = isSel ? Color.FromArgb(255, 237, 213) : Color.FromArgb(255, 247, 237);
                            statusText = "In Use";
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
                            statusText = "Maintenance";
                            break;
                        case "TournamentLocked":
                            accent = UiThemeHelper.StatusTournament;
                            fill = Color.FromArgb(254, 252, 232);
                            statusText = "Tournament";
                            break;
                        default:
                            accent = UiThemeHelper.StatusAvailable;
                            fill = isSel ? Color.FromArgb(239, 246, 255) : UiThemeHelper.SurfaceWhite;
                            statusText = "Available";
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

            string tooltipText = $"{station.StationName} ({zone.ZoneName})\nIP: {station.IpAddress} | Rate: {zone.BasePricePerHour:N0} VND/h\nSpecs: {specSummary}\nDouble-click: Quick action | Right-click: Remote control";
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
                btn.Text = $"{station.StationName}\n{zoneName}\n[LOCKED]";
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
                    btn.Text = $"{station.StationName}\n{zoneName}\n[MAINTENANCE]";
                    break;
                case "TournamentLocked":
                    btn.BackColor = Color.FromArgb(254, 252, 232);
                    btn.FlatAppearance.BorderColor = isSelected ? UiThemeHelper.AccentBlue : Color.FromArgb(202, 138, 4);
                    btn.ForeColor = Color.FromArgb(133, 77, 14);
                    btn.Text = $"{station.StationName}\n{zoneName}\n[TOURNAMENT]";
                    break;
                case "Available":
                default:
                    btn.BackColor = isSelected ? Color.FromArgb(239, 246, 255) : UiThemeHelper.SurfaceWhite;
                    btn.FlatAppearance.BorderColor = isSelected ? UiThemeHelper.AccentBlue : Color.FromArgb(16, 185, 129);
                    btn.ForeColor = Color.FromArgb(15, 23, 42);
                    btn.Text = $"{station.StationName}\n{zoneName}\n[AVAILABLE]";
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
                return $"{station.StationName}\n{elapsedText}\n[IN USE]";
            }

            return $"{station.StationName}\n{zoneName}\n[IN USE]";
        }

        private string BuildActiveSessionRealtimeText(ComputerStation station, GamingSession active, decimal basePrice)
        {
            DateTime now = DateTime.Now;
            TimeSpan elapsed = now - active.StartTime;
            if (elapsed < TimeSpan.Zero)
                elapsed = TimeSpan.Zero;

            string cust = "Walk-in Guest";
            string memberTier = "Standard";
            if (active.UserId.HasValue)
            {
                var u = _users.FirstOrDefault(x => x.UserId == active.UserId.Value);
                if (u != null)
                {
                    memberTier = u.MemberTier;
                    cust = (CurrentUserSession.IsMember && active.UserId != CurrentUserSession.UserId)
                        ? "In use by another customer"
                        : $"{u.Username} ({u.MemberTier} | Wallet: {u.Balance:N0} VND)";
                }
                else if (CurrentUserSession.IsMember && active.UserId != CurrentUserSession.UserId)
                {
                    cust = "In use by another customer";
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
            string rateHint = isHappy ? $" | Happy: {effectiveRate:N0} VND/h" : string.Empty;

            return $"Active Session | Started: {active.StartTime:HH:mm:ss}\n" +
                   $"Duration: {(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2} | Plan: {active.TariffType}{rateHint}\n" +
                   $"Customer: {cust}\n" +
                   $"Est. Total: Time {estimatedPlay:N0} VND + F&B {active.ServiceCost:N0} VND = {estimatedTotal:N0} VND";
        }

        private void UpdateRealtimeDisplay()
        {
            if (IsDisposed)
                return;

            int availableCount = _stations.Count(s => string.Equals(s.Status, "Available", StringComparison.OrdinalIgnoreCase));
            int inUseCount = _stations.Count(s => string.Equals(s.Status, "InUse", StringComparison.OrdinalIgnoreCase));
            lblRealtimeSummary.Text = $"Available: {availableCount}  |  In Use: {inUseCount}  |  {DateTime.Now:HH:mm:ss}";

            foreach (var station in _stations)
            {
                if (!string.Equals(station.Status, "InUse", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (_stationButtons.TryGetValue(station.StationId, out Button? btn))
                {
                    var zone = _zones.FirstOrDefault(z => z.ZoneId == station.ZoneId);
                    string zoneName = zone?.ZoneName ?? $"Zone {station.ZoneId}";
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

            // Highlight selected station border on floorplan
            if (previousStation != null && previousStation.StationId != station.StationId &&
                _stationButtons.TryGetValue(previousStation.StationId, out var prevBtn))
            {
                var prevZone = _zones.FirstOrDefault(z => z.ZoneId == previousStation.ZoneId);
                ApplyStationTileVisual(prevBtn, previousStation, prevZone?.ZoneName ?? $"Zone {previousStation.ZoneId}", isSelected: false);
                prevBtn.Invalidate();
            }

            if (_stationButtons.TryGetValue(station.StationId, out var curBtn))
            {
                ApplyStationTileVisual(curBtn, station, zone?.ZoneName ?? $"Zone {station.ZoneId}", isSelected: true);
                curBtn.Invalidate();
            }

            lblMayDangChon.Text = $"Station: {station.StationName}";
            lblTrangThaiMay.Text = $"Status: {GetVietnameseStatusLabel(station)}";
            lblKhuVucMay.Text = $"Zone: {zone?.ZoneName ?? "Default"}";
            lblGiaGio.Text = profile.HappyHourEnabled && profile.HappyHourDiscountPercent > 0m
                ? $"Rate: {price:N0} VND/h  (Happy: {meta.HappyHourPriceText})"
                : $"Rate: {price:N0} VND/h";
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
                        lblKetQuaTinhTien.Text = $"Station {station.StationName} is currently IN USE.";
                    }
                    break;

                case "Maintenance":
                    lblTrangThaiMay.ForeColor = Color.Crimson;
                    btnMoMay.Enabled = false;
                    btnGoiMon.Enabled = false;
                    btnDongMay.Enabled = false;
                    btnBaoTri.Enabled = canOperateStations;
                    btnBaoTri.Text = "Set Available";
                    lblKetQuaTinhTien.Text = $"Station {station.StationName} is currently under technical MAINTENANCE.";
                    break;

                case "TournamentLocked":
                    lblTrangThaiMay.ForeColor = Color.DarkGoldenrod;
                    btnMoMay.Enabled = false;
                    btnGoiMon.Enabled = false;
                    btnDongMay.Enabled = false;
                    btnBaoTri.Enabled = false;
                    lblKetQuaTinhTien.Text = $"Station {station.StationName} is LOCKED for a center tournament.";
                    break;

                case "Available":
                default:
                    lblTrangThaiMay.ForeColor = Color.Green;
                    btnMoMay.Enabled = canOperateStations;
                    btnGoiMon.Enabled = false;
                    btnDongMay.Enabled = false;
                    btnBaoTri.Enabled = canOperateStations;
                    btnBaoTri.Text = "Set Maintenance";
                    lblKetQuaTinhTien.Text = canOperateStations
                        ? $"Station {station.StationName} is AVAILABLE. Select customer & tariff plan, then click START SESSION."
                        : $"Station {station.StationName} is AVAILABLE. Please contact front desk staff to start a session.";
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
            if (!EnsureStaffOrAdminAccess("Start Station Session")) return;

            var member = GetSelectedCustomer();
            int? userId = member?.UserId;
            string customerName = member != null ? $"{member.Username} - {member.FullName}" : "Walk-in Guest";

            string plan = cboGoiCuoc.SelectedItem?.ToString() ?? "Hourly";
            string tariffType = ResolveSelectedTariffType();

            if (string.Equals(tariffType, "MemberTier", StringComparison.OrdinalIgnoreCase) && !userId.HasValue)
            {
                ShowNotification(
                    "The MemberTier discount plan only applies to registered member accounts.",
                    "Select Member Account",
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

                lblKetQuaTinhTien.Text = $"Session started at: {session.StartTime:HH:mm:ss}\n" +
                                         $"Station: {stationName} | Plan: {plan}\n" +
                                         $"Customer: {customerName}\n" +
                                         $"Status: Billing in real time.";

                ShowNotification($"Started session on {stationName} for {customerName}!", "Session Started", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (StationInUseException ex)
            {
                ShowNotification(ex.Message, "Station In Use", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (InsufficientBalanceException ex)
            {
                ShowNotification(
                    $"{ex.Message}\nPlease top up the member's wallet in Member Management before starting a session.",
                    "Insufficient Wallet Balance",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch (InvalidOperationException ex)
            {
                ShowNotification(ex.Message, "Cannot Start Session", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (Exception ex)
            {
                ShowNotification($"Error starting session: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnDongMay_Click(object? sender, EventArgs e)
        {
            if (_selectedStation == null) return;
            if (!EnsureStaffOrAdminAccess("End Session & Checkout")) return;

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
                        $"{ex.Message}\nAdditional cash required at desk: {shortfall:N0} VND.\n\n" +
                        "Click YES to deduct the remaining wallet balance and collect the difference in cash.\n" +
                        "Click NO to keep the session open (customer tops up wallet first).",
                        "Insufficient Wallet Balance",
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
                        paymentDetail = $"\nWallet ({acctLabel}): Deducted {result.WalletDeducted:N0} VND. Cash due: {result.CashDue:N0} VND!";
                    }
                    else
                    {
                        paymentDetail = $"\nWallet ({acctLabel}): Deducted {result.WalletDeducted:N0} VND. Remaining: {result.RemainingBalance ?? 0m:N0} VND.";
                    }
                }
                else
                {
                    paymentDetail = "\nPayment method: Cash at reception desk.";
                }

                List<SessionServiceDetail> closedServices = result.SessionId > 0
                    ? _dbBilling.GetSessionServices(result.SessionId)
                    : new List<SessionServiceDetail>();

                string receiptText = $"=== SESSION CHECKOUT RECEIPT ===\n" +
                                     $"Station: {result.StationName} | Plan: {result.TariffDisplayName}\n" +
                                     $"Time: {result.StartTime:HH:mm} - {result.EndTime:HH:mm}\n" +
                                     $"Play: {result.PlayCost:N0} VND | F&B: {result.ServiceCost:N0} VND | TOTAL: {result.TotalCost:N0} VND" +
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
                        $"Session ended for {result.StationName}!\n" +
                        $"Total amount: {result.TotalCost:N0} VND.{paymentDetail}",
                        "Checkout Complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    ShowToast($"Closed session on {result.StationName} — Total: {result.TotalCost:N0} VND.");
                    if (_receiptDialogLauncher == null)
                    {
                        thermalReceiptDialog.ShowDialog(this);
                    }
                }
            }
            catch (InvalidOperationException ex)
            {
                ShowNotification(ex.Message, "Cannot Close Session", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (Exception ex)
            {
                ShowNotification($"Error closing session & checkout: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnBaoTri_Click(object? sender, EventArgs e)
        {
            if (_selectedStation == null) return;
            if (!EnsureStaffOrAdminAccess("Toggle Station Maintenance")) return;

            try
            {
                string stationName = _selectedStation.StationName;
                string nextStatus = _dbBilling.ToggleStationMaintenance(_selectedStation.StationId);
                _selectedStation.Status = nextStatus;
                LoadDashboardData();
                ShowToast(nextStatus == "Maintenance"
                    ? $"Switched {stationName} to Maintenance mode."
                    : $"Reopened {stationName} (Available).");
            }
            catch (StationInUseException ex)
            {
                ShowNotification(ex.Message, "Station Occupied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (InvalidOperationException ex)
            {
                ShowNotification(ex.Message, "Action Not Allowed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDashboardData();
            }
            catch (Exception ex)
            {
                ShowNotification($"Error updating maintenance status: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                throw new InvalidOperationException($"Station {stationId} has no active session for F&B ordering.");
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
            if (!EnsureStaffOrAdminAccess("Order F&B for Station")) return;

            if (!_activeSessions.TryGetValue(_selectedStation.StationId, out var session))
            {
                ShowNotification(
                    $"Station {_selectedStation.StationName} has no active session for ordering.",
                    "Session Not Started",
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
