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
    /// View/Print wallet top-up receipt dialog separating actual cash received,
    /// promotional bonus, total credited, and updated wallet balance.
    /// </summary>
    public class FormDepositReceiptDialog : Form
    {
        private const int ReceiptWidth = 42;
        private static readonly CultureInfo ViCulture = CultureInfo.InvariantCulture;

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
            Text = $"Wallet Top-Up Receipt - {profile.DisplayCenterName}";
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

            var btnPrint = MakeButton("Print Receipt", new Point(15, 468), UiThemeHelper.AccentBlue);
            btnPrint.Click += (s, e) => PrintReceipt();

            var btnCopy = MakeButton("Copy", new Point(160, 468), UiThemeHelper.SurfaceWhite);
            UiThemeHelper.StyleSecondaryButton(btnCopy);
            btnCopy.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(_receiptText);
                    btnCopy.Text = "Copied";
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Unable to copy receipt: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            var btnClose = MakeButton("Close", new Point(305, 468), UiThemeHelper.SurfaceWhite);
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

        /// <summary>Builds the formatted plain-text receipt (static for unit testing).</summary>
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
            sb.AppendLine(Center("WALLET TOP-UP RECEIPT"));
            sb.AppendLine(line);
            sb.AppendLine(Row("Date/Time", time.ToString("dd/MM/yyyy HH:mm", ViCulture)));
            sb.AppendLine(Row("Cashier", cashierLabel));
            sb.AppendLine(Row("Username", username));
            sb.AppendLine(Row("Full Name", fullName));
            sb.AppendLine(Row("Method", paymentMethod));
            sb.AppendLine(line);
            sb.AppendLine(Row("Cash Received", Money(cashAmount)));
            string bonusLabel = bonusAmount > 0 && bonusPercent > 0
                ? $"Promo Bonus ({bonusPercent:0.##}%)"
                : "Promo Bonus";
            sb.AppendLine(Row(bonusLabel, Money(bonusAmount)));
            sb.AppendLine(line);
            sb.AppendLine(Row("TOTAL CREDITED", Money(cashAmount + bonusAmount)));
            sb.AppendLine(Row("NEW BALANCE", Money(balanceAfter)));
            sb.AppendLine(line);
            sb.AppendLine(Center("Promo bonus is not counted as revenue."));
            sb.AppendLine(Center("Thank you for playing with us!"));
            return sb.ToString();
        }

        private static string Money(decimal value) => value.ToString("N0", ViCulture) + " VND";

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
                using var doc = new PrintDocument { DocumentName = $"Wallet Top-Up Receipt - {CenterProfileService.Current.DisplayCenterName}" };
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
                MessageBox.Show($"Unable to print receipt: {ex.Message}", "Print Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
