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
        public string ConditionStatus { get; set; } = "Bình thường";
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
            Text = "🛠️ Quản Lý Bảo Trì & Nhật Ký Linh Kiện Gear (PC-01 - PC-30)";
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
            if (dbList.Count >= 30)
            {
                _stations.AddRange(dbList.Take(30));
            }
            else
            {
                _stations.AddRange(dbList);
                for (int i = _stations.Count + 1; i <= 30; i++)
                {
                    int zoneId = i <= 10 ? 1 : (i <= 20 ? 2 : 3);
                    _stations.Add(new ComputerStation
                    {
                        StationId = i,
                        StationName = $"PC-{i:D2}",
                        ZoneId = zoneId,
                        IpAddress = $"192.168.1.{100 + i}",
                        Status = "Available"
                    });
                }
            }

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
                        ConditionStatus = dbLog.ConditionStatus,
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
                        ConditionStatus = st.Status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase) ? "Đang bảo trì" : "Bình thường"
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
                Text = "NHẬT KÝ KIỂM TRA GEAR & KHÓA BẢO TRÌ MÁY TRẠM MASTER GAME",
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
                Text = "Cập Nhật Tình Trạng Gear & Trạng Thái Máy",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                BackColor = Color.White,
                Dock = DockStyle.Left,
                Width = 340,
                Padding = new Padding(12)
            };

            AddFieldLabel(grpForm, "Chọn máy trạm:", 36);
            _cboStation.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboStation.Font = new Font("Segoe UI", 9.5f);
            _cboStation.Location = new Point(135, 32);
            _cboStation.Width = 185;
            _cboStation.SelectedIndexChanged += (s, e) => LoadSelectedStationGear();

            AddFieldLabel(grpForm, "Chuột (Mouse):", 76);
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

            AddFieldLabel(grpForm, "Bàn phím:", 116);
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

            AddFieldLabel(grpForm, "Tai nghe:", 156);
            _cboHeadset.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboHeadset.Font = new Font("Segoe UI", 9.5f);
            _cboHeadset.Items.AddRange(new object[]
            {
                "Somic G936 Pro",
                "HyperX Cloud 2"
            });
            _cboHeadset.Location = new Point(135, 152);
            _cboHeadset.Width = 185;

            AddFieldLabel(grpForm, "Trạng thái máy:", 196);
            _cboCondition.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboCondition.Font = new Font("Segoe UI", 9.5f);
            _cboCondition.Items.AddRange(new object[]
            {
                "Bình thường",
                "Cần vệ sinh",
                "Hỏng gear chờ thay",
                "Đang bảo trì"
            });
            _cboCondition.Location = new Point(135, 192);
            _cboCondition.Width = 185;

            AddFieldLabel(grpForm, "Ghi chú lỗi:", 236);
            _txtNote.Font = new Font("Segoe UI", 9.5f);
            _txtNote.Location = new Point(135, 232);
            _txtNote.Width = 185;

            var btnSave = new Button
            {
                Text = "💾 Lưu Tình Trạng Gear",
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

        public bool ApplyGearMaintenanceStatus(int stationId, string mouse, string keyboard, string headset, string conditionStatus, string notes, out string errorMessage)
        {
            errorMessage = string.Empty;
            var station = _stations.FirstOrDefault(s => s.StationId == stationId);
            if (station == null)
            {
                errorMessage = "Không tìm thấy máy trạm cần cập nhật!";
                return false;
            }

            bool isBusyOrLocked = station.Status.Equals("InUse", StringComparison.OrdinalIgnoreCase) ||
                                  station.Status.Equals("TournamentLocked", StringComparison.OrdinalIgnoreCase);

            if (conditionStatus == "Đang bảo trì" && isBusyOrLocked)
            {
                errorMessage = $"Máy {station.StationName} đang ở trạng thái [{station.Status}], không thể khóa bảo trì!";
                return false;
            }

            if (!isBusyOrLocked)
            {
                string targetDbStatus = conditionStatus == "Đang bảo trì" ? "Maintenance" : "Available";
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
            string condition = _cboCondition.SelectedItem?.ToString() ?? "Bình thường";

            if (!ApplyGearMaintenanceStatus(stationId, mouse, keyboard, headset, condition, _txtNote.Text, out string error))
            {
                MessageBox.Show(error, "Cảnh báo bảo trì", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            RefreshGrid();
            string lockNotice = condition == "Đang bảo trì" ? " Máy đã tự động khóa màn hình bảo trì (Maintenance)." : "";
            MessageBox.Show($"Đã lưu tình trạng Gear cho {_gearLogs[stationId].StationName} vào hệ thống!{lockNotice}", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

            if (_dgvLogs.Columns["MayTram"] != null) _dgvLogs.Columns["MayTram"]!.HeaderText = "Máy Trạm";
            if (_dgvLogs.Columns["Chuot"] != null) _dgvLogs.Columns["Chuot"]!.HeaderText = "Chuột";
            if (_dgvLogs.Columns["BanPhim"] != null) _dgvLogs.Columns["BanPhim"]!.HeaderText = "Bàn Phím";
            if (_dgvLogs.Columns["TaiNghe"] != null) _dgvLogs.Columns["TaiNghe"]!.HeaderText = "Tai Nghe";
            if (_dgvLogs.Columns["TinhTrang"] != null) _dgvLogs.Columns["TinhTrang"]!.HeaderText = "Tình Trạng";
            if (_dgvLogs.Columns["GhiChu"] != null) _dgvLogs.Columns["GhiChu"]!.HeaderText = "Ghi Chú";
            if (_dgvLogs.Columns["CapNhat"] != null) _dgvLogs.Columns["CapNhat"]!.HeaderText = "Cập Nhật";
        }

        private void UpdateHappyHourBanner()
        {
            var sampleZone = new StationZone { ZoneId = 1, ZoneName = "Dàn Standard", BasePricePerHour = 10000m };
            var quote = _pricingEngine.EvaluateZoneQuote(sampleZone, DateTime.Now);
            _lblHappyHourBanner.Text = quote.BadgeText;
        }
    }
}