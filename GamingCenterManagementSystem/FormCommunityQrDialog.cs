using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using GamingCenterManagementSystem.Models;
using QRCoder;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Community QR dialog for the gaming center: Zalo group (for gift codes) and Fanpage.
    /// Reads dynamically from CenterProfileService so each venue uses its own links.
    /// </summary>
    public class FormCommunityQrDialog : Form
    {
        public static string ZaloGroupUrl => CenterProfileService.Current.ZaloGroupUrl;
        public static string FanpageUrl => CenterProfileService.Current.FanpageUrl;

        private readonly Image? _zaloQr;
        private readonly Image? _fanpageQr;

        public FormCommunityQrDialog()
        {
            var profile = CenterProfileService.Current;
            string zaloUrl = profile.ZaloGroupUrl;
            string fanpageUrl = profile.FanpageUrl;

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Text = $"{profile.DisplayCenterName} Community - Scan to Join";
            ClientSize = new Size(640, 470);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(241, 245, 249);

            _zaloQr = string.IsNullOrWhiteSpace(zaloUrl) ? null : TryCreateQrImage(zaloUrl);
            _fanpageQr = string.IsNullOrWhiteSpace(fanpageUrl) ? null : TryCreateQrImage(fanpageUrl);

            var lblTitle = new Label
            {
                Text = $"JOIN {profile.DisplayCenterName.ToUpperInvariant()} COMMUNITY",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(0, 12),
                Size = new Size(640, 32)
            };

            var lblSub = new Label
            {
                Text = $"Scan to join our Zalo group for gift codes and follow our Fanpage\n{profile.FullVenueLabel}",
                Font = new Font("Segoe UI", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(71, 85, 105),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(0, 44),
                Size = new Size(640, 40)
            };

            Controls.Add(lblTitle);
            Controls.Add(lblSub);
            Controls.Add(BuildQrCard(
                left: 25,
                caption: $"{profile.DisplayCenterName} Zalo Group",
                url: zaloUrl,
                qr: _zaloQr,
                warnIfPlaceholder: true));
            Controls.Add(BuildQrCard(
                left: 335,
                caption: $"{profile.DisplayCenterName} Fanpage",
                url: fanpageUrl,
                qr: _fanpageQr,
                warnIfPlaceholder: true));

            var btnClose = new Button
            {
                Text = "Close",
                Size = new Size(110, 32),
                Location = new Point(265, 422),
                DialogResult = DialogResult.OK,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(71, 85, 105),
                ForeColor = Color.White
            };
            Controls.Add(btnClose);
            AcceptButton = btnClose;
            CancelButton = btnClose;
            UiThemeHelper.ApplyAppIcon(this);
        }

        private Panel BuildQrCard(int left, string caption, string url, Image? qr, bool warnIfPlaceholder)
        {
            var card = new Panel
            {
                Location = new Point(left, 95),
                Size = new Size(280, 315),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblCaption = new Label
            {
                Text = caption,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(0, 8),
                Size = new Size(278, 26)
            };

            var picture = new PictureBox
            {
                Location = new Point(35, 40),
                Size = new Size(208, 208),
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = qr,
                BackColor = Color.White
            };

            bool isPlaceholder = string.IsNullOrWhiteSpace(url) || (warnIfPlaceholder && url.Contains("REPLACE_WITH", StringComparison.Ordinal));

            var link = new LinkLabel
            {
                Text = isPlaceholder ? "(Not configured - update in Settings)" : url,
                Font = new Font("Segoe UI", 9F),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(5, 252),
                Size = new Size(268, 22),
                Enabled = !isPlaceholder
            };
            link.LinkClicked += (s, e) => OpenUrl(url);

            var btnCopy = new Button
            {
                Text = "Copy Link",
                Size = new Size(140, 28),
                Location = new Point(70, 279),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Enabled = !isPlaceholder
            };
            btnCopy.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(url);
                    btnCopy.Text = "Copied";
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Unable to copy link: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            card.Controls.Add(lblCaption);
            card.Controls.Add(picture);
            card.Controls.Add(link);
            card.Controls.Add(btnCopy);
            return card;
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unable to open link: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static Image? TryCreateQrImage(string content)
        {
            try
            {
                using var generator = new QRCodeGenerator();
                using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
                var png = new PngByteQRCode(data);
                byte[] bytes = png.GetGraphic(10);
                using var stream = new MemoryStream(bytes);
                using var temp = Image.FromStream(stream);
                return new Bitmap(temp); // copy so stream can be disposed
            }
            catch
            {
                return null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _zaloQr?.Dispose();
                _fanpageQr?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}