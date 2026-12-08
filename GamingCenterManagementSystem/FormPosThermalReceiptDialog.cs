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
    /// <summary>Preview, print, and save 80mm POS thermal receipts for F&amp;B orders and session checkouts.</summary>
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
            _defaultFileName = $"Receipt_{fileNumber}.txt";

            _txtReceipt = BuildLayout(
                windowTitle: $"POS 80mm Thermal Receipt - {invoiceNumber}",
                headerBanner: "POS 80MM THERMAL RECEIPT PREVIEW",
                contentText: "F&B RECEIPT PREVIEW (PROFORMA)" + Environment.NewLine + receipt);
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
                ? $"INV-{closeResult.SessionId:D6}"
                : $"INV-{closeResult.EndTime:yyyyMMddHHmmss}";
            string fileNumber = string.Join("_", invoiceNumber.Split(Path.GetInvalidFileNameChars()));
            _defaultFileName = $"SessionReceipt_{fileNumber}.txt";

            _txtReceipt = BuildLayout(
                windowTitle: $"POS 80mm Checkout Receipt - {closeResult.StationName} ({invoiceNumber})",
                headerBanner: $"SESSION CHECKOUT RECEIPT - {closeResult.StationName}",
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
                AccessibleName = "Receipt content",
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
                Text = "Close",
                AutoSize = true,
                Height = 32,
                DialogResult = DialogResult.Cancel
            };
            UiThemeHelper.StyleSecondaryButton(close);

            var print = new Button
            {
                Name = "btnPrintReceipt",
                Text = "Print Receipt",
                AutoSize = true,
                Height = 32
            };
            UiThemeHelper.StyleSecondaryButton(print);
            print.Click += PrintReceipt;

            var save = new Button
            {
                Name = "btnSaveReceipt",
                Text = "Save Receipt (.txt)",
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
                Title = "Save Thermal Receipt",
                Filter = "Text Files (*.txt)|*.txt",
                DefaultExt = "txt",
                FileName = _defaultFileName
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                File.WriteAllText(dialog.FileName, _txtReceipt.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show(this, "Receipt saved successfully.", "POS Receipt", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"Unable to save receipt. {ex.Message}", "POS Receipt",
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
                Text = "POS 80mm Receipt Print Preview"
            };
            UiThemeHelper.ApplyAppIcon(preview);

            try
            {
                preview.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Unable to open print preview. {ex.Message}", "Print POS Receipt",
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
