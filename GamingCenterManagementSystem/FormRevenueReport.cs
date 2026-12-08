using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public sealed record ShiftRevenue(string Period, int Sessions, decimal PlayRevenue, decimal ServiceRevenue, decimal Revenue);
    public sealed record DepositRevenue(DateTime CreatedAt, decimal Cash, decimal Bonus);

    public static class HappyHourRevenueAnalysis
    {
        public static DepositRevenue ClassifyDeposit(DateTime createdAt, decimal amount, string? method,
            decimal? legacyCash = null, decimal? legacyBonus = null)
        {
            if (string.Equals(method?.Trim(), DepositPromotionEngine.BonusPaymentMethod, StringComparison.OrdinalIgnoreCase))
                return new DepositRevenue(createdAt, 0m, amount);
            if (legacyCash >= 0m && legacyBonus >= 0m && legacyCash.Value + legacyBonus.Value == amount)
                return new DepositRevenue(createdAt, legacyCash.Value, legacyBonus.Value);
            return new DepositRevenue(createdAt, amount, 0m);
        }

        // Attribute receipts to the shift when the session was settled using dynamic CenterProfile Happy Hours [Start, End).
        public static bool IsHappyHour(DateTime time) =>
            IsHappyHour(time, CenterProfileService.Current);

        public static bool IsHappyHour(DateTime time, CenterProfile? profile)
        {
            var effective = profile ?? CenterProfileService.Current;
            if (!effective.HappyHourEnabled)
                return false;

            int start = Math.Clamp(effective.HappyHourStartHour, 0, 23);
            int end = Math.Clamp(effective.HappyHourEndHour, 0, 23);
            if (start == end)
                return false;

            if (start > end)
                return time.Hour >= start || time.Hour < end;

            return time.Hour >= start && time.Hour < end;
        }

        public static List<ShiftRevenue> Summarize(IEnumerable<GamingSession> sessions, DateTime from, DateTime to, CenterProfile? profile = null)
        {
            ArgumentNullException.ThrowIfNull(sessions);
            if (from.Date > to.Date) throw new ArgumentException("Khoảng ngày không hợp lệ.");
            var effective = profile ?? CenterProfileService.Current;
            return sessions.Where(s => s.EndTime.HasValue && s.EndTime.Value.Date >= from.Date
                    && s.EndTime.Value.Date <= to.Date && string.Equals(s.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                .GroupBy(s => IsHappyHour(s.EndTime!.Value, effective))
                .Select(g => new ShiftRevenue(g.Key ? "Happy Hours" : "Giờ tiêu chuẩn", g.Count(),
                    g.Sum(s => s.PlayCost), g.Sum(s => s.ServiceCost), g.Sum(s => s.TotalCost)))
                .OrderBy(s => s.Period).ToList();
        }

        public static (decimal Cash, decimal Bonus) SumDeposits(IEnumerable<DepositRevenue> deposits,
            DateTime from, DateTime to, bool? happyHour, CenterProfile? profile = null)
        {
            ArgumentNullException.ThrowIfNull(deposits);
            if (from.Date > to.Date) throw new ArgumentException("Khoảng ngày không hợp lệ.");
            var effective = profile ?? CenterProfileService.Current;
            var selected = deposits.Where(d => d.CreatedAt.Date >= from.Date && d.CreatedAt.Date <= to.Date
                && (!happyHour.HasValue || IsHappyHour(d.CreatedAt, effective) == happyHour.Value)).ToList();
            return (selected.Sum(d => d.Cash), selected.Sum(d => d.Bonus));
        }
    }

    public partial class FormRevenueReport : Form
    {
        private readonly DBBilling billing;
        private readonly DBStation stationDal;
        private readonly DBUser userDal;
        private readonly Func<SqlConnection> connectionFactory;

        private sealed record SessionChoice(int SessionId, string Display);
        private List<ShiftRevenue> chartRows = new();
        public event Action? ComboOrdered;

        public bool IsOfflineMode { get; private set; }

        public FormRevenueReport()
            : this(new DBBilling(), new DBStation(), new DBUser(), Database.GetConnection)
        {
        }

        public FormRevenueReport(DBBilling dbBilling, DBStation dbStation, DBUser dbUser, Func<SqlConnection>? sqlConnectionFactory = null)
        {
            billing = dbBilling ?? throw new ArgumentNullException(nameof(dbBilling));
            stationDal = dbStation ?? throw new ArgumentNullException(nameof(dbStation));
            userDal = dbUser ?? throw new ArgumentNullException(nameof(dbUser));
            connectionFactory = sqlConnectionFactory ?? Database.GetConnection;

            InitializeComponent();
            UiThemeHelper.StyleSecondaryForm(this);
            revenue.DataBindingComplete += (_, _) => FormatGrid(revenue);
            chart.Paint += DrawChart;
            Shown += (_, _) => Reload();
            refresh.Click += (_, _) => Reload();
            combo.SelectedIndexChanged += (_, _) => LoadIngredients();
            order.Click += (_, _) => OrderCombo();
            sessions.SelectedIndexChanged += (_, _) => UpdateOrderAvailability();
            food.SelectedIndexChanged += (_, _) => UpdateOrderAvailability();
            drink.SelectedIndexChanged += (_, _) => UpdateOrderAvailability();
            quantity.ValueChanged += (_, _) => UpdateOrderAvailability();
        }

        private static (string HappyRange, string NormalRange) GetShiftRangeLabels(CenterProfile profile)
        {
            if (!profile.HappyHourEnabled)
                return ("Happy Hours (Đang tắt)", "Giờ tiêu chuẩn (24/24)");

            int start = Math.Clamp(profile.HappyHourStartHour, 0, 23);
            int end = Math.Clamp(profile.HappyHourEndHour, 0, 23);
            return ($"Happy Hours {start:D2}h–{end:D2}h", $"Giờ chuẩn {end:D2}h–{start:D2}h");
        }

        public void Reload()
        {
            order.Enabled = false;
            revenue.DataSource = null;
            chartRows.Clear();
            chart.Invalidate();
            IsOfflineMode = false;
            totalKpi.Text = happyKpi.Text = normalKpi.Text = "Chưa tải dữ liệu";
            deposits.Text = "Tiền nạp / thưởng: chưa tải dữ liệu";
            try
            {
                if (from.Value.Date > to.Value.Date) throw new ArgumentException("Từ ngày phải trước hoặc bằng đến ngày.");
                var profile = CenterProfileService.Current;
                var (happyRange, normalRange) = GetShiftRangeLabels(profile);

                var summaries = HappyHourRevenueAnalysis.Summarize(LoadRevenueSessions(), from.Value, to.Value, profile);
                string? period = shift.SelectedIndex == 1 ? "Happy Hours" : shift.SelectedIndex == 2 ? "Giờ tiêu chuẩn" : null;
                revenue.DataSource = summaries.Where(s => period == null || s.Period == period).ToList();
                chartRows = summaries;
                totalKpi.Text = $"Tổng doanh thu\n{summaries.Sum(s => s.Revenue):N0} đ";
                happyKpi.Text = $"{happyRange}\n{summaries.Where(s => s.Period == "Happy Hours").Sum(s => s.Revenue):N0} đ";
                normalKpi.Text = $"{normalRange}\n{summaries.Where(s => s.Period == "Giờ tiêu chuẩn").Sum(s => s.Revenue):N0} đ";

                string offlineNote = IsOfflineMode ? " [Đang dùng dữ liệu Demo Offline]" : string.Empty;
                ruleLabel.Text = profile.HappyHourEnabled
                    ? $"Doanh thu phiên được xếp ca theo lúc thanh toán: Happy Hours [{profile.HappyHourStartHour:D2}:00–{profile.HappyHourEndHour:D2}:00) (-{profile.HappyHourDiscountPercent:0.##}%), giờ thường [{profile.HappyHourEndHour:D2}:00–{profile.HappyHourStartHour:D2}:00).{offlineNote}\nTiền nạp và tiền thưởng được thống kê riêng theo thời điểm nạp."
                    : $"Happy Hours hiện đang tắt trong Cài đặt quán — toàn bộ phiên được tính vào Giờ tiêu chuẩn.{offlineNote}\nTiền nạp và tiền thưởng được thống kê riêng theo thời điểm nạp.";

                chart.Invalidate();
                int? previousSession = (sessions.SelectedItem as SessionChoice)?.SessionId;
                sessions.DataSource = LoadSessionChoices();
                sessions.DisplayMember = "Display";
                sessions.ValueMember = "SessionId";
                if (previousSession.HasValue)
                    sessions.SelectedValue = previousSession.Value;
                LoadIngredients();
                try { LoadDeposits(); }
                catch (Exception ex)
                {
                    deposits.Text = "Không tải được tiền nạp / thưởng: " + ex.Message;
                }
            }
            catch (Exception ex)
            {
                sessions.DataSource = null;
                order.Enabled = false;
                ingredients.Text = "Chưa tải được phiên đang chơi. Bấm Lọc / làm mới để thử lại.";
                MessageBox.Show(this, ex.Message, "Không tải được dữ liệu");
            }
        }

        private List<GamingSession> LoadRevenueSessions()
        {
            bool opened = false;
            try
            {
                using var connection = connectionFactory();
                connection.Open();
                opened = true;
                using var cmd = new SqlCommand(@"SELECT EndTime,PlayCost,ServiceCost,TotalCost FROM dbo.GamingSession
                    WHERE Status=N'Completed' AND EndTime>=@From AND EndTime<@Until", connection);
                cmd.Parameters.Add("@From", SqlDbType.DateTime2).Value = from.Value.Date;
                cmd.Parameters.Add("@Until", SqlDbType.DateTime2).Value = to.Value.Date.AddDays(1);
                using var reader = cmd.ExecuteReader();
                var result = new List<GamingSession>();
                while (reader.Read()) result.Add(new GamingSession { EndTime = reader.GetDateTime(0),
                    PlayCost = reader.GetDecimal(1), ServiceCost = reader.GetDecimal(2), TotalCost = reader.GetDecimal(3), Status = "Completed" });
                return result;
            }
            catch when (!opened)
            {
                IsOfflineMode = true;
                DateTime start = from.Value.Date;
                DateTime until = to.Value.Date.AddDays(1);
                return billing.GetAllSessions()
                    .Where(s => string.Equals(s.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                                && s.EndTime.HasValue && s.EndTime.Value >= start && s.EndTime.Value < until)
                    .ToList();
            }
        }

        private List<SessionChoice> LoadSessionChoices()
        {
            bool opened = false;
            try
            {
                using var connection = connectionFactory();
                connection.Open();
                opened = true;
                using var cmd = new SqlCommand(@"
                    SELECT gs.SessionId, gs.StationId,
                           COALESCE(NULLIF(cs.StationName, N''), CONCAT(N'PC-', RIGHT(CONCAT('00', gs.StationId), 2))) AS StationName,
                           COALESCE(NULLIF(u.FullName, N''), u.Username, N'Khách vãng lai') AS CustomerName
                    FROM dbo.GamingSession gs
                    LEFT JOIN dbo.ComputerStation cs ON gs.StationId = cs.StationId
                    LEFT JOIN dbo.AppUser u ON gs.UserId = u.UserId
                    WHERE gs.Status = N'Active'
                    ORDER BY cs.StationName, gs.StationId", connection);
                using var reader = cmd.ExecuteReader();
                var result = new List<SessionChoice>();
                while (reader.Read())
                {
                    int sessionId = reader.GetInt32(0);
                    int stationId = reader.GetInt32(1);
                    string stationName = reader.IsDBNull(2) ? $"PC-{stationId:D2}" : reader.GetString(2);
                    string customer = reader.IsDBNull(3) ? "Khách vãng lai" : reader.GetString(3);
                    result.Add(new SessionChoice(sessionId, $"Phiên #{sessionId} — {stationName} ({customer})"));
                }
                return result;
            }
            catch when (!opened)
            {
                IsOfflineMode = true;
                var stationMap = stationDal.GetAll()
                    .GroupBy(s => s.StationId)
                    .ToDictionary(g => g.Key, g => g.First().StationName);
                var userMap = userDal.GetAll()
                    .GroupBy(u => u.UserId)
                    .ToDictionary(g => g.Key, g => string.IsNullOrWhiteSpace(g.First().FullName) ? g.First().Username : g.First().FullName);

                return billing.GetActiveSessions()
                    .OrderBy(s => s.StationId)
                    .Select(s =>
                    {
                        string stName = stationMap.TryGetValue(s.StationId, out string? n) && !string.IsNullOrWhiteSpace(n)
                            ? n
                            : $"PC-{s.StationId:D2}";
                        string cust = s.UserId.HasValue && userMap.TryGetValue(s.UserId.Value, out string? uName)
                            ? uName
                            : "Khách vãng lai";
                        return new SessionChoice(s.SessionId, $"Phiên #{s.SessionId} — {stName} ({cust})");
                    })
                    .ToList();
            }
        }

        internal static void FormatGrid(DataGridView grid)
        {
            var labels = new Dictionary<string, string>
            {
                ["Period"]="Khung giờ", ["Sessions"]="Số phiên", ["PlayRevenue"]="Tiền giờ",
                ["ServiceRevenue"]="Tiền dịch vụ", ["Revenue"]="Doanh thu",
                ["May"]="Máy", ["SoPhien"]="Số phiên", ["DoanhThu"]="Doanh thu", ["Ngay"]="Ngày",
                ["TienGio"]="Tiền giờ", ["TienDichVu"]="Tiền dịch vụ", ["GoiCuoc"]="Gói cước",
                ["MaDichVu"]="Mã dịch vụ", ["TenDichVu"]="Tên món", ["PhanLoai"]="Phân loại",
                ["DonGia"]="Đơn giá", ["TonKho"]="Tồn kho", ["TrangThai"]="Trạng thái",
                ["MaDon"]="Mã đơn", ["TenMon"]="Tên món", ["SoLuong"]="Số lượng",
                ["ThanhTien"]="Thành tiền", ["ThoiGian"]="Thời gian", ["GhiChu"]="Ghi chú"
            };
            foreach (DataGridViewColumn col in grid.Columns)
            {
                if (labels.TryGetValue(col.Name, out var label)) col.HeaderText = label;
                if (col.ValueType == typeof(decimal) || col.ValueType == typeof(int))
                {
                    col.DefaultCellStyle.Format = "N0";
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
            }
        }

        private void DrawChart(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(UiThemeHelper.SurfaceWhite);

            var profile = CenterProfileService.Current;
            var (happyRange, normalRange) = GetShiftRangeLabels(profile);

            decimal happy = chartRows.Where(r => r.Period == "Happy Hours").Sum(r => r.Revenue);
            decimal normal = chartRows.Where(r => r.Period == "Giờ tiêu chuẩn").Sum(r => r.Revenue);
            decimal total = happy + normal;
            decimal max = Math.Max(1m, Math.Max(happy, normal));

            int topPad = 28;
            int bottomPad = 36;
            int chartHeight = Math.Max(20, chart.ClientSize.Height - topPad - bottomPad);
            int baseLineY = topPad + chartHeight;
            int barWidth = Math.Clamp(chart.ClientSize.Width / 5, 70, 180);
            int centerGap = Math.Max(40, chart.ClientSize.Width / 8);
            int startX = Math.Max(24, (chart.ClientSize.Width - (barWidth * 2 + centerGap)) / 2);

            using var titleFont = new Font("Segoe UI", 9F, FontStyle.Bold);
            using var valueFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            using var labelFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            using var axisPen = new Pen(UiThemeHelper.BorderSubtle, 1);
            using var gridPen = new Pen(Color.FromArgb(241, 245, 249), 1);
            using var titleBrush = new SolidBrush(UiThemeHelper.TextSecondary);
            using var textBrush = new SolidBrush(UiThemeHelper.TextPrimary);
            using var blue = new SolidBrush(UiThemeHelper.AccentBlue);
            using var green = new SolidBrush(Color.FromArgb(16, 185, 129));
            using var centerFmt = new StringFormat { Alignment = StringAlignment.Center };

            g.DrawString("Biểu đồ so sánh Doanh thu theo khung giờ", titleFont, titleBrush, 12, 6);
            g.DrawLine(gridPen, 16, topPad + chartHeight / 2, chart.ClientSize.Width - 16, topPad + chartHeight / 2);
            g.DrawLine(axisPen, 16, baseLineY, chart.ClientSize.Width - 16, baseLineY);

            var values = new[] { happy, normal };
            var names = new[] { happyRange, normalRange };
            var brushes = new[] { blue, green };

            for (int i = 0; i < 2; i++)
            {
                int x = startX + i * (barWidth + centerGap);
                int barHeight = values[i] > 0 ? Math.Max(6, (int)(values[i] / max * (chartHeight - 20))) : 0;
                int barTop = baseLineY - barHeight;

                if (barHeight > 0)
                {
                    g.FillRectangle(brushes[i], x, barTop, barWidth, barHeight);
                }

                string pct = total > 0 ? $" ({values[i] * 100m / total:0.#}%)" : string.Empty;
                var valRect = new RectangleF(x - 30, Math.Max(topPad - 2, barTop - 18), barWidth + 60, 18);
                g.DrawString($"{values[i]:N0}đ{pct}", valueFont, textBrush, valRect, centerFmt);

                var lblRect = new RectangleF(x - 35, baseLineY + 6, barWidth + 70, 22);
                g.DrawString(names[i], labelFont, titleBrush, lblRect, centerFmt);
            }
        }

        private void LoadIngredients()
        {
            try
            {
                if (combo.SelectedIndex < 0) return;
                int? previousFood = (food.SelectedItem as ServiceItem)?.ServiceId;
                int? previousDrink = (drink.SelectedItem as ServiceItem)?.ServiceId;
                var items = billing.GetAllServiceItems(true);
                food.DataSource = items.Where(i => ServiceComboManager.MatchesIngredient(combo.SelectedIndex, true, i.ServiceName, i.Category)).ToList();
                drink.DataSource = items.Where(i => ServiceComboManager.MatchesIngredient(combo.SelectedIndex, false, i.ServiceName, i.Category)).ToList();
                food.DisplayMember = drink.DisplayMember = "ServiceName";
                food.ValueMember = drink.ValueMember = "ServiceId";
                if (previousFood.HasValue && ((List<ServiceItem>)food.DataSource).Any(i => i.ServiceId == previousFood.Value))
                    food.SelectedValue = previousFood.Value;
                if (previousDrink.HasValue && ((List<ServiceItem>)drink.DataSource).Any(i => i.ServiceId == previousDrink.Value))
                    drink.SelectedValue = previousDrink.Value;
                UpdateOrderAvailability();
                var selected = ServiceComboManager.Combos[combo.SelectedIndex];
                ingredients.Text = sessions.Items.Count == 0 ? "Chưa có máy nào đang mở. Hãy mở phiên chơi trước khi gọi combo."
                    : $"{selected.Name}: {selected.Price:N0}đ. Chọn 1 món ăn và 1 đồ uống trong danh mục.";
            }
            catch (Exception ex)
            {
                food.DataSource = null;
                drink.DataSource = null;
                order.Enabled = false;
                MessageBox.Show(this, ex.Message, "Không tải được món");
            }
        }

        private void UpdateOrderAvailability()
        {
            order.Enabled = sessions.SelectedItem is SessionChoice
                && food.SelectedItem is ServiceItem meal && meal.IsAvailableForOrder((int)quantity.Value)
                && drink.SelectedItem is ServiceItem beverage && beverage.IsAvailableForOrder((int)quantity.Value);
        }

        private void OrderCombo()
        {
            if (sessions.SelectedItem is not SessionChoice session || food.SelectedItem is not ServiceItem meal
                || drink.SelectedItem is not ServiceItem beverage) return;
            order.Enabled = false;
            try
            {
                new ServiceComboManager().Order(combo.SelectedIndex, session.SessionId, meal.ServiceId,
                    beverage.ServiceId, (int)quantity.Value);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Chưa lưu combo");
                Reload();
                return;
            }
            MessageBox.Show(this, "Đã lưu combo và trừ kho các món thành phần.");
            Reload();
            try { ComboOrdered?.Invoke(); }
            catch (Exception ex) { MessageBox.Show(this, "Combo đã lưu. Cần làm mới màn hình chính: " + ex.Message); }
        }

        private void LoadDeposits()
        {
            deposits.Text = "Tiền nạp thực thu / thưởng: chưa có dữ liệu tách riêng.";
            var profile = CenterProfileService.Current;
            bool? happy = shift.SelectedIndex == 0 ? null : shift.SelectedIndex == 1;
            var rows = new List<DepositRevenue>();

            bool opened = false;
            try
            {
                using var connection = connectionFactory();
                connection.Open();
                opened = true;
                using var schema = new SqlCommand(@"SELECT COUNT(*) FROM sys.columns
                    WHERE object_id=OBJECT_ID('dbo.WalletTransaction') AND name IN ('GiaTriNap','TienKhuyenMai')", connection);
                bool legacy = Convert.ToInt32(schema.ExecuteScalar()) == 2;
                using var command = new SqlCommand(@"SELECT CreatedAt,Amount,PaymentMethod," +
                    (legacy ? "GiaTriNap,TienKhuyenMai" : "CAST(NULL AS decimal(18,2)),CAST(NULL AS decimal(18,2))") + @"
                    FROM dbo.WalletTransaction WHERE TransactionType=N'TopUp'
                    AND CreatedAt>=@From AND CreatedAt<@Until", connection);
                command.Parameters.Add("@From", SqlDbType.DateTime2).Value = from.Value.Date;
                command.Parameters.Add("@Until", SqlDbType.DateTime2).Value = to.Value.Date.AddDays(1);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    DateTime createdAt = reader.GetDateTime(0);
                    if (happy.HasValue && HappyHourRevenueAnalysis.IsHappyHour(createdAt, profile) != happy.Value)
                        continue;
                    rows.Add(HappyHourRevenueAnalysis.ClassifyDeposit(createdAt, reader.GetDecimal(1),
                        reader.IsDBNull(2) ? null : reader.GetString(2),
                        reader.IsDBNull(3) ? null : reader.GetDecimal(3),
                        reader.IsDBNull(4) ? null : reader.GetDecimal(4)));
                }
            }
            catch when (!opened)
            {
                IsOfflineMode = true;
                DateTime start = from.Value.Date;
                DateTime until = to.Value.Date.AddDays(1);
                var txs = userDal.GetWalletTransactions()
                    .Where(t => string.Equals(t.TransactionType, "TopUp", StringComparison.OrdinalIgnoreCase)
                                && t.CreatedAt >= start && t.CreatedAt < until);
                foreach (var tx in txs)
                {
                    if (happy.HasValue && HappyHourRevenueAnalysis.IsHappyHour(tx.CreatedAt, profile) != happy.Value)
                        continue;
                    rows.Add(HappyHourRevenueAnalysis.ClassifyDeposit(tx.CreatedAt, tx.Amount, tx.PaymentMethod));
                }
            }

            var totals = HappyHourRevenueAnalysis.SumDeposits(rows, from.Value, to.Value, happy, profile);
            deposits.Text = $"Tiền nạp thực thu: {totals.Cash:N0}đ | Thưởng vào ví: {totals.Bonus:N0}đ";
        }
    }
}
