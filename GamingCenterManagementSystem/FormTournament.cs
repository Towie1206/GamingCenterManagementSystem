using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormTournament : Form
    {
        private readonly DBTournament _dbTournament = new();
        private DBTournament? _stationManagerDb;
        private TournamentStationManager _stationManager;
        private List<Tournament> _tournamentList = new();
        private List<TournamentMatch> _matchList = new();
        private Tournament? _selectedTournament = null;
        private TournamentMatch? _selectedMatch = null;
        private bool _loadingTournaments;
        private bool _updatingChecklistProgrammatically;

        private sealed class StationCheckItem
        {
            public int StationId { get; init; }
            public int ZoneId { get; init; }
            public string StationName { get; init; } = string.Empty;
            public string Status { get; init; } = string.Empty;
            public bool IsOccupied { get; init; }
            public bool CanLock => !IsOccupied && string.Equals(Status, "Available", StringComparison.OrdinalIgnoreCase);

            public override string ToString() => $"{StationName} [{(IsOccupied ? "In Use (Active)" : Status)}]";
        }

        private sealed class LockModeOption
        {
            public string Label { get; init; } = string.Empty;
            public int? ZoneId { get; init; }
            public int TargetCount { get; init; }
            public override string ToString() => Label;
        }

        private bool _updatingModeCombo;

        // Delegate / Action for tournament events (Chapter 4 Delegate requirement)
        public Action<string>? OnTournamentEvent;

        public TournamentStationManager StationManager => EnsureStationManager();

        public FormTournament()
        {
            InitializeComponent();
            _stationManager = new TournamentStationManager(new TournamentMachineLockEngine(), _dbTournament);
            UiThemeHelper.StyleSecondaryForm(this);
            ApplyTournamentThemePolish();
            cboCheDoKhoaMay.SelectedIndex = 0;
            SetupEvents();
            LoadTournaments();
            LoadStationsChecklist();
        }

        private TournamentStationManager EnsureStationManager()
        {
            if (_stationManager == null || !ReferenceEquals(_stationManagerDb, _dbTournament))
            {
                _stationManagerDb = _dbTournament;
                _stationManager = new TournamentStationManager(new TournamentMachineLockEngine(), _dbTournament);
            }
            return _stationManager;
        }

        private void ApplyTournamentThemePolish()
        {
            BackColor = UiThemeHelper.CanvasLight;
            UiThemeHelper.StylePrimaryButton(btnTaoGiai);
            UiThemeHelper.StyleSecondaryButton(btnCapNhatGiai);
            UiThemeHelper.StyleDangerButton(btnXoaGiai);
            UiThemeHelper.StyleSecondaryButton(btnLamMoi);
            UiThemeHelper.StylePrimaryButton(btnKhoaMayGiaiDau);
            UiThemeHelper.StylePrimaryButton(btnCapNhatKetQua);
            btnMoKhoaMay.FlatAppearance.BorderSize = 0;
            btnThemTranDau.FlatAppearance.BorderSize = 0;
            btnTaoVongSau.FlatAppearance.BorderSize = 0;
        }

        private void SetupEvents()
        {
            // ToolTip được giải phóng cùng các component của form.
            components ??= new System.ComponentModel.Container();
            var tip = new ToolTip(components);
            tip.SetToolTip(btnTaoVongSau, "Automatically pair current round winners for the next round");
            tip.SetToolTip(cboCheDoKhoaMay, "Flexibly lock 5 PCs, 10 PCs (5v5), or a full zone from SQL Server");
            tip.SetToolTip(btnKhoaMayGiaiDau, "Activate TournamentMode and lock selected stations for the match");
            tip.SetToolTip(btnMoKhoaMay, "Release selected TournamentLocked stations back to Available");
            tip.SetToolTip(clbDanMay, "Select Available stations or choose a zone preset above");

            Load += (s, e) =>
            {
                if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.CanManageOperations)
                {
                    MessageBox.Show(
                        this,
                        "Member accounts do not have permission to access Tournament Management.",
                        "Access Denied",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    Close();
                    return;
                }
                btnXoaGiai.Enabled = !CurrentUserSession.IsLoggedIn || CurrentUserSession.IsAdmin;
                RefreshTournamentData();
            };
            btnTaoGiai.Click += BtnTaoGiai_Click;
            btnCapNhatGiai.Click += BtnCapNhatGiai_Click;
            btnXoaGiai.Click += BtnXoaGiai_Click;
            btnLamMoi.Click += (s, e) => RefreshTournamentData();

            cboCheDoKhoaMay.SelectedIndexChanged += CboCheDoKhoaMay_SelectedIndexChanged;
            btnKhoaMayGiaiDau.Click += BtnKhoaMayGiaiDau_Click;
            btnMoKhoaMay.Click += BtnMoKhoaMay_Click;

            btnThemTranDau.Click += BtnThemTranDau_Click;
            btnCapNhatKetQua.Click += BtnCapNhatKetQua_Click;
            btnTaoVongSau.Click += BtnTaoVongSau_Click;
            clbDanMay.ItemCheck += ClbDanMay_ItemCheck;

            dgvGiaiDau.SelectionChanged += DgvGiaiDau_SelectionChanged;
            dgvTranDau.SelectionChanged += DgvTranDau_SelectionChanged;
            dgvTranDau.CellFormatting += DgvTranDau_CellFormatting;

            // Bổ sung nút mở Bảng Vinh Danh Top MVP & Biên Bản Cơ Cấu Giải Thưởng trên Header
            var btnVinhDanhMvp = new Button
            {
                Name = "btnVinhDanhMvp",
                Text = "MVP Hall of Fame",
                Size = new Size(146, 34),
                Location = new Point(pnlHeader.Width - 162, 16),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.FromArgb(245, 158, 11),
                ForeColor = Color.FromArgb(15, 23, 42),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnVinhDanhMvp.FlatAppearance.BorderSize = 0;
            btnVinhDanhMvp.Click += (s, e) =>
            {
                using var dlg = new FormTournamentLeaderboard(_dbTournament, _selectedTournament);
                dlg.ShowDialog(this);
            };
            pnlHeader.Controls.Add(btnVinhDanhMvp);
            tip.SetToolTip(btnVinhDanhMvp, "Open Top MVP Hall of Fame & Tournament Achievements (stored in SQL Server)");

            var btnBienBanGiai = new Button
            {
                Name = "btnBienBanGiai",
                Text = "Prize Report",
                Size = new Size(156, 34),
                Location = new Point(pnlHeader.Width - 328, 16),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = UiThemeHelper.AccentBlue,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnBienBanGiai.FlatAppearance.BorderSize = 0;
            btnBienBanGiai.Click += (s, e) =>
            {
                int tid = _selectedTournament?.TournamentId ?? 1;
                decimal pool = _selectedTournament != null && _selectedTournament.PrizePool > 0
                    ? _selectedTournament.PrizePool
                    : 5000000m;
                using var dlg = new FormTournamentPrizeReportDialog(_dbTournament, tid, pool);
                dlg.ShowDialog(this);
            };
            pnlHeader.Controls.Add(btnBienBanGiai);
            tip.SetToolTip(btnBienBanGiai, "View and export the Prize Pool Report for the selected tournament");

            var btnDanhSachDangKy = new Button
            {
                Name = "btnDanhSachDangKy",
                Text = "Registrations",
                Size = new Size(124, 30),
                Location = new Point(pnlStats.Width - 140, 7),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(btnDanhSachDangKy);
            btnDanhSachDangKy.Click += (s, e) =>
            {
                if (_selectedTournament == null)
                {
                    MessageBox.Show("Please select a tournament to view registrations.", "No Tournament Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var dlg = new FormTournamentRegistrationsDialog(_dbTournament, _selectedTournament);
                dlg.ShowDialog(this);
                if (dlg.MatchesCreated)
                {
                    LoadMatchesForSelectedTournament(_selectedTournament.TournamentId);
                    UpdateStatistics();
                }
            };
            pnlStats.Controls.Add(btnDanhSachDangKy);
            tip.SetToolTip(btnDanhSachDangKy, "View member registrations, approve teams, and auto-pair Round 1");

            var btnQuangBaGiai = new Button
            {
                Name = "btnQuangBaGiai",
                Text = "Broadcast Promo",
                Size = new Size(156, 30),
                Location = new Point(pnlStats.Width - 306, 7),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StylePrimaryButton(btnQuangBaGiai);
            btnQuangBaGiai.Click += (s, e) =>
            {
                if (_selectedTournament == null)
                {
                    MessageBox.Show("Please select an Upcoming tournament to broadcast to stations.", "No Tournament Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!string.Equals(_selectedTournament.Status, "Upcoming", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Only tournaments with 'Upcoming' status can be broadcast for registration.", "Registration Closed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                TournamentCommunityHub.BroadcastPromotion(_selectedTournament);
                OnTournamentEvent?.Invoke($"Broadcasted promo for '{_selectedTournament.Title}' ({_selectedTournament.GameTitle}) to all stations.");
                MessageBox.Show(
                    $"Promotional popup for '{_selectedTournament.Title}' ({_selectedTournament.GameTitle}) has been broadcast to all active stations.\nLogged-in members can view and register directly.",
                    "Community Promo Broadcasted",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            };
            pnlStats.Controls.Add(btnQuangBaGiai);
            tip.SetToolTip(btnQuangBaGiai, "Broadcast a community tournament promo popup to all member stations");
        }

        private void DgvTranDau_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || !dgvTranDau.Columns.Contains("TrangThai")) return;

            string? status = dgvTranDau.Rows[e.RowIndex].Cells["TrangThai"].Value?.ToString();
            switch (status?.ToUpperInvariant())
            {
                case "PENDING":
                    e.CellStyle.BackColor = Color.FromArgb(255, 248, 220);
                    e.CellStyle.ForeColor = Color.FromArgb(120, 76, 0);
                    break;
                case "PLAYING":
                    e.CellStyle.BackColor = Color.FromArgb(225, 240, 255);
                    e.CellStyle.ForeColor = Color.FromArgb(0, 77, 130);
                    break;
                case "FINISHED":
                    e.CellStyle.BackColor = Color.FromArgb(232, 245, 233);
                    e.CellStyle.ForeColor = Color.FromArgb(27, 94, 32);
                    break;
            }
            // Giữ nguyên SelectionBackColor/SelectionForeColor để dòng được chọn vẫn nổi bật.
        }

        private void RefreshTournamentData()
        {
            LoadTournaments(_selectedTournament?.TournamentId);
            LoadStationsChecklist();
        }

        private void LoadTournaments(int? preserveTournamentId = null)
        {
            try
            {
                _tournamentList = _dbTournament.GetAll();
                _loadingTournaments = true;
                try
                {
                    BindTournamentGrid(_tournamentList);
                    if (preserveTournamentId.HasValue)
                    {
                        foreach (DataGridViewRow row in dgvGiaiDau.Rows)
                        {
                            if (Convert.ToInt32(row.Cells["MaGiai"].Value) != preserveTournamentId.Value) continue;
                            dgvGiaiDau.CurrentCell = row.Cells["MaGiai"];
                            row.Selected = true;
                            break;
                        }
                    }
                }
                finally
                {
                    _loadingTournaments = false;
                }

                if (_tournamentList.Count == 0)
                {
                    _selectedTournament = null;
                    _selectedMatch = null;
                    _matchList.Clear();
                    dgvTranDau.DataSource = null;
                    ClearMatchInputs();
                    txtTournamentId.Clear();
                }
                else
                {
                    DgvGiaiDau_SelectionChanged(dgvGiaiDau, EventArgs.Empty);
                }
                UpdateStatistics();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load tournaments: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BindTournamentGrid(List<Tournament> tournaments)
        {
            // LINQ projection for tournaments
            var displayData = tournaments.Select(t => new
            {
                MaGiai = t.TournamentId,
                TenGiaiDau = t.Title,
                TuaGame = t.GameTitle,
                TheThuc = t.FormatType,
                TienThuong = $"{t.PrizePool:N0} VND",
                TrangThai = t.Status,
                NgayKhoiTranh = t.StartDate.ToString("dd/MM/yyyy HH:mm")
            }).ToList();

            dgvGiaiDau.DataSource = displayData;

            if (dgvGiaiDau.Columns["MaGiai"] is DataGridViewColumn col1) col1.HeaderText = "ID";
            if (dgvGiaiDau.Columns["TenGiaiDau"] is DataGridViewColumn col2) col2.HeaderText = "Tournament";
            if (dgvGiaiDau.Columns["TuaGame"] is DataGridViewColumn col3) col3.HeaderText = "Game";
            if (dgvGiaiDau.Columns["TheThuc"] is DataGridViewColumn col4) col4.HeaderText = "Format";
            if (dgvGiaiDau.Columns["TienThuong"] is DataGridViewColumn col5)
            {
                col5.HeaderText = "Prize Pool";
                col5.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            if (dgvGiaiDau.Columns["TrangThai"] is DataGridViewColumn col6) col6.HeaderText = "Status";
            if (dgvGiaiDau.Columns["NgayKhoiTranh"] is DataGridViewColumn col7) col7.HeaderText = "Start Date";
        }

        private void LoadMatchesForSelectedTournament(int tournamentId)
        {
            _selectedMatch = null;
            ClearMatchInputs();
            _matchList.Clear();
            dgvTranDau.DataSource = null;
            try
            {
                _matchList = _dbTournament.GetMatchesByTournament(tournamentId);
                var stationNameById = ReadStationCheckItems()
                    .GroupBy(s => s.StationId)
                    .ToDictionary(g => g.Key, g => g.First().StationName);

                var displayMatches = _matchList.Select(m => new
                {
                    MaTran = m.MatchId,
                    VongDau = $"Round {m.RoundNumber}",
                    Doi1 = m.Team1Name,
                    Doi2 = m.Team2Name,
                    DoiThang = m.WinnerTeamName ?? "-- TBD --",
                    TiSo = m.Score ?? "0 - 0",
                    MayThiDau = DBTournament.FormatAssignedStationsForDisplay(m.AssignedStationIds, stationNameById),
                    TrangThai = m.Status
                }).ToList();

                dgvTranDau.DataSource = displayMatches;

                if (dgvTranDau.Columns["MaTran"] is DataGridViewColumn mCol1) mCol1.HeaderText = "ID";
                if (dgvTranDau.Columns["VongDau"] is DataGridViewColumn mCol2) mCol2.HeaderText = "Round";
                if (dgvTranDau.Columns["Doi1"] is DataGridViewColumn mCol3) mCol3.HeaderText = "Team 1";
                if (dgvTranDau.Columns["Doi2"] is DataGridViewColumn mCol4) mCol4.HeaderText = "Team 2";
                if (dgvTranDau.Columns["DoiThang"] is DataGridViewColumn mCol5) mCol5.HeaderText = "Winner";
                if (dgvTranDau.Columns["TiSo"] is DataGridViewColumn mCol6) mCol6.HeaderText = "Score";
                if (dgvTranDau.Columns["MayThiDau"] is DataGridViewColumn mCol7) mCol7.HeaderText = "Assigned PCs";
                if (dgvTranDau.Columns["TrangThai"] is DataGridViewColumn mCol8) mCol8.HeaderText = "Status";

                DgvTranDau_SelectionChanged(dgvTranDau, EventArgs.Empty);
                UpdateStatistics();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load matches: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ClearMatchInputs()
        {
            txtRoundNumber.Text = "1";
            txtTeam1.Clear();
            txtTeam2.Clear();
            txtScore.Text = "0 - 0";
            cboWinnerTeam.Items.Clear();
            cboWinnerTeam.Items.Add("-- None --");
            cboWinnerTeam.SelectedIndex = 0;
            cboMatchStatus.SelectedIndex = 0;
        }

        private List<StationCheckItem> ReadStationCheckItems()
        {
            var dbStation = new DBStation();
            var stationZonesById = dbStation.GetAll().ToDictionary(s => s.StationId, s => s.ZoneId);

            using DataTable stations = _dbTournament.GetStations();
            if (stations.Rows.Count > 0)
            {
                bool hasZoneCol = stations.Columns.Contains("ZoneId");
                return stations.AsEnumerable().Select(row =>
                {
                    int stId = row.Field<int>("StationId");
                    int zoneId = hasZoneCol && row["ZoneId"] != DBNull.Value
                        ? Convert.ToInt32(row["ZoneId"])
                        : (stationZonesById.TryGetValue(stId, out int mappedZone) ? mappedZone : 0);

                    return new StationCheckItem
                    {
                        StationId = stId,
                        ZoneId = zoneId,
                        StationName = row.Field<string>("StationName") ?? string.Empty,
                        Status = row.Field<string>("Status") ?? string.Empty,
                        IsOccupied = row.Field<bool>("IsOccupied")
                    };
                }).ToList();
            }

            return dbStation.GetAll().Select(station => new StationCheckItem
            {
                StationId = station.StationId,
                ZoneId = station.ZoneId,
                StationName = station.StationName,
                Status = station.Status,
                IsOccupied = string.Equals(station.Status, "InUse", StringComparison.OrdinalIgnoreCase)
            }).ToList();
        }

        private void RebuildLockModeOptions(IReadOnlyCollection<StationCheckItem> stations)
        {
            int previousIndex = cboCheDoKhoaMay.SelectedIndex;
            var zones = new DBStation().GetAllZones();

            _updatingModeCombo = true;
            try
            {
                cboCheDoKhoaMay.Items.Clear();
                cboCheDoKhoaMay.Items.Add(new LockModeOption { Label = "5 PCs (1 Team)", ZoneId = null, TargetCount = 5 });
                cboCheDoKhoaMay.Items.Add(new LockModeOption { Label = "10 PCs (5v5 Match)", ZoneId = null, TargetCount = 10 });

                foreach (var zone in zones)
                {
                    int zoneStationCount = stations.Count(s => s.ZoneId == zone.ZoneId);
                    cboCheDoKhoaMay.Items.Add(new LockModeOption
                    {
                        Label = $"Full Zone {zone.ZoneName} ({zoneStationCount} PCs)",
                        ZoneId = zone.ZoneId,
                        TargetCount = zoneStationCount > 0 ? zoneStationCount : 1
                    });
                }

                if (previousIndex >= 0 && previousIndex < cboCheDoKhoaMay.Items.Count)
                    cboCheDoKhoaMay.SelectedIndex = previousIndex;
                else if (cboCheDoKhoaMay.Items.Count > 0)
                    cboCheDoKhoaMay.SelectedIndex = 0;
            }
            finally
            {
                _updatingModeCombo = false;
            }
        }

        private void LoadStationsChecklist()
        {
            var checkedIds = clbDanMay.CheckedItems.Cast<StationCheckItem>().Select(item => item.StationId).ToHashSet();
            var stations = ReadStationCheckItems();
            SyncStationsIntoManager(stations);
            RebuildLockModeOptions(stations);
            _updatingChecklistProgrammatically = true;
            clbDanMay.BeginUpdate();
            try
            {
                clbDanMay.Items.Clear();
                foreach (var station in stations)
                    clbDanMay.Items.Add(station, checkedIds.Contains(station.StationId));
            }
            finally
            {
                clbDanMay.EndUpdate();
                _updatingChecklistProgrammatically = false;
            }
            UpdateSelectedStationCounter();
        }

        private void SyncStationsIntoManager(IReadOnlyCollection<StationCheckItem> stations)
        {
            var dbStation = new DBStation();
            var zones = dbStation.GetAllZones();
            var models = stations.Select(s => new ComputerStation
            {
                StationId = s.StationId,
                ZoneId = s.ZoneId,
                StationName = s.StationName,
                Status = s.IsOccupied ? "InUse" : s.Status
            }).ToList();

            EnsureStationManager().SyncFromStations(models, zones);
        }

        private int? ResolveSelectedZoneId()
        {
            return cboCheDoKhoaMay.SelectedItem is LockModeOption opt ? opt.ZoneId : null;
        }

        private int ResolveTargetStationCount()
        {
            if (cboCheDoKhoaMay.SelectedItem is LockModeOption opt)
                return opt.TargetCount;

            return cboCheDoKhoaMay.SelectedIndex == 1 ? 10 : 5;
        }

        private void CboCheDoKhoaMay_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_updatingModeCombo) return;

            int? selectedZoneId = ResolveSelectedZoneId();
            if (selectedZoneId.HasValue)
            {
                _updatingChecklistProgrammatically = true;
                clbDanMay.BeginUpdate();
                try
                {
                    for (int i = 0; i < clbDanMay.Items.Count; i++)
                    {
                        if (clbDanMay.Items[i] is StationCheckItem item)
                        {
                            clbDanMay.SetItemChecked(i, item.ZoneId == selectedZoneId.Value);
                        }
                    }
                }
                finally
                {
                    clbDanMay.EndUpdate();
                    _updatingChecklistProgrammatically = false;
                }
            }

            UpdateSelectedStationCounter();
        }

        private void ClbDanMay_ItemCheck(object? sender, ItemCheckEventArgs e)
        {
            if (_updatingChecklistProgrammatically) return;
            // ItemCheck runs before CheckedItems reflects the click.
            var selected = clbDanMay.CheckedItems.Cast<StationCheckItem>().ToList();
            var changed = (StationCheckItem)clbDanMay.Items[e.Index];
            selected.Remove(changed);
            if (e.NewValue == CheckState.Checked) selected.Add(changed);
            SetSelectedStationCounter(selected);
        }

        private void UpdateSelectedStationCounter() =>
            SetSelectedStationCounter(clbDanMay.CheckedItems.Cast<StationCheckItem>().ToList());

        private void SetSelectedStationCounter(IReadOnlyCollection<StationCheckItem> selected)
        {
            int target = ResolveTargetStationCount();
            int readyCount = selected.Count(item => item.CanLock);
            lblSoMayDaChon.Text = $"Selected: {selected.Count}/{target} PCs (Ready to lock: {readyCount}/{target})";
            lblSoMayDaChon.ForeColor = selected.Count == target && readyCount == target
                ? Color.Green : UiThemeHelper.TextSecondary;
        }

        private void UpdateStatistics()
        {
            // LINQ Count
            int totalTourneys = _tournamentList.Count;
            int ongoingTourneys = _tournamentList.Count(t => t.Status.Equals("Ongoing", StringComparison.OrdinalIgnoreCase));
            int totalMatches = _matchList.Count;

            lblTongSoGiai.Text = $"Total Tournaments: {totalTourneys}";
            lblGiaiDangDienRa.Text = $"Ongoing: {ongoingTourneys}";
            lblSoTranDau.Text = $"Total Matches: {totalMatches}";
        }

        private void DgvGiaiDau_SelectionChanged(object? sender, EventArgs e)
        {
            if (_loadingTournaments) return;
            if (dgvGiaiDau.CurrentRow != null && dgvGiaiDau.CurrentRow.DataBoundItem != null)
            {
                int tournamentId = Convert.ToInt32(dgvGiaiDau.CurrentRow.Cells["MaGiai"].Value);
                _selectedTournament = _tournamentList.FirstOrDefault(t => t.TournamentId == tournamentId);
                if (_selectedTournament != null)
                {
                    txtTournamentId.Text = _selectedTournament.TournamentId.ToString();
                    txtTenGiai.Text = _selectedTournament.Title;
                    txtGameTitle.Text = _selectedTournament.GameTitle;
                    cboFormatType.SelectedItem = _selectedTournament.FormatType;
                    txtPrizePool.Text = _selectedTournament.PrizePool.ToString("F0");
                    dtpStartDate.Value = _selectedTournament.StartDate;
                    cboTournamentStatus.SelectedItem = _selectedTournament.Status;

                    LoadMatchesForSelectedTournament(_selectedTournament.TournamentId);
                }
            }
        }

        private void DgvTranDau_SelectionChanged(object? sender, EventArgs e)
        {
            _selectedMatch = null;
            if (dgvTranDau.CurrentRow != null && dgvTranDau.CurrentRow.DataBoundItem != null)
            {
                int matchId = Convert.ToInt32(dgvTranDau.CurrentRow.Cells["MaTran"].Value);
                _selectedMatch = _matchList.FirstOrDefault(m => m.MatchId == matchId && m.TournamentId == _selectedTournament?.TournamentId);
                if (_selectedMatch != null)
                {
                    txtRoundNumber.Text = _selectedMatch.RoundNumber.ToString();
                    txtTeam1.Text = _selectedMatch.Team1Name;
                    txtTeam2.Text = _selectedMatch.Team2Name;
                    txtScore.Text = _selectedMatch.Score ?? "0 - 0";
                    cboMatchStatus.SelectedItem = _selectedMatch.Status;

                    cboWinnerTeam.Items.Clear();
                    cboWinnerTeam.Items.Add("-- None --");
                    if (!string.IsNullOrWhiteSpace(_selectedMatch.Team1Name)) cboWinnerTeam.Items.Add(_selectedMatch.Team1Name);
                    if (!string.IsNullOrWhiteSpace(_selectedMatch.Team2Name)) cboWinnerTeam.Items.Add(_selectedMatch.Team2Name);

                    if (!string.IsNullOrEmpty(_selectedMatch.WinnerTeamName))
                    {
                        cboWinnerTeam.SelectedItem = _selectedMatch.WinnerTeamName;
                    }
                    else
                    {
                        cboWinnerTeam.SelectedIndex = 0;
                    }
                }
            }
            if (_selectedMatch == null) ClearMatchInputs();
        }

        private void BtnTaoGiai_Click(object? sender, EventArgs e)
        {
            try
            {
                if (!decimal.TryParse(txtPrizePool.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out decimal prizePool) &&
                    !decimal.TryParse(txtPrizePool.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out prizePool))
                {
                    MessageBox.Show("Invalid prize pool amount. Please enter a valid number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                DBTournament.ValidateTournament(txtTenGiai.Text, prizePool, dtpStartDate.Value);
                DBTournament.ValidateText(txtGameTitle.Text, 100, "Game Title");

                var newTourney = new Tournament
                {
                    Title = txtTenGiai.Text.Trim(),
                    GameTitle = txtGameTitle.Text.Trim(),
                    FormatType = cboFormatType.SelectedItem?.ToString() ?? "SingleElimination",
                    PrizePool = prizePool,
                    Status = cboTournamentStatus.SelectedItem?.ToString() ?? "Upcoming",
                    StartDate = dtpStartDate.Value
                };

                if (_dbTournament.Add(newTourney))
                {
                    if (string.Equals(newTourney.Status, "Upcoming", StringComparison.OrdinalIgnoreCase))
                    {
                        TournamentCommunityHub.BroadcastPromotion(newTourney);
                    }
                    MessageBox.Show($"Tournament '{newTourney.Title}' created successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnTournamentEvent?.Invoke($"Created new tournament: {newTourney.Title}");
                    LoadTournaments();
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to create tournament: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnCapNhatGiai_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(txtTournamentId.Text))
            {
                MessageBox.Show("Please select a tournament to update.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                int id = Convert.ToInt32(txtTournamentId.Text);
                if (!decimal.TryParse(txtPrizePool.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out decimal prizePool) &&
                    !decimal.TryParse(txtPrizePool.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out prizePool))
                {
                    MessageBox.Show("Invalid prize pool amount. Please enter a valid number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string status = cboTournamentStatus.SelectedItem?.ToString() ?? "Upcoming";
                if (dtpStartDate.Value.Date < DateTime.Today && (status != "Ongoing" && status != "Finished"))
                {
                    throw new ArgumentException("Start date must be today or later.", nameof(dtpStartDate));
                }

                if (dtpStartDate.Value.Date < DateTime.Today && (status == "Ongoing" || status == "Finished"))
                {
                    DBTournament.ValidateText(txtTenGiai.Text, 150, "Tournament Title");
                    if (prizePool <= 0 || prizePool > DBTournament.MaximumPrizePool)
                        throw new ArgumentException("Prize pool must be greater than 0 and not exceed 9,999,999,999,999,999.99.", nameof(prizePool));
                    if (decimal.Round(prizePool, 2) != prizePool)
                        throw new ArgumentException("Prize pool can have at most 2 decimal places.", nameof(prizePool));
                }
                else
                {
                    DBTournament.ValidateTournament(txtTenGiai.Text, prizePool, dtpStartDate.Value);
                }
                DBTournament.ValidateText(txtGameTitle.Text, 100, "Game Title");

                var tourney = new Tournament
                {
                    TournamentId = id,
                    Title = txtTenGiai.Text.Trim(),
                    GameTitle = txtGameTitle.Text.Trim(),
                    FormatType = cboFormatType.SelectedItem?.ToString() ?? "SingleElimination",
                    PrizePool = prizePool,
                    Status = status,
                    StartDate = dtpStartDate.Value
                };

                if (_dbTournament.Update(tourney))
                {
                    MessageBox.Show($"Tournament '{tourney.Title}' updated successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadTournaments();
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to update tournament: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnXoaGiai_Click(object? sender, EventArgs e)
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                MessageBox.Show(
                    this,
                    "Only Administrators can delete tournaments from the system.",
                    "Permission Denied",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrEmpty(txtTournamentId.Text)) return;
            int id = Convert.ToInt32(txtTournamentId.Text);

            var confirm = MessageBox.Show($"Are you sure you want to delete tournament '{txtTenGiai.Text}' and all its matches?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm == DialogResult.Yes)
            {
                if (_dbTournament.Delete(id))
                {
                    MessageBox.Show("Tournament deleted successfully.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadTournaments();
                }
            }
        }

        private void BtnThemTranDau_Click(object? sender, EventArgs e)
        {
            if (_selectedTournament == null)
            {
                MessageBox.Show("Please select a tournament from the list above before adding a match.", "No Tournament Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedTournament.Status == "Finished")
            {
                MessageBox.Show("This tournament has finished; matches and station locks can no longer be modified.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (!int.TryParse(txtRoundNumber.Text.Trim(), out int round) || round <= 0)
                {
                    throw new ArgumentException("Round number must be greater than 0.", nameof(round));
                }

                DBTournament.ValidateMatch(txtTeam1.Text, txtTeam2.Text, round);

                var newMatch = new TournamentMatch
                {
                    TournamentId = _selectedTournament.TournamentId,
                    RoundNumber = round,
                    Team1Name = txtTeam1.Text.Trim(),
                    Team2Name = txtTeam2.Text.Trim(),
                    Score = "0 - 0",
                    AssignedStationIds = null,
                    Status = "Pending"
                };

                if (_dbTournament.AddMatch(newMatch))
                {
                    MessageBox.Show($"Match '{newMatch.Team1Name}' vs '{newMatch.Team2Name}' added successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadMatchesForSelectedTournament(_selectedTournament.TournamentId);
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to add match: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnCapNhatKetQua_Click(object? sender, EventArgs e)
        {
            if (_selectedMatch == null || _selectedTournament == null)
            {
                MessageBox.Show("Please select a match from the table below.", "No Match Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedTournament.Status == "Finished")
            {
                MessageBox.Show("This tournament has finished; matches and station locks can no longer be modified.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedMatch.Status == "Finished")
            {
                MessageBox.Show("This match is already finished with a recorded result. Please refresh the list.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string scoreText = txtScore.Text.Trim();
                string winner = cboWinnerTeam.SelectedItem?.ToString() ?? "";
                string winnerName = (winner == "-- None --") ? "" : winner;
                string status = cboMatchStatus.SelectedItem?.ToString() ?? "Pending";

                if (status == "Finished" || !string.IsNullOrEmpty(winnerName))
                {
                    if (!DBTournament.TryParseScore(scoreText, out int s1, out int s2))
                    {
                        throw new ArgumentException("Invalid score format. Please enter as 'Team1 - Team2' (e.g. 2-1).");
                    }

                    DBTournament.ValidateMatchScore(_selectedMatch.Team1Name, _selectedMatch.Team2Name, s1, s2, winnerName);
                    _selectedMatch.Score = DBTournament.FormatScore(s1, s2);
                    _selectedMatch.WinnerTeamName = (s1 > s2 ? _selectedMatch.Team1Name : _selectedMatch.Team2Name).Trim();
                    _selectedMatch.Status = "Finished";
                }
                else
                {
                    if (DBTournament.TryParseScore(scoreText, out int s1, out int s2))
                    {
                        if (s1 < 0 || s2 < 0)
                            throw new ArgumentException("Score cannot be negative.");
                        if (DBTournament.FormatScore(s1, s2).Length > 20)
                            throw new ArgumentException("Score exceeds the maximum allowed length (20 characters).");
                        _selectedMatch.Score = DBTournament.FormatScore(s1, s2);
                    }
                    else
                    {
                        _selectedMatch.Score = scoreText;
                    }
                    _selectedMatch.WinnerTeamName = null;
                    _selectedMatch.Status = status;
                }

                if (_dbTournament.UpdateMatch(_selectedMatch))
                {
                    MessageBox.Show("Match result updated successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadMatchesForSelectedTournament(_selectedTournament.TournamentId);
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to update match: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnKhoaMayGiaiDau_Click(object? sender, EventArgs e)
        {
            if (_selectedTournament == null)
            {
                MessageBox.Show("Please select a tournament before locking stations.", "No Tournament Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedTournament.Status == "Finished")
            {
                MessageBox.Show("This tournament has finished; matches and station locks can no longer be modified.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedMatch == null || _selectedMatch.TournamentId != _selectedTournament.TournamentId)
            {
                MessageBox.Show("Please select a match below to assign and lock stations.", "No Match Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var checkedItems = clbDanMay.CheckedItems.Cast<StationCheckItem>().ToList();
                int? selectedZoneId = ResolveSelectedZoneId();
                int expectedCount = ResolveTargetStationCount();

                if (checkedItems.Count == 0)
                    throw new ArgumentException("Please select at least one station to lock.");

                if (!selectedZoneId.HasValue && checkedItems.Count != expectedCount)
                    throw new ArgumentException($"Current lock mode requires selecting EXACTLY {expectedCount} PCs (currently selected: {checkedItems.Count}).");

                var unavailable = checkedItems.Where(item => !item.CanLock).ToList();
                if (unavailable.Count > 0)
                    throw new InvalidOperationException($"Stations not ready: {string.Join(", ", unavailable)}. Please select Available, unoccupied PCs.");

                int tournamentId = _selectedTournament.TournamentId;
                string matchLabel = $"Round {_selectedMatch.RoundNumber}: {_selectedMatch.Team1Name} vs {_selectedMatch.Team2Name}";
                string adminName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                var freshStations = ReadStationCheckItems();
                SyncStationsIntoManager(freshStations);

                var reservation = EnsureStationManager().ActivateSelectedStations(
                    checkedItems.Select(item => item.StationName),
                    matchLabel,
                    tournamentId,
                    _selectedTournament.Title,
                    adminName,
                    syncDatabase: true,
                    matchId: _selectedMatch.MatchId);

                string stationSummary = string.Join(", ", reservation.StationNames);
                MessageBox.Show(
                    $"TournamentMode ACTIVATED and locked {reservation.StationNames.Count} match PCs:\n{stationSummary}",
                    "Lock Match Stations",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                LoadTournaments(tournamentId);
                LoadStationsChecklist();
                OnTournamentEvent?.Invoke($"Locked match stations ({reservation.StationNames.Count} PCs): {stationSummary}");
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to lock match stations: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnMoKhoaMay_Click(object? sender, EventArgs e)
        {
            try
            {
                int[] stationIds = GetLockedStationIds();
                if (stationIds.Length == 0)
                    throw new InvalidOperationException("No selected stations are in 'TournamentLocked' status to release.");

                if (EnsureStationManager().ReleaseStationIds(stationIds, syncDatabase: true))
                {
                    MessageBox.Show($"Successfully released {stationIds.Length} station(s) back to 'Available' for regular customers.", "Release Stations", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadStationsChecklist();
                    OnTournamentEvent?.Invoke($"Released {stationIds.Length} tournament station(s) to Available.");
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to release stations: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private int[] GetLockedStationIds()
        {
            // Re-read statuses so stale checklist entries cannot release a customer's machine.
            var stations = ReadStationCheckItems();
            IEnumerable<StationCheckItem> selected;
            if (clbDanMay.CheckedItems.Count > 0)
            {
                var checkedIds = clbDanMay.CheckedItems.Cast<StationCheckItem>().Select(item => item.StationId).ToHashSet();
                selected = stations.Where(item => checkedIds.Contains(item.StationId));
            }
            else
            {
                if (_selectedMatch == null || _selectedMatch.TournamentId != _selectedTournament?.TournamentId)
                    return Array.Empty<int>();

                var assignments = (_selectedMatch.AssignedStationIds ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var assignedIds = assignments.Where(value => int.TryParse(value, out _))
                    .Select(value => int.Parse(value, CultureInfo.InvariantCulture)).ToHashSet();
                var assignedNames = assignments.ToHashSet(StringComparer.OrdinalIgnoreCase);
                selected = stations.Where(item => assignedIds.Contains(item.StationId) || assignedNames.Contains(item.StationName));
            }

            return selected.Where(item => !item.IsOccupied && string.Equals(item.Status, "TournamentLocked", StringComparison.OrdinalIgnoreCase))
                .Select(item => item.StationId).Distinct().ToArray();
        }

        private void BtnTaoVongSau_Click(object? sender, EventArgs e)
        {
            if (_selectedTournament == null)
            {
                MessageBox.Show("Please select a tournament before generating the next round.", "No Tournament Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                int tournamentId = _selectedTournament.TournamentId;
                var result = _dbTournament.AutoAdvanceRound(tournamentId);
                string message;
                if (result.IsTournamentFinished)
                {
                    message = $"CONGRATULATIONS! '{result.ChampionTeamName}' won the tournament (Round {result.CompletedRound})!\nTournament status has been set to 'Finished'.";
                }
                else
                {
                    int pairCount = result.CreatedMatches.Count(match => match.Status == "Pending");
                    message = $"Created {pairCount} match(es) for Round {result.NextRound}.";
                    if (!string.IsNullOrWhiteSpace(result.ByeTeamName))
                        message += $"\nTeam '{result.ByeTeamName}' received a BYE and automatically advances.";
                }

                MessageBox.Show(message, "Generate Next Round", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadTournaments(tournamentId);
                OnTournamentEvent?.Invoke(result.IsTournamentFinished
                    ? $"Tournament finished. Champion: {result.ChampionTeamName}"
                    : $"Generated Round {result.NextRound} matches for tournament.");
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to generate next round: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
