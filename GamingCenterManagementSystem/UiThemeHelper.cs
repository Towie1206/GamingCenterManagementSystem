using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Commercial POS color palette and GDI+ rendering helpers.
    /// Restrained layout: single brand accent, clean bordered secondary buttons, crisp status indicators.
    /// </summary>
    public static class UiThemeHelper
    {
        public static readonly Color HeaderDark = Color.FromArgb(15, 23, 42);        // Slate 900
        public static readonly Color SubHeaderDark = Color.FromArgb(30, 41, 59);    // Slate 800
        public static readonly Color CanvasLight = Color.FromArgb(241, 245, 249);   // Slate 100
        public static readonly Color SurfaceWhite = Color.FromArgb(255, 255, 255);  // White
        public static readonly Color SurfaceMuted = Color.FromArgb(248, 250, 252);  // Slate 50
        public static readonly Color BorderSubtle = Color.FromArgb(203, 213, 225);  // Slate 300
        public static readonly Color BorderLight = Color.FromArgb(226, 232, 240);   // Slate 200
        public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);      // Slate 900
        public static readonly Color TextSecondary = Color.FromArgb(71, 85, 105);   // Slate 600
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);     // Slate 500
        public static readonly Color AccentBlue = Color.FromArgb(29, 78, 216);      // POS Brand Blue
        public static readonly Color AccentBlueHover = Color.FromArgb(30, 64, 175); // Darker Blue
        public static readonly Color AccentSky = Color.FromArgb(56, 189, 248);      // Sky 400

        // Semantic colors for station states
        public static readonly Color StatusAvailable = Color.FromArgb(22, 163, 74);
        public static readonly Color StatusInUse = Color.FromArgb(234, 88, 12);
        public static readonly Color StatusMaintenance = Color.FromArgb(220, 38, 38);
        public static readonly Color StatusTournament = Color.FromArgb(202, 138, 4);
        public static readonly Color StatusLocked = Color.FromArgb(185, 28, 28);

        // Signature zone accent colors
        public static readonly Color ZoneStandardAccent = Color.FromArgb(220, 38, 38);   // Standard Red
        public static readonly Color ZoneStandardBg = Color.FromArgb(254, 242, 242);
        public static readonly Color ZoneMasterAccent = Color.FromArgb(22, 163, 74);     // Master Green
        public static readonly Color ZoneMasterBg = Color.FromArgb(240, 253, 244);
        public static readonly Color ZoneMaximumAccent = Color.FromArgb(202, 138, 4);    // Maximum Gold
        public static readonly Color ZoneMaximumBg = Color.FromArgb(254, 252, 232);

        public static GraphicsPath CreateRoundedRectPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int diameter = Math.Max(2, radius * 2);
            if (diameter > bounds.Width) diameter = bounds.Width;
            if (diameter > bounds.Height) diameter = bounds.Height;

            var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void StylePrimaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = AccentBlue;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.MouseOverBackColor = AccentBlueHover;
            btn.Cursor = Cursors.Hand;
            btn.UseVisualStyleBackColor = false;
            btn.UseMnemonic = false;
        }

        public static void StyleSecondaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = BorderSubtle;
            btn.BackColor = SurfaceWhite;
            btn.ForeColor = TextPrimary;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 246, 255);
            btn.Cursor = Cursors.Hand;
            btn.UseVisualStyleBackColor = false;
            btn.UseMnemonic = false;
        }

        public static void StyleDangerButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = StatusMaintenance;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(185, 28, 28);
            btn.Cursor = Cursors.Hand;
            btn.UseVisualStyleBackColor = false;
            btn.UseMnemonic = false;
        }

        /// <summary>
        /// Draws a commercial POS station card with GDI+ (rounded corners, left status accent bar, status dot, crisp text).
        /// </summary>
        public static void DrawStationPosCard(
            Graphics g,
            Rectangle bounds,
            string stationName,
            string subtitleLine,
            string statusBadge,
            string liveMetricLine,
            Color statusAccent,
            Color cardFill,
            bool isSelected,
            bool isHovered)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Xóa nền xung quanh bằng màu panel cha
            g.Clear(SurfaceWhite);

            var rect = new Rectangle(1, 1, Math.Max(10, bounds.Width - 3), Math.Max(10, bounds.Height - 3));
            using var cardPath = CreateRoundedRectPath(rect, 7);

            Color fill = isHovered && !isSelected
                ? Color.FromArgb(248, 250, 252)
                : cardFill;

            using (var bgBrush = new SolidBrush(fill))
            {
                g.FillPath(bgBrush, cardPath);
            }

            // Vạch màu trạng thái mảnh bên trái (clip trong khung bo góc)
            g.SetClip(cardPath);
            using (var stripBrush = new SolidBrush(statusAccent))
            {
                g.FillRectangle(stripBrush, rect.Left, rect.Top, 4, rect.Height);
            }
            g.ResetClip();

            // Viền card (viền xanh đậm 2px khi đang chọn, xám nhạt khi bình thường)
            Color borderColor = isSelected
                ? AccentBlue
                : (isHovered ? statusAccent : BorderLight);
            float borderWidth = isSelected ? 2f : 1f;
            using (var borderPen = new Pen(borderColor, borderWidth))
            {
                g.DrawPath(borderPen, cardPath);
            }

            // Chấm trạng thái tròn sắc nét góc trên bên phải
            using (var dotBrush = new SolidBrush(statusAccent))
            {
                g.FillEllipse(dotBrush, rect.Right - 16, rect.Top + 10, 8, 8);
            }

            // Nội dung chữ 3 tầng rõ ràng
            using var titleFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            using var metaFont = new Font("Segoe UI", 7.8F, FontStyle.Regular);
            using var badgeFont = new Font("Segoe UI", 7.8F, FontStyle.Bold);

            using var primaryBrush = new SolidBrush(TextPrimary);
            using var secondaryBrush = new SolidBrush(TextSecondary);
            using var accentBrush = new SolidBrush(statusAccent);

            var fmt = new StringFormat
            {
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };

            int textX = rect.Left + 10;
            int textW = Math.Max(20, rect.Width - 28);

            // Dòng 1: Mã máy (PC-01)
            g.DrawString(stationName, titleFont, primaryBrush, new RectangleF(textX, rect.Top + 6, textW, 18), fmt);

            // Dòng 2: Tên khách / tên dàn
            g.DrawString(subtitleLine, metaFont, secondaryBrush, new RectangleF(textX, rect.Top + 26, textW + 10, 16), fmt);

            // Dòng 3: Trạng thái hoặc thời gian chạy thực tế
            string bottomText = !string.IsNullOrWhiteSpace(liveMetricLine) ? liveMetricLine : statusBadge;
            g.DrawString(bottomText, badgeFont, accentBrush, new RectangleF(textX, rect.Bottom - 22, textW + 10, 17), fmt);
        }

        public static void StyleDataGridView(DataGridView dgv)
        {
            if (dgv == null) return;

            dgv.BackgroundColor = SurfaceWhite;
            dgv.BorderStyle = BorderStyle.FixedSingle;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = BorderLight;
            dgv.EnableHeadersVisualStyles = false;
            dgv.RowHeadersVisible = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.RowTemplate.Height = 32;

            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgv.ColumnHeadersHeight = 35;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = TextPrimary;
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = TextPrimary;
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

            dgv.DefaultCellStyle.BackColor = SurfaceWhite;
            dgv.DefaultCellStyle.ForeColor = TextPrimary;
            dgv.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgv.DefaultCellStyle.SelectionForeColor = TextPrimary;
            dgv.DefaultCellStyle.Padding = new Padding(6, 2, 6, 2);

            dgv.AlternatingRowsDefaultCellStyle.BackColor = SurfaceMuted;
            dgv.AlternatingRowsDefaultCellStyle.ForeColor = TextPrimary;
            dgv.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgv.AlternatingRowsDefaultCellStyle.SelectionForeColor = TextPrimary;
        }

        public static void ApplyAppIcon(Form? form)
        {
            if (form == null || form.IsDisposed) return;

            try
            {
                form.Icon = AppIconFactory.GetAppIcon();
            }
            catch
            {
                // Ignore non-fatal icon assignment issues in headless environments
            }
        }

        public static void StyleSecondaryForm(Form form)
        {
            if (form == null) return;
            form.BackColor = CanvasLight;
            ApplyAppIcon(form);
            ApplyRecursiveStyles(form);
        }

        public static void DisableMnemonics(Control parent)
        {
            if (parent == null) return;

            foreach (Control ctrl in parent.Controls)
            {
                if (ctrl is Label lbl)
                {
                    lbl.UseMnemonic = false;
                }
                else if (ctrl is ButtonBase btn)
                {
                    btn.UseMnemonic = false;
                }
                else if (ctrl is GroupBox grp && grp.Text.Contains('&') && !grp.Text.Contains("&&"))
                {
                    grp.Text = grp.Text.Replace("&", "&&");
                }

                if (ctrl.HasChildren)
                {
                    DisableMnemonics(ctrl);
                }
            }
        }

        private static void ApplyRecursiveStyles(Control parent)
        {
            foreach (Control ctrl in parent.Controls)
            {
                if (ctrl is DataGridView dgv)
                {
                    StyleDataGridView(dgv);
                }
                else if (ctrl is GroupBox grp)
                {
                    grp.BackColor = SurfaceWhite;
                    grp.ForeColor = TextPrimary;
                    if (grp.Text.Contains('&') && !grp.Text.Contains("&&"))
                    {
                        grp.Text = grp.Text.Replace("&", "&&");
                    }
                }
                else if (ctrl is Label lbl)
                {
                    lbl.UseMnemonic = false;
                }
                else if (ctrl is Button btn)
                {
                    btn.Cursor = Cursors.Hand;
                    btn.UseMnemonic = false;
                    if (btn.FlatStyle == FlatStyle.Flat && btn.FlatAppearance.BorderSize > 0)
                    {
                        btn.FlatAppearance.BorderColor = BorderSubtle;
                    }
                }
                else if (ctrl is ButtonBase btnBase)
                {
                    btnBase.UseMnemonic = false;
                }

                if (ctrl.HasChildren)
                {
                    ApplyRecursiveStyles(ctrl);
                }
            }
        }

        // Dynamic zone accent palette supporting unlimited station zones
        private static readonly (Color Accent, Color SoftBg)[] DynamicZonePalette =
        {
            (Color.FromArgb(29, 78, 216), Color.FromArgb(239, 246, 255)),   // Blue
            (Color.FromArgb(22, 163, 74), Color.FromArgb(240, 253, 244)),   // Green
            (Color.FromArgb(202, 138, 4), Color.FromArgb(254, 252, 232)),   // Gold
            (Color.FromArgb(147, 51, 234), Color.FromArgb(250, 245, 255)),  // Purple
            (Color.FromArgb(220, 38, 38), Color.FromArgb(254, 242, 242)),   // Red
            (Color.FromArgb(14, 116, 144), Color.FromArgb(236, 254, 255))   // Teal
        };

        public static (Color Accent, Color SoftBg, string HappyHourPriceText, string ShortSpec) GetZoneVisualMeta(
            int zoneId,
            string? zoneName,
            decimal basePrice,
            string? description = null)
        {
            var profile = CenterProfileService.Current;
            decimal discountFactor = profile.HappyHourEnabled
                ? Math.Clamp(1m - (profile.HappyHourDiscountPercent / 100m), 0.1m, 1m)
                : 1m;
            decimal happyPrice = decimal.Round(basePrice * discountFactor / 1000m, 0) * 1000m;
            string happyText = profile.HappyHourEnabled && profile.HappyHourDiscountPercent > 0m
                ? $"{happyPrice:N0} VND/h"
                : $"{basePrice:N0} VND/h";

            string spec = string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim();
            int paletteIndex = zoneId > 0
                ? (zoneId - 1) % DynamicZonePalette.Length
                : Math.Abs((zoneName ?? string.Empty).GetHashCode()) % DynamicZonePalette.Length;

            var (accent, softBg) = DynamicZonePalette[paletteIndex];
            return (accent, softBg, happyText, spec);
        }

        public static (Color Accent, Color SoftBg, string HappyHourPriceText, string ShortSpec) GetMasterGameZoneMeta(string? zoneName, decimal basePrice)
        {
            string name = zoneName ?? string.Empty;
            var profile = CenterProfileService.Current;
            decimal discountFactor = profile.HappyHourEnabled
                ? Math.Clamp(1m - (profile.HappyHourDiscountPercent / 100m), 0.1m, 1m)
                : 1m;
            decimal happyPrice = decimal.Round(basePrice * discountFactor / 1000m, 0) * 1000m;
            string happyText = $"{happyPrice:N0} VND/h";

            if (name.Contains("Maximum", StringComparison.OrdinalIgnoreCase))
                return (ZoneMaximumAccent, ZoneMaximumBg, happyText, string.Empty);

            if (name.Contains("Master", StringComparison.OrdinalIgnoreCase))
                return (ZoneMasterAccent, ZoneMasterBg, happyText, string.Empty);

            if (name.Contains("Standard", StringComparison.OrdinalIgnoreCase))
                return (ZoneStandardAccent, ZoneStandardBg, happyText, string.Empty);

            return GetZoneVisualMeta(0, zoneName, basePrice, null);
        }
    }
}
