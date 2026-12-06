using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Hộp thoại Xem/In biên lai nạp ví: tách rõ tiền mặt thực thu, tiền khuyến mãi tặng,
    /// tổng vào ví và số dư mới. Giao diện Light/Slate đồng bộ với các form Đợt 5.
    /// </summary>
    public class FormDepositReceiptDialog : Form
    {
        private const int ReceiptWidth = 42;
        private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

        private readonly string _receiptText;

        public string ReceiptText => _receiptText;

        public FormDepositReceiptDialog(
            string username,
            string fullName,
            string paymentMethod,
            decimal cashAmount,
            decimal bonusAmount,
            decimal bonusPercent,
            decimal balanceAfter,
            string cashierLabel)
        {
            _receiptText = BuildReceiptText(username, fullName, paymentMethod, cashAmount,
                bonusAmount, bonusPercent, balanceAfter, cashierLabel, DateTime.Now);

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            var profile = CenterProfileService.Current;
            Text = $"Biên lai nạp ví - {profile.DisplayCenterName}";
            ClientSize = new Size(440, 520);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(241, 245, 249);

            var txt = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 10F),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(15, 23, 42),
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(15, 15),
                Size = new Size(410, 440),
                Text = _receiptText
            };
            txt.Select(0, 0);

            var btnPrint = MakeButton("In biên lai", new Point(15, 468), UiThemeHelper.AccentBlue);
            btnPrint.Click += (s, e) => PrintReceipt();

            var btnCopy = MakeButton("Sao chép", new Point(160, 468), UiThemeHelper.SurfaceWhite);
            UiThemeHelper.StyleSecondaryButton(btnCopy);
            btnCopy.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(_receiptText);
                    btnCopy.Text = "Đã sao chép";
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Không thể sao chép biên lai: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            var btnClose = MakeButton("Đóng", new Point(305, 468), UiThemeHelper.SurfaceWhite);
            UiThemeHelper.StyleSecondaryButton(btnClose);
            btnClose.DialogResult = DialogResult.OK;

            Controls.AddRange(new Control[] { txt, btnPrint, btnCopy, btnClose });
            AcceptButton = btnClose;
            CancelButton = btnClose;
            UiThemeHelper.ApplyAppIcon(this);
        }

        private static Button MakeButton(string text, Point location, Color back) => new()
        {
            Text = text,
            Location = location,
            Size = new Size(120, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };

        /// <summary>Dựng nội dung biên lai dạng text (static để dễ viết unit test).</summary>
        public static string BuildReceiptText(
            string username,
            string fullName,
            string paymentMethod,
            decimal cashAmount,
            decimal bonusAmount,
            decimal bonusPercent,
            decimal balanceAfter,
            string cashierLabel,
            DateTime time)
        {
            var profile = CenterProfileService.Current;
            string line = new('-', ReceiptWidth);
            var sb = new StringBuilder();
            sb.AppendLine(Center(profile.DisplayCenterName.ToUpperInvariant()));
            if (!string.IsNullOrWhiteSpace(profile.BranchName))
                sb.AppendLine(Center(profile.DisplayBranchName.ToUpperInvariant()));
            sb.AppendLine(Center("BIÊN LAI NẠP VÍ HỘI VIÊN"));
            sb.AppendLine(line);
            sb.AppendLine(Row("Thời gian", time.ToString("dd/MM/yyyy HH:mm", ViCulture)));
            sb.AppendLine(Row("Thu ngân", cashierLabel));
            sb.AppendLine(Row("Tài khoản", username));
            sb.AppendLine(Row("Họ tên", fullName));
            sb.AppendLine(Row("Hình thức", paymentMethod));
            sb.AppendLine(line);
            sb.AppendLine(Row("Tiền mặt thực thu", Money(cashAmount)));
            string bonusLabel = bonusAmount > 0 && bonusPercent > 0
                ? $"Khuyến mãi tặng ({bonusPercent:0.##}%)"
                : "Khuyến mãi tặng";
            sb.AppendLine(Row(bonusLabel, Money(bonusAmount)));
            sb.AppendLine(line);
            sb.AppendLine(Row("TỔNG VÀO VÍ", Money(cashAmount + bonusAmount)));
            sb.AppendLine(Row("SỐ DƯ MỚI", Money(balanceAfter)));
            sb.AppendLine(line);
            sb.AppendLine(Center("Tiền khuyến mãi không tính là doanh thu."));
            sb.AppendLine(Center("Cảm ơn quý khách!"));
            return sb.ToString();
        }

        private static string Money(decimal value) => value.ToString("N0", ViCulture) + " VNĐ";

        private static string Center(string text) =>
            text.Length >= ReceiptWidth ? text : new string(' ', (ReceiptWidth - text.Length) / 2) + text;

        private static string Row(string label, string value)
        {
            int space = ReceiptWidth - label.Length - value.Length;
            return space >= 1 ? label + new string(' ', space) + value : label + " " + value;
        }

        private void PrintReceipt()
        {
            try
            {
                using var doc = new PrintDocument { DocumentName = $"Bien lai nap vi {CenterProfileService.Current.DisplayCenterName}" };
                doc.PrintPage += (s, e) =>
                {
                    using var font = new Font("Consolas", 10F);
                    e.Graphics!.DrawString(_receiptText, font, Brushes.Black, e.MarginBounds);
                };
                using var preview = new PrintPreviewDialog { Document = doc, Width = 800, Height = 700 };
                preview.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể in biên lai: {ex.Message}", "Lỗi in", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
