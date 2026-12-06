using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Hộp thoại hiển thị kết quả kiểm tra độ trễ (Ping) và sức khỏe mạng toàn bộ máy trạm.
    /// </summary>
    public class FormStationNetworkScanDialog : Form
    {
        private readonly DBStation _dbStation;
        private readonly DataGridView _dgvHealth = new();
        private readonly Label _lblSummary = new();
        private readonly CheckBox _chkSimulationMode = new();
        private readonly Button _btnScanAgain = new();
        private readonly Button _btnClose = new();

        public FormStationNetworkScanDialog(DBStation dbStation)
        {
            _dbStation = dbStation ?? throw new ArgumentNullException(nameof(dbStation));

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Text = "Giám Sát Kết Nối Mạng & Độ Trễ Máy Trạm (Network Ping Monitor)";
            Size = new Size(800, 520);
            MinimumSize = new Size(700, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            BackColor = Color.FromArgb(248, 250, 252);
            ForeColor = Color.FromArgb(15, 23, 42);

            InitializeLayout();
            RunScan();
        }

        private void InitializeLayout()
        {
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(16, 12, 16, 8)
            };

            var lblTitle = new Label
            {
                Text = $"BẢNG ĐÁNH GIÁ CHẤT LƯỢNG MẠNG VÀ ĐỘ TRỄ MÁY TRẠM — {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()}",
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                Height = 26
            };

            _lblSummary.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _lblSummary.ForeColor = Color.FromArgb(71, 85, 105);
            _lblSummary.Dock = DockStyle.Bottom;
            _lblSummary.Height = 22;

            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(_lblSummary);

            _dgvHealth.Dock = DockStyle.Fill;
            _dgvHealth.BackgroundColor = Color.White;
            _dgvHealth.BorderStyle = BorderStyle.None;
            _dgvHealth.ForeColor = Color.FromArgb(15, 23, 42);
            _dgvHealth.GridColor = Color.FromArgb(226, 232, 240);
            _dgvHealth.RowHeadersVisible = false;
            _dgvHealth.AllowUserToAddRows = false;
            _dgvHealth.AllowUserToDeleteRows = false;
            _dgvHealth.ReadOnly = true;
            _dgvHealth.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvHealth.DefaultCellStyle.BackColor = Color.White;
            _dgvHealth.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            _dgvHealth.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);
            _dgvHealth.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
            _dgvHealth.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            _dgvHealth.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            _dgvHealth.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _dgvHealth.EnableHeadersVisualStyles = false;

            _dgvHealth.Columns.Add("StationName", "Tên Máy");
            _dgvHealth.Columns.Add("IpAddress", "Địa Chỉ IP");
            _dgvHealth.Columns.Add("LatencyMs", "Độ Trễ (Ping)");
            _dgvHealth.Columns.Add("PacketLoss", "Rớt Gói (%)");
            _dgvHealth.Columns.Add("StatusBadge", "Tình Trạng Mạng");

            _dgvHealth.Columns["StationName"]!.Width = 100;
            _dgvHealth.Columns["IpAddress"]!.Width = 140;
            _dgvHealth.Columns["LatencyMs"]!.Width = 120;
            _dgvHealth.Columns["PacketLoss"]!.Width = 110;
            _dgvHealth.Columns["StatusBadge"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(16, 10, 16, 10)
            };

            _btnScanAgain.Text = "Quét Lại";
            _btnScanAgain.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnScanAgain.BackColor = Color.FromArgb(37, 99, 235);
            _btnScanAgain.ForeColor = Color.White;
            _btnScanAgain.FlatStyle = FlatStyle.Flat;
            _btnScanAgain.FlatAppearance.BorderSize = 0;
            _btnScanAgain.Size = new Size(120, 36);
            _btnScanAgain.Dock = DockStyle.Left;
            _btnScanAgain.Cursor = Cursors.Hand;
            _btnScanAgain.Click += async (s, e) => await RunScanAsync();

            int stationCount = _dbStation.GetAll().Count;
            _chkSimulationMode.Text = stationCount > 0
                ? $"Chế độ mô phỏng {stationCount} máy (Demo)"
                : "Chế độ mô phỏng phòng máy (Demo)";
            _chkSimulationMode.Checked = true;
            _chkSimulationMode.AutoSize = true;
            _chkSimulationMode.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _chkSimulationMode.ForeColor = Color.FromArgb(30, 41, 59);
            _chkSimulationMode.Location = new Point(152, 18);
            _chkSimulationMode.CheckedChanged += async (s, e) => await RunScanAsync();

            _btnClose.Text = "Đóng";
            _btnClose.Font = new Font("Segoe UI", 9.5f);
            _btnClose.BackColor = Color.FromArgb(100, 116, 139);
            _btnClose.ForeColor = Color.White;
            _btnClose.FlatStyle = FlatStyle.Flat;
            _btnClose.FlatAppearance.BorderSize = 0;
            _btnClose.Size = new Size(96, 36);
            _btnClose.Dock = DockStyle.Right;
            _btnClose.Cursor = Cursors.Hand;
            _btnClose.Click += (s, e) => Close();

            pnlBottom.Controls.Add(_chkSimulationMode);
            pnlBottom.Controls.Add(_btnScanAgain);
            pnlBottom.Controls.Add(_btnClose);

            Controls.Add(_dgvHealth);
            Controls.Add(pnlTop);
            Controls.Add(pnlBottom);
        }

        public void RunScan()
        {
            var results = _dbStation.CheckAllStationsNetworkHealth(_chkSimulationMode.Checked);
            BindScanResults(results);
        }

        public async Task RunScanAsync()
        {
            _btnScanAgain.Enabled = false;
            _lblSummary.Text = "Đang quét Ping mạng toàn bộ máy trạm...";
            try
            {
                var results = await _dbStation.CheckAllStationsNetworkHealthAsync(_chkSimulationMode.Checked);
                BindScanResults(results);
            }
            finally
            {
                _btnScanAgain.Enabled = true;
            }
        }

        private void BindScanResults(List<StationNetworkHealth> results)
        {
            _dgvHealth.Rows.Clear();
            int goodCount = 0;

            foreach (var r in results)
            {
                if (r.Status == NetworkHealthStatus.Good) goodCount++;
                string latencyText = r.LatencyMs >= 0 ? $"{r.LatencyMs} ms" : "Timeout";
                int rowIndex = _dgvHealth.Rows.Add(
                    r.StationName,
                    r.IpAddress,
                    latencyText,
                    $"{r.PacketLossPercent:0.#}%",
                    r.GetStatusBadge());

                var row = _dgvHealth.Rows[rowIndex];
                switch (r.Status)
                {
                    case NetworkHealthStatus.Good:
                        row.DefaultCellStyle.BackColor = Color.FromArgb(240, 253, 244);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(22, 101, 52);
                        break;
                    case NetworkHealthStatus.Warning:
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 252, 232);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(133, 77, 14);
                        break;
                    case NetworkHealthStatus.Critical:
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 242, 242);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
                        break;
                    default:
                        row.DefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(100, 116, 139);
                        break;
                }
            }

            string modeText = _chkSimulationMode.Checked ? $"Mô phỏng {results.Count} máy" : "Ping ICMP thật";
            _lblSummary.Text = $"[{modeText}] Quét {results.Count} máy trạm | {goodCount}/{results.Count} máy kết nối tối ưu (<30ms).";
        }
    }
}