using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public class StationGearAuditRecord
    {
        public int StationId { get; set; }
        public string StationName { get; set; } = string.Empty;
        public string MouseGear { get; set; } = "Razer DA V3 Ultra 8K";
        public string KeyboardGear { get; set; } = "DrunkDeer A75 Pro";
        public string HeadsetGear { get; set; } = "HyperX Cloud 2";
        public string ConditionStatus { get; set; } = "Normal";
        public string Notes { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// Hộp thoại quản lý bảo trì & tình trạng thiết bị ngoại vi (Gear) cho các máy trạm PC-01 đến PC-30.
    /// </summary>
    public class FormStationMaintenance : Form
    {
        private readonly DBStation _dbStation;
        private readonly HappyHourPricingEngine _pricingEngine = new();
        private readonly List<ComputerStation> _stations = new();
        private readonly Dictionary<int, StationGearAuditRecord> _gearLogs = new();

        private readonly ComboBox _cboStation = new();
        private readonly ComboBox _cboMouse = new();
        private readonly ComboBox _cboKeyboard = new();
        private readonly ComboBox _cboHeadset = new();
        private readonly ComboBox _cboCondition = new();
        private readonly TextBox _txtNote = new();
        private readonly Label _lblHappyHourBanner = new();
        private readonly DataGridView _dgvLogs = new();

        public IReadOnlyDictionary<int, StationGearAuditRecord> GearLogs => _gearLogs;

        public FormStationMaintenance() : this(new DBStation())
        {
        }

        public FormStationMaintenance(DBStation dbStation)
        {
            _dbStation = dbStation ?? throw new ArgumentNullException(nameof(dbStation));

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Text = "Station Maintenance & Gear Audit Log";
            Size = new Size(980, 600);
            MinimumSize = new Size(880, 520);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = Color.FromArgb(248, 250, 252); // Light Slate
            ForeColor = Color.FromArgb(15, 23, 42);

            InitializeStations();
            InitializeLayout();
            BindStationCombo();
            RefreshGrid();
            UpdateHappyHourBanner();
        }

        private void InitializeStations()
        {
            var dbList = _dbStation.GetAll();
            _stations.Clear();
            _stations.AddRange(dbList.OrderBy(s => s.StationId));

            Text = _stations.Count > 0
                ? $"Station Maintenance & Gear Audit Log ({_stations.Count} stations)"
                : "Station Maintenance & Gear Audit Log (No stations)";

            // Đọc nhật ký Gear thật từ SQL Server (nếu có)
            var savedLogs = _dbStation.GetAllMaintenanceLogs();

            foreach (var st in _stations)
            {
                if (savedLogs.TryGetValue(st.StationId, out var dbLog))
                {
                    _gearLogs[st.StationId] = new StationGearAuditRecord
                    {
                        StationId = dbLog.StationId,
                        StationName = st.StationName,
                        MouseGear = dbLog.MouseGear,
                        KeyboardGear = dbLog.KeyboardGear,
                        HeadsetGear = dbLog.HeadsetGear,
                        ConditionStatus = NormalizeConditionStatus(dbLog.ConditionStatus),
                        Notes = dbLog.Notes,
                        UpdatedAt = dbLog.UpdatedAt
                    };
                }
                else
                {
                    // Cấu hình mặc định chuẩn Poster Master Game
                    string defaultMouse = st.ZoneId == 3 ? "Razer DA V3 Ultra 8K" : (st.ZoneId == 2 ? "Endgamegear OP1" : "Endgamegear XM1R");
                    string defaultKeyboard = st.ZoneId == 3 ? "DrunkDeer A75 Pro" : (st.ZoneId == 2 ? "Dareu EK108RT" : "FL-Esport GP 108");
                    string defaultHeadset = st.ZoneId == 1 ? "Somic G936 Pro" : "HyperX Cloud 2";

                    _gearLogs[st.StationId] = new StationGearAuditRecord
                    {
                        StationId = st.StationId,
                        StationName = st.StationName,
                        MouseGear = defaultMouse,
                        KeyboardGear = defaultKeyboard,
                        HeadsetGear = defaultHeadset,
                        ConditionStatus = st.Status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase) ? "Maintenance" : "Normal"
                    };
                }
            }
        }

        private void InitializeLayout()
        {
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(16, 10, 16, 8)
            };
            var lblTitle = new Label
            {
                Text = $"GEAR AUDIT & STATION MAINTENANCE LOG — {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()}",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = true,
                Location = new Point(16, 10)
            };
            _lblHappyHourBanner.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblHappyHourBanner.ForeColor = Color.FromArgb(2, 132, 199);
            _lblHappyHourBanner.AutoSize = true;
            _lblHappyHourBanner.Location = new Point(16, 38);

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(_lblHappyHourBanner);

            var grpForm = new GroupBox
            {
                Text = "Update Gear Condition & Station Status",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                BackColor = Color.White,
                Dock = DockStyle.Left,
                Width = 340,
                Padding = new Padding(12)
            };

            AddFieldLabel(grpForm, "Station:", 36);
            _cboStation.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboStation.Font = new Font("Segoe UI", 9.5f);
            _cboStation.Location = new Point(135, 32);
            _cboStation.Width = 185;
            _cboStation.SelectedIndexChanged += (s, e) => LoadSelectedStationGear();

            AddFieldLabel(grpForm, "Mouse:", 76);
            _cboMouse.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboMouse.Font = new Font("Segoe UI", 9.5f);
            _cboMouse.Items.AddRange(new object[]
            {
                "Endgamegear XM1R",
                "Endgamegear OP1",
                "Razer DA V3 Ultra 8K"
            });
            _cboMouse.Location = new Point(135, 72);
            _cboMouse.Width = 185;

            AddFieldLabel(grpForm, "Keyboard:", 116);
            _cboKeyboard.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboKeyboard.Font = new Font("Segoe UI", 9.5f);
            _cboKeyboard.Items.AddRange(new object[]
            {
                "FL-Esport GP 108",
                "Dareu EK108RT",
                "DrunkDeer A75 Pro"
            });
            _cboKeyboard.Location = new Point(135, 112);
            _cboKeyboard.Width = 185;

            AddFieldLabel(grpForm, "Headset:", 156);
            _cboHeadset.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboHeadset.Font = new Font("Segoe UI", 9.5f);
            _cboHeadset.Items.AddRange(new object[]
            {
                "Somic G936 Pro",
                "HyperX Cloud 2"
            });
            _cboHeadset.Location = new Point(135, 152);
            _cboHeadset.Width = 185;

            AddFieldLabel(grpForm, "Condition:", 196);
            _cboCondition.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboCondition.Font = new Font("Segoe UI", 9.5f);
            _cboCondition.Items.AddRange(new object[]
            {
                "Normal",
                "Needs Cleaning",
                "Needs Replacement",
                "Maintenance"
            });
            _cboCondition.Location = new Point(135, 192);
            _cboCondition.Width = 185;

            AddFieldLabel(grpForm, "Notes:", 236);
            _txtNote.Font = new Font("Segoe UI", 9.5f);
            _txtNote.Location = new Point(135, 232);
            _txtNote.Width = 185;

            var btnSave = new Button
            {
                Text = "Save Gear Status",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(16, 286),
                Size = new Size(304, 40),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) => SaveCurrentStationGear();

            grpForm.Controls.AddRange(new Control[]
            {
                _cboStation, _cboMouse, _cboKeyboard, _cboHeadset, _cboCondition, _txtNote, btnSave
            });

            _dgvLogs.Dock = DockStyle.Fill;
            _dgvLogs.BackgroundColor = Color.White;
            _dgvLogs.BorderStyle = BorderStyle.None;
            _dgvLogs.GridColor = Color.FromArgb(226, 232, 240);
            _dgvLogs.ReadOnly = true;
            _dgvLogs.AllowUserToAddRows = false;
            _dgvLogs.AllowUserToDeleteRows = false;
            _dgvLogs.AllowUserToResizeRows = false;
            _dgvLogs.RowHeadersVisible = false;
            _dgvLogs.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvLogs.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _dgvLogs.EnableHeadersVisualStyles = false;
            _dgvLogs.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            _dgvLogs.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            _dgvLogs.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _dgvLogs.DefaultCellStyle.Font = new Font("Segoe UI", 9.25f);
            _dgvLogs.DefaultCellStyle.ForeColor = Color.FromArgb(15, 23, 42);
            _dgvLogs.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            _dgvLogs.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);

            Controls.Add(_dgvLogs);
            Controls.Add(grpForm);
            Controls.Add(pnlHeader);
        }

        private static void AddFieldLabel(Control parent, string text, int top)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = Color.FromArgb(51, 65, 85),
                AutoSize = true,
                Location = new Point(16, top)
            });
        }

        private void BindStationCombo()
        {
            _cboStation.DisplayMember = "StationName";
            _cboStation.ValueMember = "StationId";
            _cboStation.DataSource = _stations.ToList();
        }

        private void LoadSelectedStationGear()
        {
            if (_cboStation.SelectedValue is not int stationId || !_gearLogs.TryGetValue(stationId, out var log))
            {
                return;
            }

            _cboMouse.SelectedItem = log.MouseGear;
            if (_cboMouse.SelectedIndex < 0) _cboMouse.SelectedIndex = 0;

            _cboKeyboard.SelectedItem = log.KeyboardGear;
            if (_cboKeyboard.SelectedIndex < 0) _cboKeyboard.SelectedIndex = 0;

            _cboHeadset.SelectedItem = log.HeadsetGear;
            if (_cboHeadset.SelectedIndex < 0) _cboHeadset.SelectedIndex = 0;

            _cboCondition.SelectedItem = log.ConditionStatus;
            if (_cboCondition.SelectedIndex < 0) _cboCondition.SelectedIndex = 0;

            _txtNote.Text = log.Notes;
        }

        private static string NormalizeConditionStatus(string? status) => (status ?? string.Empty).Trim() switch
        {
            "Bình thường" => "Normal",
            "Cần vệ sinh" => "Needs Cleaning",
            "Hỏng gear chờ thay" => "Needs Replacement",
            "Đang bảo trì" => "Maintenance",
            "" => "Normal",
            var s => s
        };

        private static bool IsMaintenanceCondition(string? conditionStatus) =>
            string.Equals(conditionStatus?.Trim(), "Maintenance", StringComparison.OrdinalIgnoreCase);

        public bool ApplyGearMaintenanceStatus(int stationId, string mouse, string keyboard, string headset, string conditionStatus, string notes, out string errorMessage)
        {
            errorMessage = string.Empty;
            conditionStatus = NormalizeConditionStatus(conditionStatus);
            var station = _stations.FirstOrDefault(s => s.StationId == stationId);
            if (station == null)
            {
                errorMessage = "Station to update was not found.";
                return false;
            }

            bool isBusyOrLocked = station.Status.Equals("InUse", StringComparison.OrdinalIgnoreCase) ||
                                  station.Status.Equals("TournamentLocked", StringComparison.OrdinalIgnoreCase);

            bool isMaintenance = IsMaintenanceCondition(conditionStatus);
            if (isMaintenance && isBusyOrLocked)
            {
                errorMessage = $"Station {station.StationName} is currently [{station.Status}] and cannot be locked for maintenance.";
                return false;
            }

            if (!isBusyOrLocked)
            {
                string targetDbStatus = isMaintenance ? "Maintenance" : "Available";
                _dbStation.UpdateStatus(stationId, targetDbStatus);
                station.Status = targetDbStatus;
            }

            var updatedAt = DateTime.Now;
            var cleanNotes = notes.Trim();

            _gearLogs[stationId] = new StationGearAuditRecord
            {
                StationId = stationId,
                StationName = station.StationName,
                MouseGear = mouse,
                KeyboardGear = keyboard,
                HeadsetGear = headset,
                ConditionStatus = conditionStatus,
                Notes = cleanNotes,
                UpdatedAt = updatedAt
            };

            _dbStation.SaveMaintenanceLog(new DBStation.StationMaintenanceLogRecord
            {
                StationId = stationId,
                StationName = station.StationName,
                MouseGear = mouse,
                KeyboardGear = keyboard,
                HeadsetGear = headset,
                ConditionStatus = conditionStatus,
                Notes = cleanNotes,
                UpdatedAt = updatedAt
            });

            return true;
        }

        private void SaveCurrentStationGear()
        {
            if (_cboStation.SelectedValue is not int stationId) return;

            string mouse = _cboMouse.SelectedItem?.ToString() ?? "Razer DA V3 Ultra 8K";
            string keyboard = _cboKeyboard.SelectedItem?.ToString() ?? "DrunkDeer A75 Pro";
            string headset = _cboHeadset.SelectedItem?.ToString() ?? "HyperX Cloud 2";
            string condition = _cboCondition.SelectedItem?.ToString() ?? "Normal";

            if (!ApplyGearMaintenanceStatus(stationId, mouse, keyboard, headset, condition, _txtNote.Text, out string error))
            {
                MessageBox.Show(error, "Maintenance Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            RefreshGrid();
            string lockNotice = IsMaintenanceCondition(condition) ? " Station has been locked for maintenance." : "";
            MessageBox.Show($"Saved gear status for {_gearLogs[stationId].StationName}.{lockNotice}", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RefreshGrid()
        {
            _dgvLogs.DataSource = _gearLogs.Values
                .OrderBy(x => x.StationId)
                .Select(x => new
                {
                    MayTram = x.StationName,
                    Chuot = x.MouseGear,
                    BanPhim = x.KeyboardGear,
                    TaiNghe = x.HeadsetGear,
                    TinhTrang = x.ConditionStatus,
                    GhiChu = x.Notes,
                    CapNhat = x.UpdatedAt.ToString("dd/MM HH:mm")
                })
                .ToList();

            if (_dgvLogs.Columns["MayTram"] != null) _dgvLogs.Columns["MayTram"]!.HeaderText = "Station";
            if (_dgvLogs.Columns["Chuot"] != null) _dgvLogs.Columns["Chuot"]!.HeaderText = "Mouse";
            if (_dgvLogs.Columns["BanPhim"] != null) _dgvLogs.Columns["BanPhim"]!.HeaderText = "Keyboard";
            if (_dgvLogs.Columns["TaiNghe"] != null) _dgvLogs.Columns["TaiNghe"]!.HeaderText = "Headset";
            if (_dgvLogs.Columns["TinhTrang"] != null) _dgvLogs.Columns["TinhTrang"]!.HeaderText = "Condition";
            if (_dgvLogs.Columns["GhiChu"] != null) _dgvLogs.Columns["GhiChu"]!.HeaderText = "Notes";
            if (_dgvLogs.Columns["CapNhat"] != null) _dgvLogs.Columns["CapNhat"]!.HeaderText = "Updated";
        }

        private void UpdateHappyHourBanner()
        {
            var sampleZone = new StationZone { ZoneId = 1, ZoneName = "Standard Zone", BasePricePerHour = 10000m };
            var quote = _pricingEngine.EvaluateZoneQuote(sampleZone, DateTime.Now);
            _lblHappyHourBanner.Text = quote.BadgeText;
        }
    }
}