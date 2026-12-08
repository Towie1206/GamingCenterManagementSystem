using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>Xem trước, in và lưu mẫu hóa đơn nhiệt POS 80 mm của quầy dịch vụ và chốt phiên chơi.</summary>
    public class FormPosThermalReceiptDialog : Form
    {
        private readonly TextBox _txtReceipt;
        private readonly string _defaultFileName;
        private string[] _printLines = Array.Empty<string>();
        private int _printLineIndex;

        public string ReceiptText => _txtReceipt.Text;

        public FormPosThermalReceiptDialog(
            string invoiceNumber, string customerOrStation, string cashierName,
            List<ReceiptItem> items, decimal? vatPercent = null)
        {
            var profile = CenterProfileService.Current;
            decimal effectiveVat = vatPercent ?? profile.DefaultVatPercent;
            string receipt = ThermalReceiptFormatter.FormatReceipt(
                profile.ReceiptHeader, invoiceNumber, customerOrStation, cashierName, items, effectiveVat);
            string fileNumber = string.Join("_", (invoiceNumber ?? string.Empty).Split(Path.GetInvalidFileNameChars()));
            _defaultFileName = $"HoaDon_{fileNumber}.txt";

            _txtReceipt = BuildLayout(
                windowTitle: $"Hóa đơn nhiệt POS 80 mm - {invoiceNumber}",
                headerBanner: "MẪU IN HÓA ĐƠN NHIỆT POS 80 MM",
                contentText: "MẪU HÓA ĐƠN F&B (TẠM TÍNH)" + Environment.NewLine + receipt);
        }

        public FormPosThermalReceiptDialog(
            SessionCloseResult closeResult,
            IEnumerable<SessionServiceDetail>? sessionServices,
            string? cashierName,
            decimal? vatPercent = null)
        {
            ArgumentNullException.ThrowIfNull(closeResult);

            var profile = CenterProfileService.Current;
            string receipt = ThermalReceiptFormatter.FormatSessionReceipt(
                closeResult, sessionServices, cashierName, profile, vatPercent);
            string invoiceNumber = closeResult.SessionId > 0
                ? $"HD-{closeResult.SessionId:D6}"
                : $"HD-{closeResult.EndTime:yyyyMMddHHmmss}";
            string fileNumber = string.Join("_", invoiceNumber.Split(Path.GetInvalidFileNameChars()));
            _defaultFileName = $"HoaDonPhien_{fileNumber}.txt";

            _txtReceipt = BuildLayout(
                windowTitle: $"Hóa đơn thanh toán POS 80 mm - {closeResult.StationName} ({invoiceNumber})",
                headerBanner: $"HÓA ĐƠN THANH TOÁN PHIÊN CHƠI — {closeResult.StationName}",
                contentText: receipt);
        }

        private TextBox BuildLayout(string windowTitle, string headerBanner, string contentText)
        {
            Text = windowTitle;
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(470, 580);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = UiThemeHelper.CanvasLight;
            ForeColor = UiThemeHelper.TextPrimary;

            var title = new Label
            {
                Text = headerBanner,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = UiThemeHelper.AccentBlue,
                Dock = DockStyle.Top,
                Height = 38,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var txtReceipt = new TextBox
            {
                Name = "txtReceipt",
                AccessibleName = "Nội dung hóa đơn",
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Consolas", 9.5f),
                Text = contentText
            };

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(8)
            };

            var close = new Button
            {
                Name = "btnCloseReceipt",
                Text = "Đóng",
                AutoSize = true,
                Height = 32,
                DialogResult = DialogResult.Cancel
            };
            UiThemeHelper.StyleSecondaryButton(close);

            var print = new Button
            {
                Name = "btnPrintReceipt",
                Text = "In hóa đơn",
                AutoSize = true,
                Height = 32
            };
            UiThemeHelper.StyleSecondaryButton(print);
            print.Click += PrintReceipt;

            var save = new Button
            {
                Name = "btnSaveReceipt",
                Text = "Lưu hóa đơn (.txt)",
                AutoSize = true,
                Height = 32
            };
            UiThemeHelper.StylePrimaryButton(save);
            save.Click += SaveReceipt;

            close.Click += (_, _) => Close();
            CancelButton = close;
            actions.Controls.Add(close);
            actions.Controls.Add(print);
            actions.Controls.Add(save);
            Controls.Add(txtReceipt);
            Controls.Add(title);
            Controls.Add(actions);
            UiThemeHelper.StyleSecondaryForm(this);
            return txtReceipt;
        }

        private void SaveReceipt(object? sender, EventArgs e)
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Lưu hóa đơn nhiệt",
                Filter = "Tệp văn bản (*.txt)|*.txt",
                DefaultExt = "txt",
                FileName = _defaultFileName
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                File.WriteAllText(dialog.FileName, _txtReceipt.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show(this, "Đã lưu hóa đơn.", "Hóa đơn POS", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"Không thể lưu hóa đơn. {ex.Message}", "Hóa đơn POS",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PrintReceipt(object? sender, EventArgs e)
        {
            _printLines = _txtReceipt.Text.Replace("\r\n", "\n").Split('\n');
            _printLineIndex = 0;

            using var printDoc = new PrintDocument { DocumentName = _defaultFileName };
            printDoc.PrintPage += PrintDocument_PrintPage;

            using var preview = new PrintPreviewDialog
            {
                Document = printDoc,
                Width = 520,
                Height = 640,
                StartPosition = FormStartPosition.CenterParent,
                Text = "Xem trước bản in hóa đơn POS 80mm"
            };
            UiThemeHelper.ApplyAppIcon(preview);

            try
            {
                preview.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Không thể mở xem trước bản in. {ex.Message}", "In hóa đơn POS",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void PrintDocument_PrintPage(object? sender, PrintPageEventArgs e)
        {
            if (e.Graphics == null) return;

            using var font = new Font("Consolas", 9.5f, FontStyle.Regular);
            float lineHeight = font.GetHeight(e.Graphics) + 2f;
            float left = e.MarginBounds.Left;
            float y = e.MarginBounds.Top;

            while (_printLineIndex < _printLines.Length)
            {
                if (y + lineHeight > e.MarginBounds.Bottom)
                {
                    e.HasMorePages = true;
                    return;
                }

                e.Graphics.DrawString(_printLines[_printLineIndex], font, Brushes.Black, left, y);
                y += lineHeight;
                _printLineIndex++;
            }

            e.HasMorePages = false;
            _printLineIndex = 0;
        }
    }
}
