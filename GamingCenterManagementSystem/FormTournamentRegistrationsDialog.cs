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
    /// <summary>
    /// Hộp thoại Admin quản lý danh sách hội viên/đội đăng ký giải đấu cộng đồng,
    /// phát popup quảng bá trực tiếp tới máy trạm và tự động xếp cặp đấu Vòng 1.
    /// </summary>
    public class FormTournamentRegistrationsDialog : Form
    {
        private readonly DBTournament _dbTournament;
        private readonly Tournament _tournament;
        private readonly DataGridView _dgvRegistrations = new();
        private readonly TextBox _txtPromoNote = new();
        private readonly TextBox _txtWalkInTeam = new();
        private readonly TextBox _txtWalkInPhone = new();
        private readonly Label _lblSummary = new();
        private readonly Label _lblFeedback = new();

        private List<TournamentRegistration> _registrations = new();
        private Action<int>? _onRegistrationChangedHandler;

        public bool MatchesCreated { get; private set; }

        public FormTournamentRegistrationsDialog(DBTournament dbTournament, Tournament tournament)
        {
            _dbTournament = dbTournament ?? throw new ArgumentNullException(nameof(dbTournament));
            _tournament = tournament ?? throw new ArgumentNullException(nameof(tournament));

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Text = $"Danh sách đăng ký giải đấu — {_tournament.Title}";
            ClientSize = new Size(920, 620);
            MinimumSize = new Size(840, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiThemeHelper.CanvasLight;
            Font = new Font("Segoe UI", 9F);

            BuildLayout();
            UiThemeHelper.StyleSecondaryForm(this);
            LoadRegistrations();

            _onRegistrationChangedHandler = tid =>
            {
                if (tid != _tournament.TournamentId || IsDisposed || !IsHandleCreated) return;
                try { BeginInvoke(new Action(LoadRegistrations)); } catch { }
            };
            TournamentCommunityHub.OnRegistrationChanged += _onRegistrationChangedHandler;
            FormClosed += (s, e) =>
            {
                if (_onRegistrationChangedHandler != null)
                    TournamentCommunityHub.OnRegistrationChanged -= _onRegistrationChangedHandler;
            };
        }

        private void BuildLayout()
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");

            // 1. Header bar
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = UiThemeHelper.HeaderDark,
                Padding = new Padding(18, 10, 18, 10)
            };

            var lblTitle = new Label
            {
                Text = $"DANH SÁCH ĐĂNG KÝ — {_tournament.Title.ToUpperInvariant()}",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(18, 10),
                Size = new Size(880, 24),
                AutoEllipsis = true
            };

            var lblSub = new Label
            {
                Text = $"Bộ môn: {_tournament.GameTitle}  |  Thể thức: {_tournament.FormatType}  |  Quỹ thưởng: {_tournament.PrizePool.ToString("N0", vi)} VNĐ  |  Trạng thái: {_tournament.Status}",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(18, 38),
                Size = new Size(880, 20),
                AutoEllipsis = true
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);

            // 2. Promo broadcast bar
            var pnlPromo = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(16, 10, 16, 10)
            };

            var lblPromoLabel = new Label
            {
                Text = "Thông điệp quảng bá máy trạm:",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                Location = new Point(16, 19),
                AutoSize = true
            };

            _txtPromoNote.Name = "txtPromoNote";
            _txtPromoNote.Location = new Point(206, 15);
            _txtPromoNote.Size = new Size(490, 25);
            _txtPromoNote.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _txtPromoNote.PlaceholderText = $"VD: Giải {_tournament.GameTitle} sắp khởi tranh, đăng ký ngay nhận thưởng lớn!";

            var btnBroadcast = new Button
            {
                Name = "btnBroadcastPromo",
                Text = "Phát quảng bá tới máy trạm",
                Location = new Point(708, 12),
                Size = new Size(194, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StylePrimaryButton(btnBroadcast);
            btnBroadcast.Click += (s, e) =>
            {
                if (!string.Equals(_tournament.Status, "Upcoming", StringComparison.OrdinalIgnoreCase))
                {
                    SetFeedback("Chỉ có thể quảng bá mở đăng ký cho giải đang ở trạng thái Upcoming.", isError: true);
                    return;
                }

                TournamentCommunityHub.BroadcastPromotion(_tournament, _txtPromoNote.Text);
                SetFeedback($"Đã phát popup quảng bá giải '{_tournament.Title}' tới toàn bộ máy trạm đang hoạt động.", isError: false);
            };

            pnlPromo.Controls.AddRange(new Control[] { lblPromoLabel, _txtPromoNote, btnBroadcast });

            // 3. Bottom action bar + walk-in quick add
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 116,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(16, 10, 16, 10)
            };

            var lblWalkIn = new Label
            {
                Text = "Đăng ký tại quầy — Tên đội:",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                Location = new Point(16, 14),
                AutoSize = true
            };

            _txtWalkInTeam.Name = "txtWalkInTeam";
            _txtWalkInTeam.Location = new Point(182, 11);
            _txtWalkInTeam.Size = new Size(210, 24);
            _txtWalkInTeam.PlaceholderText = "Nhập tên đội đăng ký tại quầy...";

            var lblPhone = new Label
            {
                Text = "SĐT:",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                Location = new Point(402, 14),
                AutoSize = true
            };

            _txtWalkInPhone.Name = "txtWalkInPhone";
            _txtWalkInPhone.Location = new Point(438, 11);
            _txtWalkInPhone.Size = new Size(130, 24);
            _txtWalkInPhone.PlaceholderText = "09xxxxxxxx";

            var btnAddWalkIn = new Button
            {
                Name = "btnAddWalkIn",
                Text = "Thêm đội tại quầy",
                Location = new Point(578, 9),
                Size = new Size(146, 28),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StyleSecondaryButton(btnAddWalkIn);
            btnAddWalkIn.Click += BtnAddWalkIn_Click;

            _lblSummary.Name = "lblSummary";
            _lblSummary.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _lblSummary.ForeColor = UiThemeHelper.TextSecondary;
            _lblSummary.Location = new Point(734, 14);
            _lblSummary.Size = new Size(170, 20);
            _lblSummary.TextAlign = ContentAlignment.MiddleRight;
            _lblSummary.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            var btnApprove = new Button
            {
                Name = "btnApproveReg",
                Text = "Duyệt đội",
                Location = new Point(16, 48),
                Size = new Size(110, 32),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                BackColor = UiThemeHelper.StatusAvailable,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnApprove.FlatAppearance.BorderSize = 0;
            btnApprove.Click += (s, e) => UpdateSelectedStatus("Approved");

            var btnReject = new Button
            {
                Name = "btnRejectReg",
                Text = "Hủy đội",
                Location = new Point(134, 48),
                Size = new Size(96, 32),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StyleDangerButton(btnReject);
            btnReject.Click += (s, e) => UpdateSelectedStatus("Cancelled");

            var btnAutoPair = new Button
            {
                Name = "btnCreateRound1FromRegs",
                Text = "Tạo cặp đấu Vòng 1 từ DS ĐK",
                Location = new Point(242, 48),
                Size = new Size(218, 32),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            UiThemeHelper.StylePrimaryButton(btnAutoPair);
            btnAutoPair.Click += BtnAutoPair_Click;

            var btnClose = new Button
            {
                Name = "btnClose",
                Text = "Đóng",
                Location = new Point(806, 48),
                Size = new Size(96, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                DialogResult = DialogResult.OK
            };
            UiThemeHelper.StyleSecondaryButton(btnClose);
            btnClose.Click += (s, e) => Close();
            CancelButton = btnClose;

            _lblFeedback.Name = "lblFeedback";
            _lblFeedback.Location = new Point(16, 86);
            _lblFeedback.Size = new Size(884, 22);
            _lblFeedback.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);
            _lblFeedback.ForeColor = UiThemeHelper.TextSecondary;
            _lblFeedback.Text = "Hội viên đăng nhập tại máy trạm sẽ tự động thấy giải đang mở và có thể gửi đăng ký trực tiếp.";

            pnlBottom.Controls.AddRange(new Control[]
            {
                lblWalkIn, _txtWalkInTeam, lblPhone, _txtWalkInPhone, btnAddWalkIn, _lblSummary,
                btnApprove, btnReject, btnAutoPair, btnClose, _lblFeedback
            });

            // 4. Center DataGridView
            var pnlCenter = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 12, 16, 12),
                BackColor = UiThemeHelper.CanvasLight
            };

            _dgvRegistrations.Name = "dgvRegistrations";
            _dgvRegistrations.Dock = DockStyle.Fill;
            _dgvRegistrations.ReadOnly = true;
            _dgvRegistrations.AllowUserToAddRows = false;
            _dgvRegistrations.AllowUserToDeleteRows = false;
            _dgvRegistrations.MultiSelect = false;
            _dgvRegistrations.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            pnlCenter.Controls.Add(_dgvRegistrations);

            Controls.Add(pnlCenter);
            Controls.Add(pnlBottom);
            Controls.Add(pnlPromo);
            Controls.Add(pnlHeader);
        }

        private void LoadRegistrations()
        {
            _registrations = _dbTournament.GetRegistrationsByTournament(_tournament.TournamentId);
            _dgvRegistrations.DataSource = _registrations.Select(r => new
            {
                MaDK = r.RegistrationId,
                TenDoi = r.TeamName,
                HoiVien = $"{r.PlayerFullName} ({r.Username})",
                SoDienThoai = string.IsNullOrWhiteSpace(r.ContactPhone) ? "-" : r.ContactPhone,
                GhiChu = string.IsNullOrWhiteSpace(r.Note) ? "-" : r.Note,
                TrangThai = r.Status switch
                {
                    "Approved" => "Đã duyệt",
                    "Cancelled" => "Đã hủy",
                    _ => "Chờ duyệt"
                },
                ThoiGian = r.RegisteredAt.ToString("dd/MM/yyyy HH:mm")
            }).ToList();

            SetHeader("MaDK", "Mã ĐK", 55);
            SetHeader("TenDoi", "Tên đội / Nickname", 135);
            SetHeader("HoiVien", "Hội viên đăng ký", 145);
            SetHeader("SoDienThoai", "SĐT liên hệ", 95);
            SetHeader("GhiChu", "Ghi chú", 160);
            SetHeader("TrangThai", "Trạng thái", 85);
            SetHeader("ThoiGian", "Thời gian ĐK", 110);

            int active = _registrations.Count(r => !string.Equals(r.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
            int approved = _registrations.Count(r => string.Equals(r.Status, "Approved", StringComparison.OrdinalIgnoreCase));
            _lblSummary.Text = $"Đội hợp lệ: {active} (Đã duyệt: {approved})";
        }

        private void SetHeader(string colName, string text, int fillWeight)
        {
            if (_dgvRegistrations.Columns[colName] is DataGridViewColumn col)
            {
                col.HeaderText = text;
                col.FillWeight = fillWeight;
            }
        }

        private void UpdateSelectedStatus(string newStatus)
        {
            if (_dgvRegistrations.SelectedRows.Count == 0)
            {
                SetFeedback("Vui lòng chọn một đội trong danh sách.", isError: true);
                return;
            }

            int regId = Convert.ToInt32(_dgvRegistrations.SelectedRows[0].Cells["MaDK"].Value);
            if (_dbTournament.UpdateRegistrationStatus(regId, newStatus))
            {
                LoadRegistrations();
                SetFeedback($"Đã cập nhật trạng thái đăng ký #{regId} sang '{newStatus}'.", isError: false);
            }
        }

        private void BtnAddWalkIn_Click(object? sender, EventArgs e)
        {
            string team = _txtWalkInTeam.Text.Trim();
            if (string.IsNullOrWhiteSpace(team))
            {
                SetFeedback("Vui lòng nhập tên đội đăng ký tại quầy.", isError: true);
                _txtWalkInTeam.Focus();
                return;
            }

            try
            {
                _dbTournament.RegisterForTournament(
                    _tournament.TournamentId,
                    null,
                    "walkin",
                    "Đăng ký tại quầy",
                    team,
                    _txtWalkInPhone.Text.Trim(),
                    "Thu ngân ghi nhận trực tiếp tại quầy",
                    initialStatus: "Approved");

                _txtWalkInTeam.Clear();
                _txtWalkInPhone.Clear();
                LoadRegistrations();
                SetFeedback($"Đã thêm đội '{team}' (đã duyệt) vào giải đấu.", isError: false);
            }
            catch (Exception ex)
            {
                SetFeedback(ex.Message, isError: true);
            }
        }

        private void BtnAutoPair_Click(object? sender, EventArgs e)
        {
            try
            {
                var created = _dbTournament.CreateRound1MatchesFromRegistrations(_tournament.TournamentId);
                MatchesCreated = true;
                SetFeedback($"Đã tự động xếp {created.Count} cặp đấu Vòng 1 từ danh sách đăng ký!", isError: false);
                MessageBox.Show(this, $"Đã tạo thành công {created.Count} cặp đấu Vòng 1 cho giải '{_tournament.Title}'!", "Xếp cặp hoàn tất", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                SetFeedback(ex.Message, isError: true);
                MessageBox.Show(this, ex.Message, "Không thể xếp cặp Vòng 1", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SetFeedback(string message, bool isError)
        {
            _lblFeedback.Text = message;
            _lblFeedback.ForeColor = isError ? UiThemeHelper.StatusMaintenance : UiThemeHelper.StatusAvailable;
        }
    }
}
