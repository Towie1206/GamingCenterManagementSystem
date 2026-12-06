using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Hộp thoại hiển thị và xuất biên bản cơ cấu giải thưởng phục vụ lễ trao giải tại Master Game — Cơ sở Hà Nội.
    /// </summary>
    public class FormTournamentPrizeReportDialog : Form
    {
        private readonly DBTournament _dbTournament;
        private readonly int _tournamentId;
        private readonly decimal _prizePool;
        private readonly TextBox _txtReport = new();
        private readonly Button _btnSaveFile = new();
        private readonly Button _btnClose = new();

        public FormTournamentPrizeReportDialog(DBTournament dbTournament, int tournamentId, decimal prizePool)
        {
            _dbTournament = dbTournament ?? throw new ArgumentNullException(nameof(dbTournament));
            _tournamentId = tournamentId;
            _prizePool = prizePool;

            Text = $"Biên Bản Trao Giải {CenterProfileService.Current.DisplayCenterName} - Giải đấu #{tournamentId}";
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(640, 500);
            MinimumSize = new Size(560, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = UiThemeHelper.CanvasLight;
            ForeColor = UiThemeHelper.TextPrimary;
            Font = new Font("Segoe UI", 9.5f);

            InitializeLayout();
            UiThemeHelper.StyleSecondaryForm(this);
            UiThemeHelper.StylePrimaryButton(_btnSaveFile);
            UiThemeHelper.StyleSecondaryButton(_btnClose);
            LoadReport();
        }

        private void InitializeLayout()
        {
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = UiThemeHelper.HeaderDark,
                Padding = new Padding(18, 10, 18, 8)
            };

            var lblTitle = new Label
            {
                Text = $"BIÊN BẢN CƠ CẤU GIẢI THƯỞNG — {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()}",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(250, 204, 21),
                AutoSize = true,
                Location = new Point(18, 10)
            };

            var lblSubtitle = new Label
            {
                Text = CenterProfileService.Current.FullVenueLabel.ToUpperInvariant(),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = Color.FromArgb(203, 213, 225),
                AutoSize = true,
                Location = new Point(19, 38)
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);

            _txtReport.Name = "txtReport";
            _txtReport.Dock = DockStyle.Fill;
            _txtReport.Multiline = true;
            _txtReport.ReadOnly = true;
            _txtReport.ScrollBars = ScrollBars.Vertical;
            _txtReport.BorderStyle = BorderStyle.FixedSingle;
            _txtReport.BackColor = UiThemeHelper.SurfaceWhite;
            _txtReport.ForeColor = UiThemeHelper.TextPrimary;
            _txtReport.Font = new Font("Consolas", 10f);

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Size = new Size(640, 58),
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(16, 10, 16, 10)
            };

            _btnSaveFile.Name = "btnSaveFile";
            _btnSaveFile.Text = "Lưu Tệp Văn Bản (.txt)";
            _btnSaveFile.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnSaveFile.Size = new Size(190, 36);
            _btnSaveFile.Location = new Point(16, 11);
            _btnSaveFile.Click += BtnSaveFile_Click;

            _btnClose.Name = "btnClose";
            _btnClose.Text = "Đóng";
            _btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnClose.Size = new Size(96, 36);
            _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnClose.Location = new Point(pnlBottom.Width - 112, 11);
            _btnClose.DialogResult = DialogResult.Cancel;
            _btnClose.Click += (_, _) => Close();
            CancelButton = _btnClose;

            pnlBottom.Controls.Add(_btnSaveFile);
            pnlBottom.Controls.Add(_btnClose);

            // Lưu ý: giữ _txtReport truy cập trực tiếp ở Controls hoặc qua pnlContent?
            // Để tương thích với mọi unit test tìm TextBox trực tiếp trong Controls.OfType<TextBox>() hoặc đệ quy,
            // đặt _txtReport trực tiếp trên form với Padding.
            Controls.Add(_txtReport);
            Controls.Add(pnlHeader);
            Controls.Add(pnlBottom);
        }

        private void LoadReport()
        {
            try
            {
                _txtReport.Text = _dbTournament.GeneratePrizeReport(_tournamentId, _prizePool);
            }
            catch (Exception ex)
            {
                _txtReport.Text = $"Lỗi tạo báo cáo giải thưởng: {ex.Message}";
            }
        }

        private void BtnSaveFile_Click(object? sender, EventArgs e)
        {
            using var sfd = new SaveFileDialog
            {
                Filter = "Text Files (*.txt)|*.txt",
                FileName = $"BienBanTraoGiai_MasterGame_Tournament_{_tournamentId}.txt"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                File.WriteAllText(sfd.FileName, _txtReport.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show(this, "Lưu biên bản giải đấu thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
