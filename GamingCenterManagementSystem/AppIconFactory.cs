using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Cung cấp biểu tượng ứng dụng Master Game dùng chung cho Form chính và các hộp thoại phụ.
    /// Tự động nạp từ tệp Assets\mastergame.ico hoặc Icon.ExtractAssociatedIcon, kèm cơ chế dự phòng GDI+
    /// để hoạt động ổn định kể cả trong môi trường kiểm thử tự động.
    /// </summary>
    public static class AppIconFactory
    {
        private static readonly Lazy<Icon> CachedIcon = new(LoadOrCreateAppIcon, isThreadSafe: true);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Icon GetAppIcon() => CachedIcon.Value;

        private static Icon LoadOrCreateAppIcon()
        {
            try
            {
                string icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "mastergame.ico");
                if (File.Exists(icoPath))
                {
                    return new Icon(icoPath);
                }
            }
            catch
            {
                // Fallback to executable icon or GDI+ rendering
            }

            try
            {
                string exePath = Application.ExecutablePath;
                if (!string.IsNullOrWhiteSpace(exePath)
                    && File.Exists(exePath)
                    && Path.GetFileName(exePath).Equals("GamingCenterManagementSystem.exe", StringComparison.OrdinalIgnoreCase))
                {
                    Icon? associated = Icon.ExtractAssociatedIcon(exePath);
                    if (associated != null)
                    {
                        return associated;
                    }
                }
            }
            catch
            {
                // Fallback to in-memory GDI+ icon
            }

            return CreateFallbackIcon(32);
        }

        /// <summary>
        /// Tạo biểu tượng monogram MG sắc nét trong bộ nhớ bằng GDI+ (nền xanh đen #0F172A,
        /// dải nhấn POS #1D4ED8 và chữ trắng đậm MG).
        /// </summary>
        public static Icon CreateFallbackIcon(int size = 32)
        {
            int dimension = Math.Clamp(size, 16, 128);
            using var bitmap = new Bitmap(dimension, dimension);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                int pad = Math.Max(1, (int)Math.Round(dimension * 0.04));
                var rect = new Rectangle(pad, pad, dimension - pad * 2, dimension - pad * 2);
                int radius = Math.Max(2, (int)Math.Round(dimension * 0.18));

                using var cardPath = UiThemeHelper.CreateRoundedRectPath(rect, radius);
                using (var bgBrush = new SolidBrush(UiThemeHelper.HeaderDark))
                {
                    g.FillPath(bgBrush, cardPath);
                }

                int stripHeight = Math.Max(3, (int)Math.Round(dimension * 0.19));
                g.SetClip(cardPath);
                using (var accentBrush = new SolidBrush(UiThemeHelper.AccentBlue))
                {
                    g.FillRectangle(accentBrush, rect.X, rect.Y, rect.Width, stripHeight);
                }
                g.ResetClip();

                using (var borderPen = new Pen(Color.FromArgb(51, 65, 85), Math.Max(1f, dimension / 32f)))
                {
                    g.DrawPath(borderPen, cardPath);
                }

                float fontSize = dimension * 0.42f;
                using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
                using var textBrush = new SolidBrush(Color.White);
                using var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap
                };

                var textBounds = new RectangleF(
                    rect.X,
                    rect.Y + stripHeight * 0.65f,
                    rect.Width,
                    rect.Height - stripHeight * 0.55f);
                g.DrawString("MG", font, textBrush, textBounds, format);
            }

            IntPtr hIcon = bitmap.GetHicon();
            try
            {
                using var tempIcon = Icon.FromHandle(hIcon);
                return (Icon)tempIcon.Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }
    }
}
