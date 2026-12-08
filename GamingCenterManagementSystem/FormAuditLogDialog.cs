using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Màn hình tra cứu Nhật ký hệ thống &amp; Bảo mật (Audit Log) dành riêng cho Quản trị viên (Admin).
    /// Hỗ trợ lọc theo nhân viên, loại hành động, mức độ, khoảng ngày và xuất Excel CSV (UTF-8 BOM).
    /// </summary>
    public sealed class FormAuditLogDialog : Form
    {
        private sealed record ActionFilterItem(string Value, string Display)
        {
            public override string ToString() => Display;
        }

        private readonly DBAuditLog _dbAudit;
        private readonly DateTimePicker _dtpFrom = new();
        private readonly DateTimePicker _dtpTo = new();
        private readonly TextBox _txtActor = new();
        private readonly ComboBox _cboAction = new();
        private readonly ComboBox _cboSeverity = new();
        private readonly Button _btnFilter = new();
        private readonly Button _btnReset = new();
        private readonly Button _btnExportCsv = new();
        private readonly Button _btnClose = new();
        private readonly Label _lblCount = new();
        private readonly DataGridView _dgvLogs = new();

        private List<AuditLogEntry> _currentLogs = new();

        public IReadOnlyList<AuditLogEntry> CurrentLogs => _currentLogs;

        public FormAuditLogDialog() : this(new DBAuditLog())
        {
        }

        public FormAuditLogDialog(DBAuditLog dbAudit)
        {
            ArgumentNullException.ThrowIfNull(dbAudit);
            _dbAudit = dbAudit;

            InitializeLayout();
            UiThemeHelper.StyleSecondaryForm(this);
            UiThemeHelper.StylePrimaryButton(_btnFilter);
            UiThemeHelper.StyleSecondaryButton(_btnReset);
            UiThemeHelper.StylePrimaryButton(_btnExportCsv);
            UiThemeHelper.StyleSecondaryButton(_btnClose);

            Load += (_, _) =>
            {
                if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
                {
                    MessageBox.Show(
                        this,
                        "Chỉ tài khoản Quản trị viên (Admin) mới được phép xem Nhật ký hệ thống (Audit Log)!",
                        "Giới hạn phân quyền",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    DialogResult = DialogResult.Cancel;
                    Close();
                    return;
                }
                ReloadLogs();
            };
        }

        private void InitializeLayout()
        {
            Text = "Nhật Ký Hệ Thống & Bảo Mật (Audit Log)";
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1080, 650);
            MinimumSize = new Size(920, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiThemeHelper.CanvasLight;
            Font = new Font("Segoe UI", 9F);

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = UiThemeHelper.HeaderDark
            };
            var lblTitle = new Label
            {
                Text = "NHẬT KÝ HỆ THỐNG & KIỂM SOÁT THAO TÁC NHẠY CẢM (AUDIT LOG)",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(16, 10)
            };
            var lblSub = new Label
            {
                Text = "Ghi nhận tự động đăng nhập, nạp/trừ ví, chốt phiên, thay đổi bảng giá, khóa tài khoản, cấp lại mật khẩu, chốt ca và sao lưu CSDL",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(17, 36)
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);

            var pnlFilters = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(12, 8, 12, 8)
            };

            var lblFrom = new Label { Text = "Từ ngày:", Location = new Point(12, 14), AutoSize = true };
            _dtpFrom.Name = "dtpAuditFrom";
            _dtpFrom.Format = DateTimePickerFormat.Short;
            _dtpFrom.Location = new Point(72, 10);
            _dtpFrom.Width = 115;
            _dtpFrom.Value = DateTime.Today.AddDays(-7);

            var lblTo = new Label { Text = "Đến ngày:", Location = new Point(198, 14), AutoSize = true };
            _dtpTo.Name = "dtpAuditTo";
            _dtpTo.Format = DateTimePickerFormat.Short;
            _dtpTo.Location = new Point(265, 10);
            _dtpTo.Width = 115;
            _dtpTo.Value = DateTime.Today;

            var lblActor = new Label { Text = "Nhân viên / Từ khóa:", Location = new Point(392, 14), AutoSize = true };
            _txtActor.Name = "txtAuditActor";
            _txtActor.Location = new Point(518, 10);
            _txtActor.Width = 175;
            _txtActor.PlaceholderText = "admin, staff01, chi tiết...";

            var lblAction = new Label { Text = "Hành động:", Location = new Point(12, 49), AutoSize = true };
            _cboAction.Name = "cboAuditAction";
            _cboAction.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboAction.Location = new Point(88, 45);
            _cboAction.Width = 230;
            _cboAction.Items.Add(new ActionFilterItem("Tất cả", "Tất cả hành động"));
            foreach (string action in AuditActionType.All)
            {
                _cboAction.Items.Add(new ActionFilterItem(action, $"{AuditActionType.GetDisplayLabel(action)} ({action})"));
            }
            _cboAction.SelectedIndex = 0;

            var lblSeverity = new Label { Text = "Mức độ:", Location = new Point(332, 49), AutoSize = true };
            _cboSeverity.Name = "cboAuditSeverity";
            _cboSeverity.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboSeverity.Location = new Point(392, 45);
            _cboSeverity.Width = 115;
            _cboSeverity.Items.AddRange(new object[] { "Tất cả", "Info", "Warning", "Critical" });
            _cboSeverity.SelectedIndex = 0;

            _btnFilter.Name = "btnAuditFilter";
            _btnFilter.Text = "Lọc nhật ký";
            _btnFilter.Location = new Point(518, 43);
            _btnFilter.Size = new Size(105, 29);
            _btnFilter.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnFilter.Click += (_, _) => ReloadLogs();

            _btnReset.Name = "btnAuditReset";
            _btnReset.Text = "Đặt lại";
            _btnReset.Location = new Point(630, 43);
            _btnReset.Size = new Size(78, 29);
            _btnReset.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnReset.Click += (_, _) =>
            {
                _dtpFrom.Value = DateTime.Today.AddDays(-7);
                _dtpTo.Value = DateTime.Today;
                _txtActor.Clear();
                _cboAction.SelectedIndex = 0;
                _cboSeverity.SelectedIndex = 0;
                ReloadLogs();
            };

            _lblCount.Name = "lblAuditCount";
            _lblCount.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _lblCount.Location = new Point(730, 14);
            _lblCount.Size = new Size(334, 24);
            _lblCount.TextAlign = ContentAlignment.MiddleRight;
            _lblCount.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _lblCount.ForeColor = UiThemeHelper.AccentBlue;
            _lblCount.Text = "0 bản ghi";

            pnlFilters.Controls.AddRange(new Control[]
            {
                lblFrom, _dtpFrom, lblTo, _dtpTo, lblActor, _txtActor,
                lblAction, _cboAction, lblSeverity, _cboSeverity,
                _btnFilter, _btnReset, _lblCount
            });

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(12, 10, 12, 10)
            };

            _btnExportCsv.Name = "btnExportAuditCsv";
            _btnExportCsv.Text = "Xuất Nhật Ký Excel (.csv)";
            _btnExportCsv.Location = new Point(12, 10);
            _btnExportCsv.Size = new Size(195, 36);
            _btnExportCsv.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnExportCsv.Click += (_, _) => ExportCsvFromUi();

            _btnClose.Name = "btnCloseAudit";
            _btnClose.Text = "Đóng";
            _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnClose.Location = new Point(968, 10);
            _btnClose.Size = new Size(100, 36);
            _btnClose.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnClose.DialogResult = DialogResult.Cancel;
            _btnClose.Click += (_, _) => Close();

            pnlBottom.Controls.Add(_btnExportCsv);
            pnlBottom.Controls.Add(_btnClose);

            var pnlGrid = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 8, 12, 8)
            };
            _dgvLogs.Name = "dgvAuditLog";
            _dgvLogs.Dock = DockStyle.Fill;
            _dgvLogs.ReadOnly = true;
            _dgvLogs.AllowUserToAddRows = false;
            _dgvLogs.AllowUserToDeleteRows = false;
            _dgvLogs.MultiSelect = false;
            _dgvLogs.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvLogs.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            pnlGrid.Controls.Add(_dgvLogs);

            Controls.Add(pnlGrid);
            Controls.Add(pnlFilters);
            Controls.Add(pnlBottom);
            Controls.Add(pnlHeader);
            CancelButton = _btnClose;
        }

        public void ReloadLogs()
        {
            if (_dtpFrom.Value.Date > _dtpTo.Value.Date)
            {
                MessageBox.Show(this, "Từ ngày không được sau Đến ngày.", "Khoảng ngày không hợp lệ",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string? action = (_cboAction.SelectedItem as ActionFilterItem)?.Value;
                string? severity = _cboSeverity.SelectedItem?.ToString();
                _currentLogs = _dbAudit.QueryLogs(
                    fromDate: _dtpFrom.Value.Date,
                    toDate: _dtpTo.Value.Date,
                    actorKeyword: _txtActor.Text,
                    actionType: action,
                    severity: severity);

                _dgvLogs.DataSource = _currentLogs.Select(x => new
                {
                    MaLog = x.AuditId,
                    ThoiGian = x.CreatedAt.ToString("dd/MM/yyyy HH:mm:ss"),
                    TaiKhoan = x.ActorUsername,
                    VaiTro = x.ActorRole,
                    HanhDong = AuditActionType.GetDisplayLabel(x.ActionType),
                    MucDo = x.Severity,
                    DoiTuong = string.IsNullOrEmpty(x.TargetEntity) ? "--" : $"{x.TargetEntity}{(string.IsNullOrEmpty(x.TargetId) ? "" : $" #{x.TargetId}")}",
                    ChiTiet = x.Details
                }).ToList();

                SetHeader("MaLog", "Mã", 45);
                SetHeader("ThoiGian", "Thời gian", 125);
                SetHeader("TaiKhoan", "Tài khoản", 90);
                SetHeader("VaiTro", "Vai trò", 70);
                SetHeader("HanhDong", "Hành động", 145);
                SetHeader("MucDo", "Mức độ", 70);
                SetHeader("DoiTuong", "Đối tượng", 110);
                SetHeader("ChiTiet", "Chi tiết thao tác", 280);

                foreach (DataGridViewRow row in _dgvLogs.Rows)
                {
                    string sev = row.Cells["MucDo"].Value?.ToString() ?? string.Empty;
                    if (string.Equals(sev, "Critical", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 242, 242);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
                    }
                    else if (string.Equals(sev, "Warning", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(255, 247, 237);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(154, 52, 18);
                    }
                }

                int crit = _currentLogs.Count(x => string.Equals(x.Severity, "Critical", StringComparison.OrdinalIgnoreCase));
                int warn = _currentLogs.Count(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase));
                _lblCount.Text = $"Hiển thị {_currentLogs.Count} bản ghi (Critical: {crit} | Warning: {warn})";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Lỗi tải Nhật ký hệ thống: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetHeader(string colName, string header, float fillWeight)
        {
            if (_dgvLogs.Columns[colName] is DataGridViewColumn col)
            {
                col.HeaderText = header;
                col.FillWeight = fillWeight;
            }
        }

        public string ExportCurrentLogsToCsv() => DBAuditLog.ExportToCsv(_currentLogs);

        private void ExportCsvFromUi()
        {
            if (_currentLogs.Count == 0)
            {
                MessageBox.Show(this, "Không có dữ liệu nhật ký để xuất.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Title = "Xuất Nhật ký hệ thống ra tệp Excel CSV",
                Filter = "Excel CSV (*.csv)|*.csv",
                DefaultExt = "csv",
                FileName = $"AuditLog_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                File.WriteAllText(sfd.FileName, ExportCurrentLogsToCsv(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show(this, $"Đã xuất {_currentLogs.Count} dòng nhật ký thành công tại:\n{sfd.FileName}",
                    "Xuất CSV thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"Không thể lưu tệp CSV: {ex.Message}", "Lỗi lưu tệp", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
