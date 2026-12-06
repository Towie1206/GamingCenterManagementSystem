using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormClientDashboard
    {
        private readonly DBTournament _dbClientTournament = new();
        private TabPage? _tabTournaments;
        private DataGridView? _dgvOpenTournaments;
        private DataGridView? _dgvMyRegistrations;
        private Label? _lblSelectedTourneyInfo;
        private TextBox? _txtRegTeamName;
        private TextBox? _txtRegPhone;
        private TextBox? _txtRegNote;
        private Button? _btnSubmitRegistration;
        private Button? _btnCancelRegistration;
        private Label? _lblRegFeedback;

        private Panel? _pnlPromoPopup;
        private Label? _lblPromoBadge;
        private Label? _lblPromoTitle;
        private Label? _lblPromoDetails;
        private Button? _btnPromoRegister;
        private Button? _btnPromoDismiss;

        private List<Tournament> _openTournaments = new();
        private List<TournamentRegistration> _myRegistrations = new();
        private Tournament? _selectedClientTournament;
        private Tournament? _promotedTournament;

        private Action<TournamentPromotionBroadcast>? _onTournamentPromotedHandler;
        private Action<int>? _onTournamentRegistrationChangedHandler;

        public bool IsTournamentPromoPopupVisible => _pnlPromoPopup != null && !_pnlPromoPopup.IsDisposed && _pnlPromoPopup.Visible;
        public string TournamentPromoHeadline => _lblPromoTitle?.Text ?? string.Empty;

        private void InitializeCommunityTournamentFeature()
        {
            BuildCommunityTournamentTab();
            BuildTournamentPromoPopup();
            LoadCommunityTournamentsData();

            _onTournamentPromotedHandler = broadcast =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        LoadCommunityTournamentsData();
                        ShowTournamentPromoPopup(broadcast.Tournament, broadcast.CustomMessage);
                    }));
                }
                catch { }
            };

            _onTournamentRegistrationChangedHandler = _ =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(LoadCommunityTournamentsData));
                }
                catch { }
            };

            TournamentCommunityHub.OnTournamentPromoted += _onTournamentPromotedHandler;
            TournamentCommunityHub.OnRegistrationChanged += _onTournamentRegistrationChangedHandler;

            SizeChanged += (s, e) => PositionTournamentPromoPopup();
            Shown += (s, e) => TryAutoShowTournamentPromoPopup();
        }

        private void DisposeCommunityTournamentFeature()
        {
            if (_onTournamentPromotedHandler != null)
                TournamentCommunityHub.OnTournamentPromoted -= _onTournamentPromotedHandler;
            if (_onTournamentRegistrationChangedHandler != null)
                TournamentCommunityHub.OnRegistrationChanged -= _onTournamentRegistrationChangedHandler;
        }

        private void BuildCommunityTournamentTab()
        {
            _tabTournaments = new TabPage("GIẢI ĐẤU CỘNG ĐỒNG")
            {
                Name = "tabTournaments",
                BackColor = Color.FromArgb(15, 20, 31),
                ForeColor = Color.White,
                Padding = new Padding(14)
            };

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.FromArgb(20, 26, 38),
                Padding = new Padding(12, 8, 12, 8)
            };

            var lblBanner = new Label
            {
                Text = $"GIẢI ĐẤU CỘNG ĐỒNG {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()} — ĐĂNG KÝ THI ĐẤU TRỰC TIẾP TẠI MÁY TRẠM",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(248, 250, 252),
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var btnRefresh = new Button
            {
                Name = "btnRefreshClientTourneys",
                Text = "Làm mới",
                Dock = DockStyle.Right,
                Width = 96,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnRefresh.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
            btnRefresh.Click += (s, e) => LoadCommunityTournamentsData();

            pnlTop.Controls.Add(btnRefresh);
            pnlTop.Controls.Add(lblBanner);

            var pnlRight = new Panel
            {
                Dock = DockStyle.Right,
                Width = 370,
                BackColor = Color.FromArgb(20, 26, 38),
                Padding = new Padding(16)
            };

            var lblFormTitle = new Label
            {
                Text = "ĐĂNG KÝ THAM GIA GIẢI ĐẤU",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                Location = new Point(16, 14),
                Size = new Size(338, 24)
            };

            _lblSelectedTourneyInfo = new Label
            {
                Name = "lblSelectedTourneyInfo",
                Text = "Chọn một giải đấu đang mở bên trái để đăng ký.",
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = Color.FromArgb(203, 213, 225),
                BackColor = Color.FromArgb(15, 20, 31),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8),
                Location = new Point(16, 44),
                Size = new Size(338, 84)
            };

            var lblTeam = new Label
            {
                Text = "Tên đội / Nickname thi đấu (*):",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(226, 232, 240),
                Location = new Point(16, 140),
                AutoSize = true
            };

            _txtRegTeamName = new TextBox
            {
                Name = "txtRegTeamName",
                Location = new Point(16, 162),
                Size = new Size(338, 26),
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5F),
                PlaceholderText = "VD: Team Master 5v5 hoặc Nickname cá nhân..."
            };

            var lblPhone = new Label
            {
                Text = "Số điện thoại liên hệ:",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(226, 232, 240),
                Location = new Point(16, 198),
                AutoSize = true
            };

            _txtRegPhone = new TextBox
            {
                Name = "txtRegPhone",
                Location = new Point(16, 220),
                Size = new Size(338, 26),
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5F),
                PlaceholderText = "Nhập SĐT đội trưởng để BTC liên hệ..."
            };

            var lblNote = new Label
            {
                Text = "Thành viên / Ghi chú thêm:",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(226, 232, 240),
                Location = new Point(16, 256),
                AutoSize = true
            };

            _txtRegNote = new TextBox
            {
                Name = "txtRegNote",
                Location = new Point(16, 278),
                Size = new Size(338, 56),
                Multiline = true,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9F),
                PlaceholderText = "Ghi tên đồng đội, vai trò hoặc yêu cầu xếp máy..."
            };

            _btnSubmitRegistration = new Button
            {
                Name = "btnSubmitRegistration",
                Text = "ĐĂNG KÝ THAM GIA GIẢI",
                Location = new Point(16, 348),
                Size = new Size(338, 40),
                BackColor = UiThemeHelper.AccentBlue,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnSubmitRegistration.FlatAppearance.BorderSize = 0;
            _btnSubmitRegistration.Click += BtnSubmitRegistration_Click;

            _lblRegFeedback = new Label
            {
                Name = "lblRegFeedback",
                Location = new Point(16, 398),
                Size = new Size(338, 52),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184),
                Text = "Hệ thống sẽ gửi hồ sơ đăng ký trực tiếp tới quầy tổ chức giải."
            };

            pnlRight.Controls.AddRange(new Control[]
            {
                lblFormTitle, _lblSelectedTourneyInfo, lblTeam, _txtRegTeamName,
                lblPhone, _txtRegPhone, lblNote, _txtRegNote, _btnSubmitRegistration, _lblRegFeedback
            });

            var pnlLeft = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 20, 31),
                Padding = new Padding(0, 10, 12, 0)
            };

            var lblOpenHeader = new Label
            {
                Text = "GIẢI ĐẤU ĐANG MỞ ĐĂNG KÝ",
                Dock = DockStyle.Top,
                Height = 26,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(248, 250, 252)
            };

            _dgvOpenTournaments = CreateDarkClientGrid("dgvOpenTournaments");
            _dgvOpenTournaments.Dock = DockStyle.Fill;
            _dgvOpenTournaments.SelectionChanged += DgvOpenTournaments_SelectionChanged;

            var pnlMyRegs = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 190,
                Padding = new Padding(0, 10, 0, 0),
                BackColor = Color.FromArgb(15, 20, 31)
            };

            var pnlMyRegHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(15, 20, 31)
            };

            var lblMyRegTitle = new Label
            {
                Text = "GIẢI BẠN ĐÃ ĐĂNG KÝ",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(248, 250, 252),
                TextAlign = ContentAlignment.MiddleLeft
            };

            _btnCancelRegistration = new Button
            {
                Name = "btnCancelRegistration",
                Text = "Hủy đăng ký đã chọn",
                Dock = DockStyle.Right,
                Width = 152,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.FromArgb(248, 113, 113),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnCancelRegistration.FlatAppearance.BorderColor = Color.FromArgb(127, 29, 29);
            _btnCancelRegistration.Click += BtnCancelRegistration_Click;

            pnlMyRegHeader.Controls.Add(_btnCancelRegistration);
            pnlMyRegHeader.Controls.Add(lblMyRegTitle);

            _dgvMyRegistrations = CreateDarkClientGrid("dgvMyRegistrations");
            _dgvMyRegistrations.Dock = DockStyle.Fill;

            pnlMyRegs.Controls.Add(_dgvMyRegistrations);
            pnlMyRegs.Controls.Add(pnlMyRegHeader);

            pnlLeft.Controls.Add(_dgvOpenTournaments);
            pnlLeft.Controls.Add(lblOpenHeader);
            pnlLeft.Controls.Add(pnlMyRegs);

            _tabTournaments.Controls.Add(pnlLeft);
            _tabTournaments.Controls.Add(pnlRight);
            _tabTournaments.Controls.Add(pnlTop);

            tabMain.TabPages.Add(_tabTournaments);
        }

        private static DataGridView CreateDarkClientGrid(string name)
        {
            var dgv = new DataGridView
            {
                Name = name,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.FromArgb(20, 26, 38),
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(38, 49, 68),
                EnableHeadersVisualStyles = false
            };

            dgv.ColumnHeadersHeight = 32;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 41, 59);

            dgv.DefaultCellStyle.BackColor = Color.FromArgb(20, 26, 38);
            dgv.DefaultCellStyle.ForeColor = Color.FromArgb(226, 232, 240);
            dgv.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(29, 78, 216);
            dgv.DefaultCellStyle.SelectionForeColor = Color.White;
            dgv.RowTemplate.Height = 30;
            return dgv;
        }

        private void BuildTournamentPromoPopup()
        {
            _pnlPromoPopup = new Panel
            {
                Name = "pnlTournamentPromoPopup",
                Size = new Size(430, 176),
                BackColor = Color.FromArgb(22, 30, 46),
                Visible = false,
                Padding = new Padding(14)
            };

            _pnlPromoPopup.Paint += (s, e) =>
            {
                using var borderPen = new Pen(UiThemeHelper.AccentBlue, 2);
                e.Graphics.DrawRectangle(borderPen, 1, 1, _pnlPromoPopup.Width - 2, _pnlPromoPopup.Height - 2);
                using var topBar = new SolidBrush(UiThemeHelper.AccentBlue);
                e.Graphics.FillRectangle(topBar, 0, 0, _pnlPromoPopup.Width, 5);
            };

            _lblPromoBadge = new Label
            {
                Text = "GIẢI ĐẤU CỘNG ĐỒNG ĐANG MỞ ĐĂNG KÝ",
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(251, 191, 36),
                Location = new Point(14, 12),
                Size = new Size(370, 18)
            };

            var btnCloseX = new Button
            {
                Text = "×",
                Location = new Point(392, 8),
                Size = new Size(28, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCloseX.FlatAppearance.BorderSize = 0;
            btnCloseX.Click += (s, e) => DismissTournamentPromoPopup();

            _lblPromoTitle = new Label
            {
                Name = "lblPromoTitle",
                Text = $"{CenterProfileService.Current.DisplayCenterName} Community Cup",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(14, 34),
                Size = new Size(398, 24),
                AutoEllipsis = true
            };

            _lblPromoDetails = new Label
            {
                Name = "lblPromoDetails",
                Text = string.Empty,
                Font = new Font("Segoe UI", 8.8F),
                ForeColor = Color.FromArgb(203, 213, 225),
                Location = new Point(14, 60),
                Size = new Size(398, 60)
            };

            _btnPromoRegister = new Button
            {
                Name = "btnPromoRegister",
                Text = "Đăng ký tham gia ngay",
                Location = new Point(14, 128),
                Size = new Size(210, 34),
                BackColor = UiThemeHelper.AccentBlue,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnPromoRegister.FlatAppearance.BorderSize = 0;
            _btnPromoRegister.Click += (s, e) =>
            {
                var target = _promotedTournament;
                DismissTournamentPromoPopup();
                SwitchToTournamentsTab();
                if (target != null)
                {
                    SelectClientTournament(target.TournamentId);
                }
                _txtRegTeamName?.Focus();
            };

            _btnPromoDismiss = new Button
            {
                Name = "btnPromoDismiss",
                Text = "Để sau",
                Location = new Point(234, 128),
                Size = new Size(100, 34),
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.FromArgb(203, 213, 225),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnPromoDismiss.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
            _btnPromoDismiss.Click += (s, e) => DismissTournamentPromoPopup();

            _pnlPromoPopup.Controls.AddRange(new Control[]
            {
                _lblPromoBadge, btnCloseX, _lblPromoTitle, _lblPromoDetails, _btnPromoRegister, _btnPromoDismiss
            });

            Controls.Add(_pnlPromoPopup);
            PositionTournamentPromoPopup();
        }

        private void PositionTournamentPromoPopup()
        {
            if (_pnlPromoPopup == null || _pnlPromoPopup.IsDisposed) return;
            int x = Math.Max(16, ClientSize.Width - _pnlPromoPopup.Width - 22);
            int y = Math.Max(140, ClientSize.Height - _pnlPromoPopup.Height - 22);
            _pnlPromoPopup.Location = new Point(x, y);
        }

        private void TryAutoShowTournamentPromoPopup()
        {
            if (IsDisposed || IsScreenLocked) return;

            var latest = TournamentCommunityHub.LatestPromotion;
            Tournament? candidate = null;
            string? customNote = null;

            if (latest != null && string.Equals(latest.Tournament.Status, "Upcoming", StringComparison.OrdinalIgnoreCase))
            {
                candidate = latest.Tournament;
                customNote = latest.CustomMessage;
            }
            else if (_openTournaments.Count > 0)
            {
                candidate = _openTournaments.FirstOrDefault(t =>
                    !_myRegistrations.Any(r =>
                        r.TournamentId == t.TournamentId &&
                        !string.Equals(r.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)));
            }

            if (candidate != null)
            {
                ShowTournamentPromoPopup(candidate, customNote);
            }
        }

        public void ShowTournamentPromoPopup(Tournament tournament, string? customMessage = null)
        {
            if (_pnlPromoPopup == null || _pnlPromoPopup.IsDisposed || tournament == null) return;

            _promotedTournament = tournament;
            int regCount = _dbClientTournament.GetRegistrationsByTournament(tournament.TournamentId)
                .Count(r => !string.Equals(r.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
            var vi = CultureInfo.GetCultureInfo("vi-VN");

            _lblPromoTitle!.Text = $"{tournament.Title} ({tournament.GameTitle})";
            string headlineNote = string.IsNullOrWhiteSpace(customMessage)
                ? $"Bộ môn: {tournament.GameTitle}  |  Thể thức: {tournament.FormatType}"
                : customMessage.Trim();
            _lblPromoDetails!.Text =
                $"{headlineNote}\n" +
                $"Tổng giải thưởng: {tournament.PrizePool.ToString("N0", vi)} VNĐ  |  Đã đăng ký: {regCount} đội\n" +
                $"Khởi tranh: {tournament.StartDate:dd/MM/yyyy HH:mm}";

            PositionTournamentPromoPopup();
            _pnlPromoPopup.Visible = true;
            _pnlPromoPopup.BringToFront();
            if (pnlLockOverlay.Visible)
            {
                pnlLockOverlay.BringToFront();
            }
        }

        public void DismissTournamentPromoPopup()
        {
            if (_pnlPromoPopup != null && !_pnlPromoPopup.IsDisposed)
            {
                _pnlPromoPopup.Visible = false;
            }
        }

        public void SwitchToTournamentsTab()
        {
            if (_tabTournaments != null && tabMain.TabPages.Contains(_tabTournaments))
            {
                tabMain.SelectedTab = _tabTournaments;
                LoadCommunityTournamentsData();
            }
        }

        public void LoadCommunityTournamentsData()
        {
            if (IsDisposed || _dgvOpenTournaments == null || _dgvMyRegistrations == null) return;

            try
            {
                _openTournaments = _dbClientTournament.GetOpenTournamentsForRegistration();
                string currentUser = string.IsNullOrWhiteSpace(MemberUsername) ? CurrentUserSession.Username : MemberUsername;
                _myRegistrations = _dbClientTournament.GetRegistrationsByUsername(currentUser);
                var allTournaments = _dbClientTournament.GetAll().ToDictionary(t => t.TournamentId, t => t);
                var vi = CultureInfo.GetCultureInfo("vi-VN");

                _dgvOpenTournaments.DataSource = _openTournaments.Select(t =>
                {
                    int activeTeams = _dbClientTournament.GetRegistrationsByTournament(t.TournamentId)
                        .Count(r => !string.Equals(r.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
                    return new
                    {
                        MaGiai = t.TournamentId,
                        TenGiai = t.Title,
                        BoMon = t.GameTitle,
                        TheThuc = t.FormatType,
                        GiaiThuong = $"{t.PrizePool.ToString("N0", vi)} VNĐ",
                        KhoiTranh = t.StartDate.ToString("dd/MM/yyyy HH:mm"),
                        SoDoiDK = activeTeams
                    };
                }).ToList();

                SetColumnHeader(_dgvOpenTournaments, "MaGiai", "Mã");
                SetColumnHeader(_dgvOpenTournaments, "TenGiai", "Tên giải đấu");
                SetColumnHeader(_dgvOpenTournaments, "BoMon", "Bộ môn");
                SetColumnHeader(_dgvOpenTournaments, "TheThuc", "Thể thức");
                SetColumnHeader(_dgvOpenTournaments, "GiaiThuong", "Quỹ thưởng");
                SetColumnHeader(_dgvOpenTournaments, "KhoiTranh", "Khởi tranh");
                SetColumnHeader(_dgvOpenTournaments, "SoDoiDK", "Đội ĐK");

                _dgvMyRegistrations.DataSource = _myRegistrations.Select(r =>
                {
                    allTournaments.TryGetValue(r.TournamentId, out var t);
                    string statusLabel = r.Status switch
                    {
                        "Approved" => "Đã duyệt",
                        "Cancelled" => "Đã hủy",
                        _ => "Chờ duyệt"
                    };
                    return new
                    {
                        MaDK = r.RegistrationId,
                        GiaiDau = t?.Title ?? $"Giải #{r.TournamentId}",
                        BoMon = t?.GameTitle ?? "-",
                        TenDoi = r.TeamName,
                        TrangThai = statusLabel,
                        ThoiGian = r.RegisteredAt.ToString("dd/MM HH:mm")
                    };
                }).ToList();

                SetColumnHeader(_dgvMyRegistrations, "MaDK", "Mã ĐK");
                SetColumnHeader(_dgvMyRegistrations, "GiaiDau", "Giải đấu");
                SetColumnHeader(_dgvMyRegistrations, "BoMon", "Bộ môn");
                SetColumnHeader(_dgvMyRegistrations, "TenDoi", "Đội / Nickname");
                SetColumnHeader(_dgvMyRegistrations, "TrangThai", "Trạng thái");
                SetColumnHeader(_dgvMyRegistrations, "ThoiGian", "Thời gian ĐK");

                if (_openTournaments.Count > 0)
                {
                    int targetId = _selectedClientTournament?.TournamentId ?? _openTournaments[0].TournamentId;
                    SelectClientTournament(targetId);
                }
                else
                {
                    _selectedClientTournament = null;
                    if (_lblSelectedTourneyInfo != null)
                        _lblSelectedTourneyInfo.Text = "Hiện chưa có giải đấu cộng đồng nào đang mở đăng ký.";
                }
            }
            catch { }
        }

        private static void SetColumnHeader(DataGridView dgv, string colName, string header)
        {
            if (dgv.Columns[colName] is DataGridViewColumn col)
                col.HeaderText = header;
        }

        private void SelectClientTournament(int tournamentId)
        {
            var found = _openTournaments.FirstOrDefault(t => t.TournamentId == tournamentId) ?? _openTournaments.FirstOrDefault();
            _selectedClientTournament = found;

            if (_dgvOpenTournaments != null && found != null)
            {
                foreach (DataGridViewRow row in _dgvOpenTournaments.Rows)
                {
                    if (row.Cells["MaGiai"].Value != null &&
                        Convert.ToInt32(row.Cells["MaGiai"].Value) == found.TournamentId)
                    {
                        row.Selected = true;
                        break;
                    }
                }
            }

            UpdateSelectedTourneySummaryLabel();
        }

        private void DgvOpenTournaments_SelectionChanged(object? sender, EventArgs e)
        {
            if (_dgvOpenTournaments == null || _dgvOpenTournaments.SelectedRows.Count == 0) return;
            var val = _dgvOpenTournaments.SelectedRows[0].Cells["MaGiai"].Value;
            if (val == null) return;
            int id = Convert.ToInt32(val);
            _selectedClientTournament = _openTournaments.FirstOrDefault(t => t.TournamentId == id);
            UpdateSelectedTourneySummaryLabel();
        }

        private void UpdateSelectedTourneySummaryLabel()
        {
            if (_lblSelectedTourneyInfo == null) return;
            if (_selectedClientTournament == null)
            {
                _lblSelectedTourneyInfo.Text = "Chọn một giải đấu đang mở bên trái để đăng ký.";
                return;
            }

            var t = _selectedClientTournament;
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            _lblSelectedTourneyInfo.Text =
                $"{t.Title}\n" +
                $"Bộ môn: {t.GameTitle}  |  Thể thức: {t.FormatType}\n" +
                $"Quỹ thưởng: {t.PrizePool.ToString("N0", vi)} VNĐ  |  Ngày: {t.StartDate:dd/MM/yyyy HH:mm}";
        }

        public TournamentRegistration SubmitTournamentRegistration(int tournamentId, string teamName, string? phone = null, string? note = null)
        {
            string user = string.IsNullOrWhiteSpace(MemberUsername) ? CurrentUserSession.Username : MemberUsername;
            string fullName = string.IsNullOrWhiteSpace(MemberFullName) ? CurrentUserSession.FullName : MemberFullName;
            int? uid = MemberUserId > 0 ? MemberUserId : (CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null);

            var reg = _dbClientTournament.RegisterForTournament(
                tournamentId,
                uid,
                string.IsNullOrWhiteSpace(user) ? "guest" : user,
                string.IsNullOrWhiteSpace(fullName) ? $"Hội viên {CenterProfileService.Current.DisplayCenterName}" : fullName,
                teamName,
                phone,
                note);

            LoadCommunityTournamentsData();
            return reg;
        }

        private void BtnSubmitRegistration_Click(object? sender, EventArgs e)
        {
            if (_selectedClientTournament == null)
            {
                SetRegistrationFeedback("Vui lòng chọn một giải đấu đang mở đăng ký.", isError: true);
                return;
            }

            string teamName = _txtRegTeamName?.Text.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(teamName))
            {
                SetRegistrationFeedback("Vui lòng nhập Tên đội hoặc Nickname thi đấu.", isError: true);
                _txtRegTeamName?.Focus();
                return;
            }

            try
            {
                var created = SubmitTournamentRegistration(
                    _selectedClientTournament.TournamentId,
                    teamName,
                    _txtRegPhone?.Text,
                    _txtRegNote?.Text);

                _txtRegTeamName?.Clear();
                _txtRegNote?.Clear();
                DismissTournamentPromoPopup();
                SetRegistrationFeedback(
                    $"Đăng ký thành công đội '{created.TeamName}' vào giải '{_selectedClientTournament.Title}'! Vui lòng chờ BTC duyệt đội.",
                    isError: false);
            }
            catch (Exception ex)
            {
                SetRegistrationFeedback(ex.Message, isError: true);
            }
        }

        private void BtnCancelRegistration_Click(object? sender, EventArgs e)
        {
            if (_dgvMyRegistrations == null || _dgvMyRegistrations.SelectedRows.Count == 0)
            {
                SetRegistrationFeedback("Vui lòng chọn một lượt đăng ký để hủy.", isError: true);
                return;
            }

            int regId = Convert.ToInt32(_dgvMyRegistrations.SelectedRows[0].Cells["MaDK"].Value);
            string user = string.IsNullOrWhiteSpace(MemberUsername) ? CurrentUserSession.Username : MemberUsername;
            if (_dbClientTournament.CancelRegistrationByMember(regId, user))
            {
                LoadCommunityTournamentsData();
                SetRegistrationFeedback("Đã hủy đăng ký tham gia giải đấu.", isError: false);
            }
            else
            {
                SetRegistrationFeedback("Lượt đăng ký này đã được hủy trước đó hoặc không thể hủy.", isError: true);
            }
        }

        private void SetRegistrationFeedback(string text, bool isError)
        {
            if (_lblRegFeedback == null) return;
            _lblRegFeedback.Text = text;
            _lblRegFeedback.ForeColor = isError ? Color.FromArgb(248, 113, 113) : Color.FromArgb(74, 222, 128);
        }
    }
}
