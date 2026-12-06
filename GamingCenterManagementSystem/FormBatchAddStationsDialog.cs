using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public sealed class BatchStationInsertResult
    {
        public int CreatedCount { get; set; }
        public List<string> CreatedNames { get; } = new();
        public List<string> SkippedNames { get; } = new();
    }

    public sealed class FormBatchAddStationsDialog : Form
    {
        private static readonly Regex SubnetPrefixRegex = new(
            @"^((25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)\.){2}(25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)$",
            RegexOptions.Compiled);

        private readonly DBStation _dbStation;
        private readonly List<StationZone> _zones;
        private readonly List<ComputerStation> _existingStations;

        private readonly ComboBox _cboZone = new();
        private readonly TextBox _txtPrefix = new();
        private readonly NumericUpDown _nudStartNumber = new();
        private readonly NumericUpDown _nudEndNumber = new();
        private readonly ComboBox _cboPadding = new();
        private readonly TextBox _txtSubnetPrefix = new();
        private readonly NumericUpDown _nudStartOctet = new();
        private readonly ComboBox _cboStatus = new();
        private readonly TextBox _txtPreview = new();
        private readonly Button _btnConfirm = new();
        private readonly Button _btnCancel = new();

        public BatchStationInsertResult? InsertResult { get; private set; }

        public FormBatchAddStationsDialog(
            DBStation dbStation,
            IReadOnlyList<StationZone> zones,
            IReadOnlyList<ComputerStation>? existingStations = null)
        {
            _dbStation = dbStation ?? throw new ArgumentNullException(nameof(dbStation));
            _zones = zones?.ToList() ?? throw new ArgumentNullException(nameof(zones));
            _existingStations = existingStations?.ToList() ?? _dbStation.GetAll();

            Text = "Thêm Nhanh Hàng Loạt Máy Trạm Theo Dàn";
            Size = new Size(560, 520);
            MinimumSize = new Size(540, 500);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiThemeHelper.CanvasLight;
            ForeColor = UiThemeHelper.TextPrimary;
            Font = new Font("Segoe UI", 9.5F);
            Icon = AppIconFactory.GetAppIcon();

            InitializeLayout();
            PopulateDefaults();
            UpdatePreview();
        }

        private void InitializeLayout()
        {
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = UiThemeHelper.HeaderDark,
                Padding = new Padding(18, 12, 18, 10)
            };

            var lblTitle = new Label
            {
                Text = "THÊM NHANH HÀNG LOẠT MÁY TRẠM",
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(18, 12)
            };

            var lblSub = new Label
            {
                Text = "Sinh tự động dãy tên máy & IPv4 tuần tự, lưu trực tiếp vào SQL Server",
                Font = new Font("Segoe UI", 8.75F),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(18, 40)
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);

            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 16, 20, 12),
                BackColor = UiThemeHelper.CanvasLight
            };

            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(16)
            };

            int y = 16;
            const int labelX = 16;
            const int inputX = 185;
            const int inputW = 290;

            AddLabel(card, "Khu vực / Dàn máy:", labelX, y + 4);
            _cboZone.Name = "cboBatchZone";
            _cboZone.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboZone.Location = new Point(inputX, y);
            _cboZone.Size = new Size(inputW, 28);
            _cboZone.DisplayMember = nameof(StationZone.ZoneName);
            _cboZone.ValueMember = nameof(StationZone.ZoneId);
            _cboZone.DataSource = _zones;
            _cboZone.SelectedIndexChanged += (s, e) => UpdatePreview();
            card.Controls.Add(_cboZone);
            y += 38;

            AddLabel(card, "Tiền tố tên máy:", labelX, y + 4);
            _txtPrefix.Name = "txtBatchPrefix";
            _txtPrefix.Location = new Point(inputX, y);
            _txtPrefix.Size = new Size(140, 27);
            _txtPrefix.TextChanged += (s, e) => UpdatePreview();
            card.Controls.Add(_txtPrefix);

            _cboPadding.Name = "cboBatchPadding";
            _cboPadding.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboPadding.Location = new Point(inputX + 150, y);
            _cboPadding.Size = new Size(140, 27);
            _cboPadding.Items.AddRange(new object[] { "Đệm 2 số (01)", "Đệm 3 số (001)", "Không đệm (1)" });
            _cboPadding.SelectedIndexChanged += (s, e) => UpdatePreview();
            card.Controls.Add(_cboPadding);
            y += 38;

            AddLabel(card, "Dãy số máy (Từ -> Đến):", labelX, y + 4);
            _nudStartNumber.Name = "nudBatchStart";
            _nudStartNumber.Minimum = 1;
            _nudStartNumber.Maximum = 999;
            _nudStartNumber.Location = new Point(inputX, y);
            _nudStartNumber.Size = new Size(115, 27);
            _nudStartNumber.ValueChanged += (s, e) => UpdatePreview();
            card.Controls.Add(_nudStartNumber);

            var lblTo = new Label
            {
                Text = "đến",
                AutoSize = true,
                Location = new Point(inputX + 125, y + 4),
                ForeColor = UiThemeHelper.TextSecondary
            };
            card.Controls.Add(lblTo);

            _nudEndNumber.Name = "nudBatchEnd";
            _nudEndNumber.Minimum = 1;
            _nudEndNumber.Maximum = 999;
            _nudEndNumber.Location = new Point(inputX + 165, y);
            _nudEndNumber.Size = new Size(125, 27);
            _nudEndNumber.ValueChanged += (s, e) => UpdatePreview();
            card.Controls.Add(_nudEndNumber);
            y += 38;

            AddLabel(card, "Dải IP (3 octet đầu):", labelX, y + 4);
            _txtSubnetPrefix.Name = "txtBatchSubnet";
            _txtSubnetPrefix.Location = new Point(inputX, y);
            _txtSubnetPrefix.Size = new Size(140, 27);
            _txtSubnetPrefix.TextChanged += (s, e) => UpdatePreview();
            card.Controls.Add(_txtSubnetPrefix);

            var lblDot = new Label
            {
                Text = ". từ",
                AutoSize = true,
                Location = new Point(inputX + 146, y + 4),
                ForeColor = UiThemeHelper.TextSecondary
            };
            card.Controls.Add(lblDot);

            _nudStartOctet.Name = "nudBatchStartOctet";
            _nudStartOctet.Minimum = 1;
            _nudStartOctet.Maximum = 254;
            _nudStartOctet.Location = new Point(inputX + 185, y);
            _nudStartOctet.Size = new Size(105, 27);
            _nudStartOctet.ValueChanged += (s, e) => UpdatePreview();
            card.Controls.Add(_nudStartOctet);
            y += 38;

            AddLabel(card, "Trạng thái khởi tạo:", labelX, y + 4);
            _cboStatus.Name = "cboBatchStatus";
            _cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboStatus.Location = new Point(inputX, y);
            _cboStatus.Size = new Size(inputW, 28);
            _cboStatus.Items.AddRange(new object[] { "Available", "Maintenance" });
            _cboStatus.SelectedIndex = 0;
            card.Controls.Add(_cboStatus);
            y += 42;

            AddLabel(card, "Xem trước dãy máy sẽ tạo:", labelX, y);
            y += 24;

            _txtPreview.Name = "txtBatchPreview";
            _txtPreview.Multiline = true;
            _txtPreview.ReadOnly = true;
            _txtPreview.BackColor = UiThemeHelper.CanvasLight;
            _txtPreview.ForeColor = UiThemeHelper.TextPrimary;
            _txtPreview.Font = new Font("Consolas", 9F);
            _txtPreview.BorderStyle = BorderStyle.FixedSingle;
            _txtPreview.Location = new Point(labelX, y);
            _txtPreview.Size = new Size(inputX + inputW - labelX, 74);
            card.Controls.Add(_txtPreview);

            pnlBody.Controls.Add(card);

            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 62,
                BackColor = Color.White,
                Padding = new Padding(20, 12, 20, 12)
            };

            _btnCancel.Name = "btnBatchCancel";
            _btnCancel.Text = "Hủy";
            _btnCancel.Size = new Size(110, 38);
            _btnCancel.Location = new Point(pnlFooter.Width - 130, 12);
            _btnCancel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            UiThemeHelper.StyleSecondaryButton(_btnCancel);
            _btnCancel.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            _btnConfirm.Name = "btnBatchConfirm";
            _btnConfirm.Text = "Thêm Vào Database";
            _btnConfirm.Size = new Size(185, 38);
            _btnConfirm.Location = new Point(pnlFooter.Width - 325, 12);
            _btnConfirm.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            UiThemeHelper.StylePrimaryButton(_btnConfirm);
            _btnConfirm.Click += BtnConfirm_Click;

            pnlFooter.Controls.Add(_btnConfirm);
            pnlFooter.Controls.Add(_btnCancel);

            Controls.Add(pnlBody);
            Controls.Add(pnlFooter);
            Controls.Add(pnlHeader);

            AcceptButton = _btnConfirm;
            CancelButton = _btnCancel;
        }

        private static void AddLabel(Control parent, string text, int x, int y)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                AutoSize = true,
                Location = new Point(x, y),
                Font = new Font("Segoe UI", 9.25F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary
            });
        }

        private void PopulateDefaults()
        {
            int nextIndex = _existingStations.Count + 1;
            _txtPrefix.Text = "PC-";
            _cboPadding.SelectedIndex = 0;
            _nudStartNumber.Value = Math.Clamp(nextIndex, 1, 990);
            _nudEndNumber.Value = Math.Clamp(nextIndex + 9, 1, 999);
            _txtSubnetPrefix.Text = "192.168.1";
            _nudStartOctet.Value = Math.Clamp(100 + nextIndex, 1, 240);
        }

        private int ResolvePadDigits() => _cboPadding.SelectedIndex switch
        {
            0 => 2,
            1 => 3,
            _ => 0
        };

        private void UpdatePreview()
        {
            try
            {
                int zoneId = _cboZone.SelectedValue is int id ? id : (_zones.FirstOrDefault()?.ZoneId ?? 0);
                var plan = BuildStationBatchPlan(
                    _txtPrefix.Text,
                    (int)_nudStartNumber.Value,
                    (int)_nudEndNumber.Value,
                    ResolvePadDigits(),
                    zoneId,
                    _txtSubnetPrefix.Text,
                    (int)_nudStartOctet.Value,
                    _cboStatus.SelectedItem?.ToString() ?? "Available");

                string zoneName = _zones.FirstOrDefault(z => z.ZoneId == zoneId)?.ZoneName ?? $"Zone {zoneId}";
                var first = plan.First();
                var last = plan.Last();
                _txtPreview.ForeColor = UiThemeHelper.TextPrimary;
                _txtPreview.Text =
                    $"Tổng cộng: {plan.Count} máy vào [{zoneName}]\r\n" +
                    $"Đầu tiên: {first.StationName} ({first.IpAddress})\r\n" +
                    $"Cuối cùng: {last.StationName} ({last.IpAddress}) — Trạng thái: {first.Status}";
                _btnConfirm.Enabled = _zones.Count > 0;
            }
            catch (Exception ex)
            {
                _txtPreview.ForeColor = UiThemeHelper.StatusMaintenance;
                _txtPreview.Text = ex.Message;
                _btnConfirm.Enabled = false;
            }
        }

        private void BtnConfirm_Click(object? sender, EventArgs e)
        {
            try
            {
                int zoneId = _cboZone.SelectedValue is int id ? id : 0;
                var plan = BuildStationBatchPlan(
                    _txtPrefix.Text,
                    (int)_nudStartNumber.Value,
                    (int)_nudEndNumber.Value,
                    ResolvePadDigits(),
                    zoneId,
                    _txtSubnetPrefix.Text,
                    (int)_nudStartOctet.Value,
                    _cboStatus.SelectedItem?.ToString() ?? "Available");

                InsertResult = ExecuteBatchInsert(_dbStation, plan);

                string summary = $"Đã thêm thành công {InsertResult.CreatedCount}/{plan.Count} máy trạm vào cơ sở dữ liệu.";
                if (InsertResult.SkippedNames.Count > 0)
                {
                    summary += $"\nBỏ qua {InsertResult.SkippedNames.Count} máy đã tồn tại: {string.Join(", ", InsertResult.SkippedNames.Take(10))}";
                    if (InsertResult.SkippedNames.Count > 10)
                        summary += "...";
                }

                MessageBox.Show(summary, "Thêm hàng loạt máy trạm", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = InsertResult.CreatedCount > 0 ? DialogResult.OK : DialogResult.Cancel;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Dữ liệu không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static List<ComputerStation> BuildStationBatchPlan(
            string prefix,
            int startNumber,
            int endNumber,
            int padDigits,
            int zoneId,
            string ipSubnetPrefix,
            int startLastOctet,
            string status = "Available")
        {
            if (zoneId <= 0)
                throw new ArgumentException("Vui lòng tạo ít nhất 1 Khu vực / Dàn máy trước khi thêm máy trạm.", nameof(zoneId));

            string cleanPrefix = (prefix ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cleanPrefix) || cleanPrefix.Length > 20)
                throw new ArgumentException("Tiền tố tên máy không được để trống và tối đa 20 ký tự (VD: PC-, VIP-).", nameof(prefix));

            if (startNumber < 1 || endNumber < startNumber)
                throw new ArgumentException("Dãy số máy không hợp lệ (số bắt đầu phải >= 1 và <= số kết thúc).", nameof(endNumber));

            int count = endNumber - startNumber + 1;
            if (count > 100)
                throw new ArgumentException("Mỗi lượt chỉ hỗ trợ thêm tối đa 100 máy trạm.", nameof(endNumber));

            string cleanSubnet = (ipSubnetPrefix ?? string.Empty).Trim().TrimEnd('.');
            if (!SubnetPrefixRegex.IsMatch(cleanSubnet))
                throw new ArgumentException("Dải IP 3 octet đầu không hợp lệ (ví dụ: 192.168.1).", nameof(ipSubnetPrefix));

            if (startLastOctet < 1 || startLastOctet > 254)
                throw new ArgumentException("Octet cuối bắt đầu phải nằm trong khoảng 1 đến 254.", nameof(startLastOctet));

            if (startLastOctet + count - 1 > 254)
                throw new ArgumentException($"Dải IP vượt quá .254 (cần {count} địa chỉ từ .{startLastOctet} đến .{startLastOctet + count - 1}).", nameof(startLastOctet));

            string normalizedStatus = string.Equals(status, "Maintenance", StringComparison.OrdinalIgnoreCase)
                ? "Maintenance"
                : "Available";

            var result = new List<ComputerStation>(count);
            for (int i = 0; i < count; i++)
            {
                int number = startNumber + i;
                string numText = padDigits switch
                {
                    2 => number.ToString("D2"),
                    3 => number.ToString("D3"),
                    _ => number.ToString()
                };

                result.Add(new ComputerStation
                {
                    StationName = $"{cleanPrefix}{numText}",
                    ZoneId = zoneId,
                    IpAddress = $"{cleanSubnet}.{startLastOctet + i}",
                    Status = normalizedStatus
                });
            }

            return result;
        }

        public static BatchStationInsertResult ExecuteBatchInsert(DBStation dbStation, IReadOnlyList<ComputerStation> plan)
        {
            if (dbStation is null) throw new ArgumentNullException(nameof(dbStation));
            if (plan is null) throw new ArgumentNullException(nameof(plan));

            var summary = new BatchStationInsertResult();
            foreach (var station in plan)
            {
                if (dbStation.IsStationNameExists(station.StationName, 0))
                {
                    summary.SkippedNames.Add(station.StationName);
                    continue;
                }

                if (dbStation.Add(station))
                {
                    summary.CreatedCount++;
                    summary.CreatedNames.Add(station.StationName);
                }
                else
                {
                    summary.SkippedNames.Add(station.StationName);
                }
            }

            return summary;
        }
    }
}
