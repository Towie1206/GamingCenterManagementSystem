using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Exceptions;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormStation : Form
    {
        private readonly DBStation _dbStation = new();
        private readonly ToolTip _stationToolTip = new();
        private List<ComputerStation> _stationList = new();
        private List<StationZone> _zoneList = new();
        private readonly HappyHourPricingEngine _pricingEngine = new();
        private readonly TextBox _txtSearchStation = new();
        private readonly CheckBox _chkDemoHappyHour = new();
        private readonly Label _lblHappyHourStatus = new();

        private static readonly Regex Ipv4Regex = new(
            @"^((25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)\.){3}(25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)$",
            RegexOptions.Compiled);

        // Delegate / Action notification (được Form1 lắng nghe tự động cập nhật Dashboard)
        public Action<string>? OnStationNotification;

        public FormStation()
        {
            InitializeComponent();
            UiThemeHelper.StyleSecondaryForm(this);
            SetupEvents();
            UiThemeHelper.DisableMnemonics(this);
            LoadData();
        }

        private bool EnsureStaffOrAdminAccess(string actionName)
        {
            if (!CurrentUserSession.IsLoggedIn || CurrentUserSession.CanManageOperations)
                return true;

            MessageBox.Show(
                this,
                $"Member accounts do not have permission to access '{actionName}'.",
                "Access Denied",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        private bool EnsureAdminForInfrastructureSetup(string actionName)
        {
            if (!CurrentUserSession.IsLoggedIn || CurrentUserSession.IsAdmin)
                return true;

            MessageBox.Show(
                this,
                $"Only Administrators can perform '{actionName}'. Cashiers can only view stations, transfer sessions, toggle maintenance, and audit gear.",
                "Permission Restricted",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        private void ApplyRoleRestrictions()
        {
            bool canConfigureHardware = !CurrentUserSession.IsLoggedIn || CurrentUserSession.IsAdmin;
            btnThemMay.Enabled = canConfigureHardware;
            btnSuaMay.Enabled = canConfigureHardware;
            btnXoaMay.Enabled = canConfigureHardware;
            btnThemZone.Enabled = canConfigureHardware;
            btnSuaZone.Enabled = canConfigureHardware;
            btnXoaZone.Enabled = canConfigureHardware;
            if (Controls.Find("btnThemHangLoat", true).FirstOrDefault() is Button btnBatch)
                btnBatch.Enabled = canConfigureHardware;
        }

        private void SetupEvents()
        {
            Load += (s, e) =>
            {
                if (!EnsureStaffOrAdminAccess("Station & Zone Management"))
                {
                    Close();
                    return;
                }
                ApplyRoleRestrictions();
                LoadData();
            };

            // Sự kiện quản lý Máy trạm
            btnThemMay.Click += BtnThemMay_Click;
            btnSuaMay.Click += BtnSuaMay_Click;
            btnXoaMay.Click += BtnXoaMay_Click;
            btnBaoTri.Click += BtnBaoTri_Click;
            btnMoMay.Click += BtnMoMay_Click;
            btnLamMoi.Click += BtnLamMoi_Click;
            btnApDungLoc.Click += (s, e) => ApplyFilter();
            dgvMayTram.SelectionChanged += DgvMayTram_SelectionChanged;

            // Sự kiện Chuyển máy
            btnChuyenMay.Click += BtnChuyenMay_Click;

            // Sự kiện quản lý Khu vực
            btnThemZone.Click += BtnThemZone_Click;
            btnSuaZone.Click += BtnSuaZone_Click;
            btnXoaZone.Click += BtnXoaZone_Click;
            btnLamMoiZone.Click += BtnLamMoiZone_Click;
            dgvKhuVuc.SelectionChanged += DgvKhuVuc_SelectionChanged;

            // Cấu hình ToolTip hướng dẫn thao tác người dùng
            _stationToolTip.SetToolTip(btnThemMay, "Add a new station to the system");
            _stationToolTip.SetToolTip(btnSuaMay, "Update the selected station's details");
            _stationToolTip.SetToolTip(btnXoaMay, "Delete the selected station (only when not in use)");
            _stationToolTip.SetToolTip(btnBaoTri, "Set the selected station to maintenance mode");
            _stationToolTip.SetToolTip(btnMoMay, "Restore a maintenance station to Available status");
            _stationToolTip.SetToolTip(btnLamMoi, "Refresh the station list");
            _stationToolTip.SetToolTip(btnApDungLoc, "Filter stations by selected zone and status");
            _stationToolTip.SetToolTip(btnChuyenMay, "Transfer an active session to an available station");
            _stationToolTip.SetToolTip(btnThemZone, "Add a new zone with hourly pricing");
            _stationToolTip.SetToolTip(btnSuaZone, "Update the selected zone's name, hourly rate, or description");
            _stationToolTip.SetToolTip(btnXoaZone, "Delete the selected zone if no stations belong to it");
            _stationToolTip.SetToolTip(btnLamMoiZone, "Refresh the zone list");

            // Nút thêm nhanh hàng loạt máy trạm theo dàn vào SQL Server (dành cho chủ quán mở dàn / setup mới)
            int batchX = btnBaoTri.Left;
            int batchWidth = btnLamMoi.Right - btnBaoTri.Left;
            int batchY = Math.Max(btnBaoTri.Bottom, btnLamMoi.Bottom) + 12;

            var btnThemHangLoat = new Button
            {
                Name = "btnThemHangLoat",
                Text = "Batch Add Stations",
                Location = new Point(batchX, batchY),
                Size = new Size(batchWidth, 42),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
            };
            UiThemeHelper.StylePrimaryButton(btnThemHangLoat);
            btnThemHangLoat.Click += BtnThemHangLoat_Click;
            grpThongTinMay.Controls.Add(btnThemHangLoat);
            _stationToolTip.SetToolTip(btnThemHangLoat, "Quickly add multiple sequential stations (auto-numbered with IPv4) to a zone in SQL Server");

            var lblBatchHint = new Label
            {
                Name = "lblBatchHint",
                Text = "Tip: Create zones & rates in the 'Zones & Pricing' tab, then use the button above to batch-add stations.",
                Location = new Point(batchX, btnThemHangLoat.Bottom + 6),
                Size = new Size(batchWidth, 42),
                Font = new Font("Segoe UI", 8.25F, FontStyle.Regular),
                ForeColor = UiThemeHelper.TextSecondary
            };
            grpThongTinMay.Controls.Add(lblBatchHint);

            // Bổ sung cụm nút Quét Ping Mạng & Bảo Trì Gear / Happy Hours trên thanh Header
            var btnBaoTriGear = new Button
            {
                Name = "btnBaoTriGear",
                Text = "Gear Audit & Happy Hour",
                Size = new Size(210, 34),
                Location = new Point(pnlHeader.Width - 226, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.FromArgb(234, 88, 12),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnBaoTriGear.FlatAppearance.BorderSize = 0;
            btnBaoTriGear.Click += (s, e) =>
            {
                using var dlg = new FormStationMaintenance(_dbStation);
                dlg.ShowDialog(this);
                LoadData();
            };
            pnlHeader.Controls.Add(btnBaoTriGear);
            _stationToolTip.SetToolTip(btnBaoTriGear, "Open peripheral gear audit log & Happy Hour pricing status");

            if (Controls.Find("btnQuetPing", true).FirstOrDefault() is not Button btnPing)
            {
                btnPing = new Button
                {
                    Name = "btnQuetPing",
                    Text = "Network Ping Scan",
                    Size = new Size(155, 34),
                    Location = new Point(pnlHeader.Width - 392, 26),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right,
                    BackColor = Color.FromArgb(14, 165, 233),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnPing.FlatAppearance.BorderSize = 0;
                pnlHeader.Controls.Add(btnPing);
            }
            btnPing.Click += (s, e) =>
            {
                using var dlg = new FormStationNetworkScanDialog(_dbStation);
                dlg.ShowDialog(this);
            };
            _stationToolTip.SetToolTip(btnPing, "Check ping latency and network health across all stations");

            // ĐỢT 5: Thanh tìm kiếm nhanh Tên/IP & Demo Happy Hours (23:30) ngay trên lưới máy trạm
            if (dgvMayTram.Parent is Control gridParent)
            {
                var pnlQuickBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 40,
                    BackColor = Color.FromArgb(241, 245, 249),
                    Padding = new Padding(8, 6, 8, 6)
                };

                var lblSearch = new Label
                {
                    Text = "Name / IP:",
                    AutoSize = true,
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(30, 41, 59),
                    Location = new Point(8, 10)
                };

                _txtSearchStation.Font = new Font("Segoe UI", 9F);
                _txtSearchStation.PlaceholderText = "e.g., PC-01 or 192.168.1.101...";
                _txtSearchStation.Location = new Point(90, 7);
                _txtSearchStation.Width = 220;
                _txtSearchStation.TextChanged += (s, e) => ApplyFilter();

                var profile = CenterProfileService.Current;
                _chkDemoHappyHour.Text = $"Demo Happy Hours ({profile.HappyHourStartHour:D2}:30 -{profile.HappyHourDiscountPercent:0.##}%)";
                _chkDemoHappyHour.AutoSize = true;
                _chkDemoHappyHour.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                _chkDemoHappyHour.ForeColor = Color.FromArgb(234, 88, 12);
                _chkDemoHappyHour.Location = new Point(328, 10);
                _chkDemoHappyHour.CheckedChanged += (s, e) => ApplyFilter();

                _lblHappyHourStatus.AutoSize = true;
                _lblHappyHourStatus.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);
                _lblHappyHourStatus.ForeColor = Color.FromArgb(2, 132, 199);
                _lblHappyHourStatus.Location = new Point(565, 11);

                pnlQuickBar.Controls.AddRange(new Control[]
                {
                    lblSearch, _txtSearchStation, _chkDemoHappyHour, _lblHappyHourStatus
                });

                gridParent.Controls.Add(pnlQuickBar);
                pnlQuickBar.SendToBack();
                dgvMayTram.BringToFront();
            }

        }

        private void LoadData()
        {
            try
            {
                _zoneList = _dbStation.GetAllZones();
                _stationList = _dbStation.GetAll();

                // Nạp ComboBox Khu vực (set DisplayMember/ValueMember TRƯỚC DataSource)
                cboKhuVuc.DisplayMember = "ZoneName";
                cboKhuVuc.ValueMember = "ZoneId";
                cboKhuVuc.DataSource = _zoneList.ToList();

                // Nạp ComboBox Lọc Khu vực
                var filterZones = new List<string> { "All zones" };
                filterZones.AddRange(_zoneList.Select(z => z.ZoneName));
                cboLocKhuVuc.DataSource = filterZones;

                // Nạp ComboBox Lọc Trạng thái
                cboLocTrangThai.DataSource = new List<string>
                {
                    "All statuses",
                    "Available",
                    "In Use",
                    "Maintenance",
                    "Tournament Locked"
                };

                BindGrid(_stationList);
                BindZoneGrid();
                BindTransferTargets();
                UpdateStatistics();

                if (dgvMayTram.Rows.Count == 0)
                {
                    ResetStationInputs();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading station data: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BindGrid(List<ComputerStation> stations)
        {
            var profile = CenterProfileService.Current;
            DateTime checkTime = _chkDemoHappyHour.Checked
                ? new DateTime(2026, 11, 23, Math.Clamp(profile.HappyHourStartHour, 0, 23), 30, 0)
                : DateTime.Now;

            bool isHappyActive = HappyHourPricingEngine.IsHappyHour(checkTime, profile);
            _lblHappyHourStatus.Text = isHappyActive
                ? $"Happy Hours active (-{profile.HappyHourDiscountPercent:0.##}%)"
                : (profile.HappyHourEnabled
                    ? $"Standard rate ({profile.HappyHourStartHour:D2}h–{profile.HappyHourEndHour:D2}h)"
                    : "Standard rate (Happy Hours off)");

            var displayData = (from s in stations
                               join z in _zoneList on s.ZoneId equals z.ZoneId into zoneGroup
                               from zg in zoneGroup.DefaultIfEmpty()
                               let quote = zg != null ? _pricingEngine.EvaluateZoneQuote(zg, checkTime, profile) : null
                               select new
                               {
                                   MaMay = s.StationId,
                                   TenMay = s.StationName,
                                   KhuVuc = zg?.ZoneName ?? $"Zone {s.ZoneId}",
                                   GiaMoiGio = quote != null
                                       ? (quote.IsHappyHourActive ? $"{quote.AppliedPricePerHour:N0} VND (-{quote.DiscountPercent:0.##}%)" : $"{quote.AppliedPricePerHour:N0} VND")
                                       : "N/A",
                                   DiaChiIP = s.IpAddress,
                                   TrangThai = s.Status
                               }).ToList();

            dgvMayTram.DataSource = displayData;

            if (dgvMayTram.Columns["MaMay"] is DataGridViewColumn col1) col1.HeaderText = "ID";
            if (dgvMayTram.Columns["TenMay"] is DataGridViewColumn col2) col2.HeaderText = "Station Name";
            if (dgvMayTram.Columns["KhuVuc"] is DataGridViewColumn col3) col3.HeaderText = "Zone";
            if (dgvMayTram.Columns["GiaMoiGio"] is DataGridViewColumn col4) col4.HeaderText = isHappyActive ? "Happy Hour Rate" : "Rate / Hour";
            if (dgvMayTram.Columns["DiaChiIP"] is DataGridViewColumn col5) col5.HeaderText = "IP Address";
            if (dgvMayTram.Columns["TrangThai"] is DataGridViewColumn col6) col6.HeaderText = "Status";

            foreach (DataGridViewRow row in dgvMayTram.Rows)
            {
                string status = row.Cells["TrangThai"]?.Value?.ToString() ?? string.Empty;
                if (status.Equals("Available", StringComparison.OrdinalIgnoreCase))
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(240, 253, 244);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(22, 101, 52);
                }
                else if (status.Equals("InUse", StringComparison.OrdinalIgnoreCase))
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(239, 246, 255);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(30, 64, 175);
                }
                else if (status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase))
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(255, 247, 237);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(154, 52, 18);
                }
                else if (status.Equals("TournamentLocked", StringComparison.OrdinalIgnoreCase))
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(245, 243, 255);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(91, 33, 182);
                }
            }

            if (displayData.Count == 0)
            {
                ResetStationInputs();
            }
        }

        private void UpdateStatistics()
        {
            int total = _stationList.Count;
            int available = _stationList.Count(s => s.Status.Equals("Available", StringComparison.OrdinalIgnoreCase));
            int inUse = _stationList.Count(s => s.Status.Equals("InUse", StringComparison.OrdinalIgnoreCase));
            int maintenance = _stationList.Count(s => s.Status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase));
            int tournament = _stationList.Count(s => s.Status.Equals("TournamentLocked", StringComparison.OrdinalIgnoreCase));

            lblTongSoMay.Text = $"Total: {total}";
            lblSoMayTrong.Text = $"Available: {available}";
            lblSoMayDangChoi.Text = $"In Use: {inUse}";
            lblSoMayBaoTri.Text = $"Maintenance: {maintenance} | Tournament: {tournament}";
        }

        private void ApplyFilter()
        {
            string selectedZone = cboLocKhuVuc.SelectedItem?.ToString() ?? "All zones";
            string selectedStatusText = cboLocTrangThai.SelectedItem?.ToString() ?? "All statuses";

            string targetStatus = selectedStatusText switch
            {
                "Available" => "Available",
                "In Use" => "InUse",
                "Maintenance" => "Maintenance",
                "Tournament Locked" => "TournamentLocked",
                _ => "ALL"
            };

            var query = _stationList.AsEnumerable();

            if (selectedZone != "All zones")
            {
                var zone = _zoneList.FirstOrDefault(z => z.ZoneName == selectedZone);
                if (zone != null)
                {
                    query = query.Where(s => s.ZoneId == zone.ZoneId);
                }
            }

            if (targetStatus != "ALL")
            {
                query = query.Where(s => s.Status.Equals(targetStatus, StringComparison.OrdinalIgnoreCase));
            }

            string keyword = _txtSearchStation.Text.Trim();
            if (!string.IsNullOrEmpty(keyword))
            {
                query = query.Where(s =>
                    s.StationName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    s.IpAddress.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            }

            BindGrid(query.ToList());
        }

        // =========================================================================
        // AN TOÀN TRẠNG THÁI UI & RESET Ô NHẬP MÁY TRẠM
        // =========================================================================
        private void ResetStationInputs()
        {
            txtStationId.Clear();
            txtStationName.Clear();
            txtIpAddress.Clear();

            cboKhuVuc.Enabled = true;
            cboTrangThai.Enabled = true;

            if (cboKhuVuc.Items.Count > 0)
            {
                cboKhuVuc.SelectedIndex = 0;
            }
            cboTrangThai.SelectedItem = "Available";

            UpdateTransferControlsState(null);
        }

        private void BtnLamMoi_Click(object? sender, EventArgs e)
        {
            _txtSearchStation.Clear();
            LoadData();
            dgvMayTram.ClearSelection();
            ResetStationInputs();
        }

        private void DgvMayTram_SelectionChanged(object? sender, EventArgs e)
        {
            if (dgvMayTram.CurrentRow == null ||
                dgvMayTram.CurrentRow.DataBoundItem == null ||
                dgvMayTram.CurrentRow.Cells["MaMay"]?.Value == null)
            {
                ResetStationInputs();
                return;
            }

            int stationId = Convert.ToInt32(dgvMayTram.CurrentRow.Cells["MaMay"].Value);
            var station = _stationList.FirstOrDefault(s => s.StationId == stationId);
            if (station == null)
            {
                ResetStationInputs();
                return;
            }

            txtStationId.Text = station.StationId.ToString();
            txtStationName.Text = station.StationName;
            txtIpAddress.Text = station.IpAddress;
            cboKhuVuc.SelectedValue = station.ZoneId;
            cboTrangThai.SelectedItem = station.Status;

            bool isBusy = station.Status.Equals("InUse", StringComparison.OrdinalIgnoreCase);
            cboKhuVuc.Enabled = !isBusy;
            cboTrangThai.Enabled = !isBusy;

            UpdateTransferControlsState(station);
        }

        // =========================================================================
        // VALIDATE TÊN MÁY, ĐỊA CHỈ IPv4 VÀ CHẶN TRẠNG THÁI BẬN (InUse / TournamentLocked)
        // =========================================================================
        private bool CheckStationCanBeModified(int stationId, string actionName)
        {
            var station = _stationList.FirstOrDefault(s => s.StationId == stationId);
            if (station == null) return true;

            if (station.Status.Equals("InUse", StringComparison.OrdinalIgnoreCase))
            {
                var ex = new StationInUseException(station.StationId, station.StationName);
                MessageBox.Show(
                    $"CANNOT {actionName.ToUpperInvariant()}!\n\n{ex.Message}\nPlease end the customer's active session before performing this action.",
                    "System Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }

            if (station.Status.Equals("TournamentLocked", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(
                    $"CANNOT {actionName.ToUpperInvariant()}!\n\nStation [{station.StationName}] is currently locked for a tournament (TournamentLocked).\nPlease release the station from the Tournament screen first.",
                    "System Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private bool ValidateStationInput(int excludeStationId, out string stationName, out string ipAddress, out int zoneId, out string status)
        {
            stationName = txtStationName.Text.Trim();
            ipAddress = txtIpAddress.Text.Trim();
            zoneId = cboKhuVuc.SelectedValue is int zId ? zId : 0;
            status = cboTrangThai.SelectedItem?.ToString() ?? "Available";

            if (string.IsNullOrEmpty(stationName) || stationName.Length > 50)
            {
                MessageBox.Show("Station name is required and must be 50 characters or fewer.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtStationName.Focus();
                return false;
            }

            if (_dbStation.IsStationNameExists(stationName, excludeStationId))
            {
                MessageBox.Show($"Station name [{stationName}] already exists. Please choose another name.", "Duplicate Station Name", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtStationName.Focus();
                return false;
            }

            if (string.IsNullOrEmpty(ipAddress) || !Ipv4Regex.IsMatch(ipAddress))
            {
                MessageBox.Show("Invalid IPv4 address format (e.g., 192.168.1.105, each octet from 0 to 255).", "Invalid IP Address", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtIpAddress.Focus();
                return false;
            }

            if (zoneId <= 0)
            {
                MessageBox.Show("Please select a valid zone for this station.", "Missing Information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (status.Equals("InUse", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Cannot set status to InUse directly here. Please start a session from the main dashboard.", "Invalid Status", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private void BtnThemHangLoat_Click(object? sender, EventArgs e)
        {
            if (!EnsureAdminForInfrastructureSetup("Batch add stations")) return;
            if (_zoneList.Count == 0)
            {
                MessageBox.Show(
                    "No zones exist in the database yet.\nPlease create at least one zone with an hourly rate in the 'Zones & Pricing' tab first.",
                    "No Zones Found",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                tabControlStation.SelectedTab = tabKhuVuc;
                return;
            }

            using var dlg = new FormBatchAddStationsDialog(_dbStation, _zoneList, _stationList);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.InsertResult is { CreatedCount: > 0 } res)
            {
                OnStationNotification?.Invoke($"Batch added {res.CreatedCount} new stations.");
                LoadData();
                ResetStationInputs();
            }
        }

        private void BtnThemMay_Click(object? sender, EventArgs e)
        {
            if (!EnsureAdminForInfrastructureSetup("Add new station")) return;
            try
            {
                if (!ValidateStationInput(0, out string stationName, out string ipAddress, out int zoneId, out string status))
                {
                    return;
                }

                var newStation = new ComputerStation
                {
                    StationName = stationName,
                    ZoneId = zoneId,
                    IpAddress = ipAddress,
                    Status = status
                };

                if (_dbStation.Add(newStation))
                {
                    MessageBox.Show($"Station {newStation.StationName} added successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnStationNotification?.Invoke($"Added station: {newStation.StationName}");
                    LoadData();
                    ResetStationInputs();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Add Station Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnSuaMay_Click(object? sender, EventArgs e)
        {
            if (!EnsureAdminForInfrastructureSetup("Edit station settings")) return;
            try
            {
                if (string.IsNullOrEmpty(txtStationId.Text))
                {
                    MessageBox.Show("Please select a station from the list to update.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int id = Convert.ToInt32(txtStationId.Text);

                if (!CheckStationCanBeModified(id, "edit or change zone"))
                {
                    return;
                }

                if (!ValidateStationInput(id, out string stationName, out string ipAddress, out int zoneId, out string status))
                {
                    return;
                }

                var station = new ComputerStation
                {
                    StationId = id,
                    StationName = stationName,
                    ZoneId = zoneId,
                    IpAddress = ipAddress,
                    Status = status
                };

                if (_dbStation.Update(station))
                {
                    MessageBox.Show($"Station {station.StationName} updated successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnStationNotification?.Invoke($"Updated station: {station.StationName}");
                    LoadData();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Update Station Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnXoaMay_Click(object? sender, EventArgs e)
        {
            if (!EnsureAdminForInfrastructureSetup("Delete station")) return;
            try
            {
                if (string.IsNullOrEmpty(txtStationId.Text))
                {
                    MessageBox.Show("Please select a station to delete.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int id = Convert.ToInt32(txtStationId.Text);

                if (!CheckStationCanBeModified(id, "delete station"))
                {
                    return;
                }

                var confirm = MessageBox.Show($"Are you sure you want to delete station {txtStationName.Text}?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm == DialogResult.Yes)
                {
                    if (_dbStation.Delete(id))
                    {
                        MessageBox.Show("Station deleted successfully.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        OnStationNotification?.Invoke($"Deleted station ID: {id}");
                        LoadData();
                        ResetStationInputs();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Delete Station Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnBaoTri_Click(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(txtStationId.Text))
                {
                    MessageBox.Show("Please select a station to set to maintenance.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int id = Convert.ToInt32(txtStationId.Text);

                if (!CheckStationCanBeModified(id, "set maintenance"))
                {
                    return;
                }

                if (_dbStation.UpdateStatus(id, "Maintenance"))
                {
                    MessageBox.Show($"Station {txtStationName.Text} has been set to Maintenance.", "Maintenance", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnStationNotification?.Invoke($"Station {txtStationName.Text} set to Maintenance");
                    LoadData();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Maintenance Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnMoMay_Click(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(txtStationId.Text))
                {
                    MessageBox.Show("Please select a station to set as available.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int id = Convert.ToInt32(txtStationId.Text);

                if (!CheckStationCanBeModified(id, "set available"))
                {
                    return;
                }

                if (_dbStation.UpdateStatus(id, "Available"))
                {
                    MessageBox.Show($"Station {txtStationName.Text} is now Available.", "Station Available", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnStationNotification?.Invoke($"Station {txtStationName.Text} is now available");
                    LoadData();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Set Available Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // =========================================================================
        // NHIỆM VỤ 3: CHỨC NĂNG CHUYỂN MÁY ĐANG CHƠI (InUse -> Available)
        // =========================================================================
        private void BindTransferTargets()
        {
            var availableTargets = (from s in _stationList
                                    where s.Status.Equals("Available", StringComparison.OrdinalIgnoreCase)
                                    join z in _zoneList on s.ZoneId equals z.ZoneId into zg
                                    from zone in zg.DefaultIfEmpty()
                                    select new
                                    {
                                        s.StationId,
                                        DisplayText = zone != null
                                            ? $"{s.StationName} - {zone.ZoneName} ({zone.BasePricePerHour:N0} VND/h)"
                                            : $"{s.StationName} - Zone {s.ZoneId}"
                                    }).ToList();

            cboMayDich.DisplayMember = "DisplayText";
            cboMayDich.ValueMember = "StationId";
            cboMayDich.DataSource = availableTargets;
        }

        private void UpdateTransferControlsState(ComputerStation? selectedStation)
        {
            bool canTransfer = selectedStation != null
                               && selectedStation.Status.Equals("InUse", StringComparison.OrdinalIgnoreCase)
                               && cboMayDich.Items.Count > 0;

            cboMayDich.Enabled = canTransfer;
            btnChuyenMay.Enabled = canTransfer;

            if (selectedStation == null)
            {
                lblMayNguon.Text = "Source: Select an InUse station to transfer";
            }
            else if (selectedStation.Status.Equals("InUse", StringComparison.OrdinalIgnoreCase))
            {
                var srcZone = _zoneList.FirstOrDefault(z => z.ZoneId == selectedStation.ZoneId);
                string zoneInfo = srcZone != null ? $"{srcZone.ZoneName} ({srcZone.BasePricePerHour:N0} VND/h)" : $"Zone {selectedStation.ZoneId}";
                lblMayNguon.Text = cboMayDich.Items.Count > 0
                    ? $"Source: {selectedStation.StationName} [{zoneInfo}]"
                    : $"Source: {selectedStation.StationName} (No available target stations)";
            }
            else
            {
                lblMayNguon.Text = $"Source: {selectedStation.StationName} ({selectedStation.Status} - InUse only)";
            }
        }

        private void BtnChuyenMay_Click(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(txtStationId.Text))
                {
                    MessageBox.Show("Please select an active (InUse) source station.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int sourceId = Convert.ToInt32(txtStationId.Text);
                var sourceStation = _stationList.FirstOrDefault(s => s.StationId == sourceId);
                if (sourceStation == null || !sourceStation.Status.Equals("InUse", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Only stations with InUse status can be transferred.", "Invalid Action", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (cboMayDich.SelectedValue is not int targetId || targetId <= 0)
                {
                    MessageBox.Show("Please select an available target station.", "Missing Information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var targetStation = _stationList.FirstOrDefault(s => s.StationId == targetId);
                if (targetStation == null) return;

                string confirmMessage = $"Confirm transferring the active session from [{sourceStation.StationName}] to [{targetStation.StationName}]?";

                if (sourceStation.ZoneId != targetStation.ZoneId)
                {
                    var srcZone = _zoneList.FirstOrDefault(z => z.ZoneId == sourceStation.ZoneId);
                    var dstZone = _zoneList.FirstOrDefault(z => z.ZoneId == targetStation.ZoneId);
                    confirmMessage += $"\n\nZONE RATE DIFFERENCE NOTICE:\n" +
                                      $"- Previous zone ({srcZone?.ZoneName}): {srcZone?.BasePricePerHour:N0} VND/h\n" +
                                      $"- New zone ({dstZone?.ZoneName}): {dstZone?.BasePricePerHour:N0} VND/h\n" +
                                      $"The new zone's hourly rate will apply at checkout.";
                }

                if (MessageBox.Show(confirmMessage, "Confirm Transfer", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }

                if (_dbStation.TransferStation(sourceId, targetId, out string errorMessage))
                {
                    MessageBox.Show($"Transferred session from [{sourceStation.StationName}] to [{targetStation.StationName}] successfully.", "Transfer Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnStationNotification?.Invoke($"Transferred station {sourceStation.StationName} -> {targetStation.StationName}");
                    LoadData();
                }
                else
                {
                    MessageBox.Show(errorMessage, "Transfer Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Transfer Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // =========================================================================
        // NHIỆM VỤ 1: UI + CRUD QUẢN LÝ KHU VỰC & BẢNG GIÁ (StationZone)
        // =========================================================================
        private void BindZoneGrid()
        {
            var zoneGridData = _zoneList.Select(z => new
            {
                MaKhuVuc = z.ZoneId,
                TenKhuVuc = z.ZoneName,
                GiaMoiGio = $"{z.BasePricePerHour:N0} VND",
                SoMay = _stationList.Count(s => s.ZoneId == z.ZoneId),
                MoTa = z.Description ?? string.Empty
            }).ToList();

            dgvKhuVuc.DataSource = zoneGridData;

            if (dgvKhuVuc.Columns["MaKhuVuc"] is DataGridViewColumn c1) c1.HeaderText = "Zone ID";
            if (dgvKhuVuc.Columns["TenKhuVuc"] is DataGridViewColumn c2) c2.HeaderText = "Zone Name";
            if (dgvKhuVuc.Columns["GiaMoiGio"] is DataGridViewColumn c3) c3.HeaderText = "Rate / Hour";
            if (dgvKhuVuc.Columns["SoMay"] is DataGridViewColumn c4) c4.HeaderText = "Stations";
            if (dgvKhuVuc.Columns["MoTa"] is DataGridViewColumn c5) c5.HeaderText = "Specifications";
        }

        private void DgvKhuVuc_SelectionChanged(object? sender, EventArgs e)
        {
            if (dgvKhuVuc.CurrentRow == null ||
                dgvKhuVuc.CurrentRow.DataBoundItem == null ||
                dgvKhuVuc.CurrentRow.Cells["MaKhuVuc"]?.Value == null)
            {
                return;
            }

            int zoneId = Convert.ToInt32(dgvKhuVuc.CurrentRow.Cells["MaKhuVuc"].Value);
            var zone = _zoneList.FirstOrDefault(z => z.ZoneId == zoneId);
            if (zone != null)
            {
                txtZoneId.Text = zone.ZoneId.ToString();
                txtZoneName.Text = zone.ZoneName;
                txtZonePrice.Text = zone.BasePricePerHour.ToString("0.##", CultureInfo.InvariantCulture);
                txtZoneDescription.Text = zone.Description ?? string.Empty;
            }
        }

        private void ClearZoneInputs()
        {
            txtZoneId.Clear();
            txtZoneName.Clear();
            txtZonePrice.Clear();
            txtZoneDescription.Clear();
        }

        private bool TryParseZonePriceInput(out decimal price)
        {
            string raw = txtZonePrice.Text.Trim();
            if (DBUser.TryParseCurrencyAmount(raw, out price))
            {
                return true;
            }

            return decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out price) ||
                   decimal.TryParse(raw, NumberStyles.Number, CultureInfo.CurrentCulture, out price);
        }

        private void BtnThemZone_Click(object? sender, EventArgs e)
        {
            if (!EnsureAdminForInfrastructureSetup("Add zone & hourly rate")) return;
            try
            {
                if (!TryParseZonePriceInput(out decimal price))
                {
                    MessageBox.Show("Invalid hourly rate. Please enter a positive number (e.g., 15000).", "Invalid Price", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtZonePrice.Focus();
                    return;
                }

                var zone = new StationZone
                {
                    ZoneName = txtZoneName.Text.Trim(),
                    BasePricePerHour = price,
                    Description = string.IsNullOrWhiteSpace(txtZoneDescription.Text) ? null : txtZoneDescription.Text.Trim()
                };

                if (_dbStation.AddZone(zone, out string errorMessage))
                {
                    MessageBox.Show($"Zone [{zone.ZoneName}] added successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnStationNotification?.Invoke($"Added zone: {zone.ZoneName}");
                    LoadData();
                    ClearZoneInputs();
                }
                else
                {
                    MessageBox.Show(errorMessage, "Add Zone Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Add Zone Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnSuaZone_Click(object? sender, EventArgs e)
        {
            if (!EnsureAdminForInfrastructureSetup("Update zone & hourly rate")) return;
            try
            {
                if (string.IsNullOrEmpty(txtZoneId.Text))
                {
                    MessageBox.Show("Please select a zone from the list to update.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!TryParseZonePriceInput(out decimal price))
                {
                    MessageBox.Show("Invalid hourly rate. Please enter a positive number (e.g., 15000).", "Invalid Price", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtZonePrice.Focus();
                    return;
                }

                var zone = new StationZone
                {
                    ZoneId = Convert.ToInt32(txtZoneId.Text),
                    ZoneName = txtZoneName.Text.Trim(),
                    BasePricePerHour = price,
                    Description = string.IsNullOrWhiteSpace(txtZoneDescription.Text) ? null : txtZoneDescription.Text.Trim()
                };

                if (_dbStation.UpdateZone(zone, out string errorMessage))
                {
                    MessageBox.Show($"Zone [{zone.ZoneName}] updated successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnStationNotification?.Invoke($"Updated zone: {zone.ZoneName}");
                    LoadData();
                }
                else
                {
                    MessageBox.Show(errorMessage, "Update Zone Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Update Zone Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnXoaZone_Click(object? sender, EventArgs e)
        {
            if (!EnsureAdminForInfrastructureSetup("Delete zone")) return;
            try
            {
                if (string.IsNullOrEmpty(txtZoneId.Text))
                {
                    MessageBox.Show("Please select a zone to delete.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int zoneId = Convert.ToInt32(txtZoneId.Text);
                string zoneName = txtZoneName.Text;

                if (MessageBox.Show($"Are you sure you want to delete zone [{zoneName}]?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }

                if (_dbStation.DeleteZone(zoneId, out string errorMessage))
                {
                    MessageBox.Show($"Zone [{zoneName}] deleted successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnStationNotification?.Invoke($"Deleted zone: {zoneName}");
                    LoadData();
                    ClearZoneInputs();
                }
                else
                {
                    MessageBox.Show(errorMessage, "Delete Zone Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Delete Zone Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnLamMoiZone_Click(object? sender, EventArgs e)
        {
            dgvKhuVuc.ClearSelection();
            ClearZoneInputs();
            LoadData();
        }
    }
}