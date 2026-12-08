using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.Data.SqlClient;
using GamingCenterManagementSystem.Exceptions;
using GamingCenterManagementSystem.Models;
using GamingCenterManagementSystem.OOP;

namespace GamingCenterManagementSystem.DAL
{
    public sealed class StationRevenueSummary
    {
        public int StationId { get; set; }
        public int SessionCount { get; set; }
        public decimal Revenue { get; set; }
    }


    public sealed class DailyRevenueSummary
    {
        public DateTime Date { get; set; }
        public int SessionCount { get; set; }
        public decimal PlayRevenue { get; set; }
        public decimal ServiceRevenue { get; set; }
        public decimal Revenue { get; set; }
    }

    public sealed class TariffRevenueSummary
    {
        public string TariffType { get; set; } = string.Empty;
        public int SessionCount { get; set; }
        public decimal PlayRevenue { get; set; }
        public decimal ServiceRevenue { get; set; }
        public decimal Revenue { get; set; }
    }

    public sealed class SessionServiceDetail
    {
        public int SessionServiceId { get; set; }
        public int SessionId { get; set; }
        public int ServiceId { get; set; }
        public string ServiceName { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public DateTime OrderedAt { get; set; }
        public string? Note { get; set; }
        public string OrderStatus { get; set; } = "Pending";
        public string OrderStatusDisplay => SessionService.GetOrderStatusDisplay(OrderStatus);
    }

    public sealed class PendingServiceOrderDetail
    {
        public int SessionServiceId { get; set; }
        public int SessionId { get; set; }
        public int StationId { get; set; }
        public string StationName { get; set; } = string.Empty;
        public int ServiceId { get; set; }
        public string ServiceName { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public DateTime OrderedAt { get; set; }
        public string? Note { get; set; }
        public string OrderStatus { get; set; } = "Pending";
        public string OrderStatusDisplay => SessionService.GetOrderStatusDisplay(OrderStatus);
    }

    public sealed class SessionCloseResult
    {
        public int SessionId { get; set; }
        public int StationId { get; set; }
        public string StationName { get; set; } = string.Empty;
        public int? UserId { get; set; }
        public string? Username { get; set; }
        public string TariffType { get; set; } = "Hourly";
        public string TariffDisplayName { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public decimal AppliedHourlyRate { get; set; }
        public bool IsHappyHourApplied { get; set; }
        public decimal VatPercent { get; set; }
        public decimal PlayCost { get; set; }
        public decimal ServiceCost { get; set; }
        public decimal TotalCost { get; set; }
        public decimal WalletDeducted { get; set; }
        public decimal CashDue { get; set; }
        public decimal? RemainingBalance { get; set; }
    }

    public class DBBilling
    {
        private readonly Func<SqlConnection> _connectionFactory;

        public DBBilling() : this(Database.GetConnection)
        {
        }

        public DBBilling(Func<SqlConnection> connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(connectionFactory);
            _connectionFactory = connectionFactory;
        }

        private static readonly object _fallbackLock = new();

        private static readonly List<TariffPlan> _fallbackPlans = new()
        {
            new TariffPlan { PlanId = 1, PlanName = "Standard Hourly Rate", TariffType = "Hourly", FixedPrice = null, DiscountRate = 0, StartHour = null, EndHour = null },
            new TariffPlan { PlanId = 2, PlanName = "Night Combo Flat Rate", TariffType = "NightCombo", FixedPrice = 45000, DiscountRate = 0, StartHour = 22, EndHour = 6 },
            new TariffPlan { PlanId = 3, PlanName = "Tournament Promo Rate", TariffType = "Tournament", FixedPrice = null, DiscountRate = 0.5, StartHour = null, EndHour = null },
            new TariffPlan { PlanId = 4, PlanName = "Gold Member Tier Discount", TariffType = "MemberTier", FixedPrice = null, DiscountRate = 0.15, StartHour = null, EndHour = null }
        };

        private static readonly List<GamingSession> _fallbackSessions = new()
        {
            new GamingSession { SessionId = 1, StationId = 1, UserId = 2, StartTime = DateTime.Today.AddHours(8), EndTime = DateTime.Today.AddHours(11), TariffType = "Hourly", PlayCost = 24000, ServiceCost = 15000, TotalCost = 39000, Status = "Completed" },
            new GamingSession { SessionId = 2, StationId = 4, UserId = 3, StartTime = DateTime.Today.AddHours(9), EndTime = DateTime.Today.AddHours(12), TariffType = "Hourly", PlayCost = 36000, ServiceCost = 30000, TotalCost = 66000, Status = "Completed" },
            new GamingSession { SessionId = 3, StationId = 6, UserId = 4, StartTime = DateTime.Today.AddHours(22).AddDays(-1), EndTime = DateTime.Today.AddHours(6), TariffType = "NightCombo", PlayCost = 45000, ServiceCost = 25000, TotalCost = 70000, Status = "Completed" },
            new GamingSession { SessionId = 4, StationId = 2, UserId = 2, StartTime = DateTime.Now.AddHours(-1), EndTime = null, TariffType = "Hourly", PlayCost = 8000, ServiceCost = 10000, TotalCost = 18000, Status = "Active" }
        };


        // Shared offline fallback used when SQL Server is unavailable.
        private static readonly List<ServiceItem> _fallbackServiceItems = new()
        {
            new() { ServiceId = 1, ServiceName = "Sting Strawberry", Category = "Drinks", UnitPrice = 15000m, StockQuantity = 50, IsActive = true },
            new() { ServiceId = 2, ServiceName = "Red Bull", Category = "Drinks", UnitPrice = 20000m, StockQuantity = 40, IsActive = true },
            new() { ServiceId = 3, ServiceName = "Coca-Cola Can", Category = "Drinks", UnitPrice = 15000m, StockQuantity = 60, IsActive = true },
            new() { ServiceId = 4, ServiceName = "Instant Noodles w/ Egg & Sausage", Category = "Food", UnitPrice = 25000m, StockQuantity = 30, IsActive = true },
            new() { ServiceId = 5, ServiceName = "Crispy Chicken Rice", Category = "Food", UnitPrice = 45000m, StockQuantity = 20, IsActive = true },
            new() { ServiceId = 6, ServiceName = "Omelette Banh Mi", Category = "Food", UnitPrice = 20000m, StockQuantity = 25, IsActive = true }
        };

        private static readonly List<SessionService> _fallbackSessionServices = new()
        {
            new() { SessionServiceId = 1, SessionId = 1, ServiceId = 1, Quantity = 1,
                UnitPrice = 15000m, TotalPrice = 15000m, Note = "Sample service order for session 1", OrderedAt = DateTime.Today.AddHours(9) }
        };

        public List<TariffPlan> GetAllPlans()
        {
            List<TariffPlan> list = new List<TariffPlan>();
            bool opened = false;
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    opened = true;
                    const string sql = "SELECT PlanId, PlanName, TariffType, FixedPrice, DiscountRate, StartHour, EndHour FROM TariffPlan ORDER BY PlanId";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(new TariffPlan
                            {
                                PlanId = reader.GetInt32(0),
                                PlanName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                                TariffType = reader.IsDBNull(2) ? "Hourly" : reader.GetString(2),
                                FixedPrice = reader.IsDBNull(3) ? null : reader.GetDecimal(3),
                                DiscountRate = reader.IsDBNull(4) ? 0d : reader.GetDouble(4),
                                StartHour = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                                EndHour = reader.IsDBNull(6) ? null : reader.GetInt32(6)
                            });
                        }
                    }
                }
                return list;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return new List<TariffPlan>(_fallbackPlans);
                }
            }
        }

        public bool AddPlan(TariffPlan plan)
        {
            ArgumentNullException.ThrowIfNull(plan);
            bool opened = false;
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    opened = true;
                    const string sql = @"INSERT INTO TariffPlan (PlanName, TariffType, FixedPrice, DiscountRate, StartHour, EndHour)
                                         VALUES (@PlanName, @TariffType, @FixedPrice, @DiscountRate, @StartHour, @EndHour)";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.Add("@PlanName", SqlDbType.NVarChar, 100).Value = plan.PlanName;
                        cmd.Parameters.Add("@TariffType", SqlDbType.NVarChar, 50).Value = plan.TariffType;
                        cmd.Parameters.Add(new SqlParameter("@FixedPrice", SqlDbType.Decimal)
                        {
                            Precision = 18,
                            Scale = 2,
                            Value = (object?)plan.FixedPrice ?? DBNull.Value
                        });
                        cmd.Parameters.Add("@DiscountRate", SqlDbType.Float).Value = plan.DiscountRate;
                        cmd.Parameters.Add("@StartHour", SqlDbType.Int).Value = (object?)plan.StartHour ?? DBNull.Value;
                        cmd.Parameters.Add("@EndHour", SqlDbType.Int).Value = (object?)plan.EndHour ?? DBNull.Value;

                        bool ok = cmd.ExecuteNonQuery() > 0;
                        if (ok)
                        {
                            DBAuditLog.RecordSafe(
                                AuditActionType.PricingChanged,
                                $"Added tariff plan '{plan.PlanName}' ({plan.TariffType}, fixed: {plan.FixedPrice?.ToString("N0") ?? "--"}, discount: {plan.DiscountRate * 100:0.##}%)",
                                targetEntity: "TariffPlan",
                                severity: "Warning",
                                connectionFactory: _connectionFactory);
                        }
                        return ok;
                    }
                }
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    plan.PlanId = _fallbackPlans.Count > 0 ? _fallbackPlans[^1].PlanId + 1 : 1;
                    _fallbackPlans.Add(plan);
                }
                DBAuditLog.RecordSafe(
                    AuditActionType.PricingChanged,
                    $"Added tariff plan '{plan.PlanName}' ({plan.TariffType})",
                    targetEntity: "TariffPlan",
                    targetId: plan.PlanId.ToString(CultureInfo.InvariantCulture),
                    severity: "Warning",
                    connectionFactory: _connectionFactory);
                return true;
            }
        }

        public bool UpdatePlan(TariffPlan plan)
        {
            ArgumentNullException.ThrowIfNull(plan);
            bool opened = false;
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    opened = true;
                    const string sql = @"UPDATE TariffPlan
                                         SET PlanName = @PlanName, TariffType = @TariffType, FixedPrice = @FixedPrice,
                                             DiscountRate = @DiscountRate, StartHour = @StartHour, EndHour = @EndHour
                                         WHERE PlanId = @PlanId";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.Add("@PlanName", SqlDbType.NVarChar, 100).Value = plan.PlanName;
                        cmd.Parameters.Add("@TariffType", SqlDbType.NVarChar, 50).Value = plan.TariffType;
                        cmd.Parameters.Add(new SqlParameter("@FixedPrice", SqlDbType.Decimal)
                        {
                            Precision = 18,
                            Scale = 2,
                            Value = (object?)plan.FixedPrice ?? DBNull.Value
                        });
                        cmd.Parameters.Add("@DiscountRate", SqlDbType.Float).Value = plan.DiscountRate;
                        cmd.Parameters.Add("@StartHour", SqlDbType.Int).Value = (object?)plan.StartHour ?? DBNull.Value;
                        cmd.Parameters.Add("@EndHour", SqlDbType.Int).Value = (object?)plan.EndHour ?? DBNull.Value;
                        cmd.Parameters.Add("@PlanId", SqlDbType.Int).Value = plan.PlanId;

                        bool ok = cmd.ExecuteNonQuery() > 0;
                        if (ok)
                        {
                            DBAuditLog.RecordSafe(
                                AuditActionType.PricingChanged,
                                $"Updated tariff plan #{plan.PlanId} '{plan.PlanName}' ({plan.TariffType}, fixed: {plan.FixedPrice?.ToString("N0") ?? "--"}, discount: {plan.DiscountRate * 100:0.##}%)",
                                targetEntity: "TariffPlan",
                                targetId: plan.PlanId.ToString(CultureInfo.InvariantCulture),
                                severity: "Warning",
                                connectionFactory: _connectionFactory);
                        }
                        return ok;
                    }
                }
            }
            catch when (!opened)
            {
                bool updated = false;
                lock (_fallbackLock)
                {
                    var idx = _fallbackPlans.FindIndex(p => p.PlanId == plan.PlanId);
                    if (idx >= 0)
                    {
                        _fallbackPlans[idx].PlanName = plan.PlanName;
                        _fallbackPlans[idx].TariffType = plan.TariffType;
                        _fallbackPlans[idx].FixedPrice = plan.FixedPrice;
                        _fallbackPlans[idx].DiscountRate = plan.DiscountRate;
                        _fallbackPlans[idx].StartHour = plan.StartHour;
                        _fallbackPlans[idx].EndHour = plan.EndHour;
                        updated = true;
                    }
                }
                if (updated)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.PricingChanged,
                        $"Updated tariff plan #{plan.PlanId} '{plan.PlanName}' ({plan.TariffType})",
                        targetEntity: "TariffPlan",
                        targetId: plan.PlanId.ToString(CultureInfo.InvariantCulture),
                        severity: "Warning",
                        connectionFactory: _connectionFactory);
                }
                return updated;
            }
        }


        public bool DeletePlan(int planId)
        {
            if (planId <= 0)
                throw new ArgumentOutOfRangeException(nameof(planId), "Invalid tariff plan ID.");

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var cmd = new SqlCommand("DELETE FROM dbo.TariffPlan WHERE PlanId = @PlanId", conn);
                cmd.Parameters.Add("@PlanId", SqlDbType.Int).Value = planId;
                bool ok = cmd.ExecuteNonQuery() == 1;
                if (ok)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.PricingChanged,
                        $"Deleted tariff plan #{planId}",
                        targetEntity: "TariffPlan",
                        targetId: planId.ToString(CultureInfo.InvariantCulture),
                        severity: "Warning",
                        connectionFactory: _connectionFactory);
                }
                return ok;
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                bool removed;
                lock (_fallbackLock)
                {
                    removed = _fallbackPlans.RemoveAll(p => p.PlanId == planId) > 0;
                }
                if (removed)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.PricingChanged,
                        $"Deleted tariff plan #{planId}",
                        targetEntity: "TariffPlan",
                        targetId: planId.ToString(CultureInfo.InvariantCulture),
                        severity: "Warning",
                        connectionFactory: _connectionFactory);
                }
                return removed;
            }
        }

        public List<GamingSession> GetAllSessions()
        {
            List<GamingSession> list = new List<GamingSession>();
            bool opened = false;
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    opened = true;
                    const string sql = @"SELECT SessionId, StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status
                                         FROM GamingSession ORDER BY SessionId DESC";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(MapSession(reader));
                        }
                    }
                }
                return list;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return new List<GamingSession>(_fallbackSessions);
                }
            }
        }

        public List<GamingSession> GetSessionsByFilter(DateTime fromDate, DateTime toDate, string? tariffType, string? status)
        {
            var all = GetAllSessions();
            var filtered = all.FindAll(s => s.StartTime >= fromDate.Date && s.StartTime <= toDate.Date.AddDays(1).AddTicks(-1));
            if (!string.IsNullOrEmpty(tariffType) && tariffType != "Tất cả" && !tariffType.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.FindAll(s => s.TariffType.Equals(tariffType, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrEmpty(status) && status != "Tất cả" && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.FindAll(s => s.Status.Equals(status, StringComparison.OrdinalIgnoreCase));
            }
            return filtered;
        }


        // Khôi - Logic 1: LINQ filters completed play sessions by their END date.
        // The last day is inclusive even when EndTime contains hours/minutes/seconds.
        public static List<GamingSession> FilterCompletedRevenueSessions(
            IEnumerable<GamingSession> sessions, DateTime fromDate, DateTime toDate,
            string? tariffType = null)
        {
            if (sessions == null) throw new ArgumentNullException(nameof(sessions));
            if (fromDate.Date > toDate.Date)
                throw new ArgumentException("From Date cannot be later than To Date.");

            DateTime from = fromDate.Date;
            DateTime toExclusive = toDate.Date.AddDays(1);

            return sessions.Where(s =>
                    s.EndTime.HasValue
                    && s.EndTime.Value >= from
                    && s.EndTime.Value < toExclusive
                    && string.Equals(s.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                    && (string.IsNullOrWhiteSpace(tariffType)
                        || tariffType == "Tất cả"
                        || tariffType.Equals("All", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(s.TariffType, tariffType, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(s => s.EndTime)
                .ThenBy(s => s.SessionId)
                .ToList();
        }

        // Khôi - Logic 2: GroupBy(StationId) and rank stations by revenue.
        public static List<StationRevenueSummary> GroupRevenueByStation(
            IEnumerable<GamingSession> completedSessions)
        {
            if (completedSessions == null)
                throw new ArgumentNullException(nameof(completedSessions));

            return completedSessions
                .Where(s => s.EndTime.HasValue &&
                            string.Equals(s.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                .GroupBy(s => s.StationId)
                .Select(group => new StationRevenueSummary
                {
                    StationId = group.Key,
                    SessionCount = group.Count(),
                    Revenue = group.Sum(s => s.TotalCost)
                })
                .OrderByDescending(item => item.Revenue)
                .ThenBy(item => item.StationId)
                .ToList();
        }


        public static List<DailyRevenueSummary> GroupRevenueByDay(IEnumerable<GamingSession> completedSessions)
        {
            ArgumentNullException.ThrowIfNull(completedSessions);
            return completedSessions
                .Where(s => s.EndTime.HasValue && string.Equals(s.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                .GroupBy(s => s.EndTime!.Value.Date)
                .Select(g => new DailyRevenueSummary
                {
                    Date = g.Key,
                    SessionCount = g.Count(),
                    PlayRevenue = g.Sum(s => s.PlayCost),
                    ServiceRevenue = g.Sum(s => s.ServiceCost),
                    Revenue = g.Sum(s => s.TotalCost)
                })
                .OrderByDescending(x => x.Date)
                .ToList();
        }

        public static List<TariffRevenueSummary> GroupRevenueByTariffType(IEnumerable<GamingSession> completedSessions)
        {
            ArgumentNullException.ThrowIfNull(completedSessions);
            return completedSessions
                .Where(s => s.EndTime.HasValue && string.Equals(s.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                .GroupBy(s => string.IsNullOrWhiteSpace(s.TariffType) ? "Hourly" : s.TariffType.Trim(),
                    StringComparer.OrdinalIgnoreCase)
                .Select(g => new TariffRevenueSummary
                {
                    TariffType = g.Key,
                    SessionCount = g.Count(),
                    PlayRevenue = g.Sum(s => s.PlayCost),
                    ServiceRevenue = g.Sum(s => s.ServiceCost),
                    Revenue = g.Sum(s => s.TotalCost)
                })
                .OrderByDescending(x => x.Revenue)
                .ThenBy(x => x.TariffType)
                .ToList();
        }

        private static string ResolveStationName(int stationId, IReadOnlyDictionary<int, string>? stationNames)
        {
            if (stationNames != null && stationNames.TryGetValue(stationId, out string? name) && !string.IsNullOrWhiteSpace(name))
                return name.Trim();
            return $"PC-{stationId:D2}";
        }

        // Khôi - Logic 3: Build the TXT report from the SAME filtered rows as the grid.
        // The Form handles SaveFileDialog and File.WriteAllText.
        public static string BuildRevenueShiftReport(
            IEnumerable<GamingSession> filteredSessions, DateTime fromDate, DateTime toDate,
            IReadOnlyDictionary<int, string>? stationNames = null)
        {
            if (filteredSessions == null)
                throw new ArgumentNullException(nameof(filteredSessions));

            List<GamingSession> sessions = FilterCompletedRevenueSessions(
                filteredSessions, fromDate, toDate);
            List<StationRevenueSummary> byStation = GroupRevenueByStation(sessions);
            var culture = CultureInfo.InvariantCulture;
            var report = new StringBuilder();

            report.AppendLine($"SHIFT REVENUE REPORT - {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()}");
            report.AppendLine($"From Date: {fromDate:dd/MM/yyyy} | To Date: {toDate:dd/MM/yyyy}");
            report.AppendLine($"Exported At: {DateTime.Now:dd/MM/yyyy HH:mm:ss}");
            report.AppendLine(new string('-', 100));
            report.AppendLine("Session ID\tStation\tMember\tStart Time\tEnd Time\tTariff\tPlaytime\tF&B Services\tTotal (VND)");

            foreach (GamingSession s in sessions)
            {
                report.AppendLine(string.Join("\t", new[]
                {
                    s.SessionId.ToString(),
                    ResolveStationName(s.StationId, stationNames),
                    s.UserId?.ToString() ?? "Walk-in Guest",
                    s.StartTime.ToString("dd/MM/yyyy HH:mm", culture),
                    s.EndTime!.Value.ToString("dd/MM/yyyy HH:mm", culture),
                    s.TariffType,
                    s.PlayCost.ToString("N0", culture),
                    s.ServiceCost.ToString("N0", culture),
                    s.TotalCost.ToString("N0", culture)
                }));
            }

            report.AppendLine(new string('-', 100));
            report.AppendLine($"Total Completed Sessions: {sessions.Count}");
            report.AppendLine($"Total Playtime Revenue: {sessions.Sum(s => s.PlayCost).ToString("N0", culture)} VND");
            report.AppendLine($"Total F&B Revenue: {sessions.Sum(s => s.ServiceCost).ToString("N0", culture)} VND");
            report.AppendLine($"TOTAL REVENUE: {sessions.Sum(s => s.TotalCost).ToString("N0", culture)} VND");
            report.AppendLine();
            report.AppendLine("REVENUE BY STATION (HIGHEST FIRST)");
            report.AppendLine("Station\tSessions\tRevenue (VND)");
            foreach (StationRevenueSummary item in byStation)
                report.AppendLine($"{ResolveStationName(item.StationId, stationNames)}\t{item.SessionCount}\t{item.Revenue.ToString("N0", culture)}");

            if (byStation.Count > 0)
                report.AppendLine($"TOP REVENUE STATION: {ResolveStationName(byStation[0].StationId, stationNames)} - {byStation[0].Revenue.ToString("N0", culture)} VND");
            else
                report.AppendLine("No completed sessions in the selected date range.");


            report.AppendLine();
            report.AppendLine("REVENUE BY DAY");
            report.AppendLine("Date\tSessions\tPlaytime\tF&B Services\tTotal Revenue (VND)");
            foreach (DailyRevenueSummary item in GroupRevenueByDay(sessions))
                report.AppendLine($"{item.Date:dd/MM/yyyy}\t{item.SessionCount}\t{item.PlayRevenue.ToString("N0", culture)}\t{item.ServiceRevenue.ToString("N0", culture)}\t{item.Revenue.ToString("N0", culture)}");

            report.AppendLine();
            report.AppendLine("REVENUE BY TARIFF");
            report.AppendLine("Tariff\tSessions\tPlaytime\tF&B Services\tTotal Revenue (VND)");
            foreach (TariffRevenueSummary item in GroupRevenueByTariffType(sessions))
                report.AppendLine($"{item.TariffType}\t{item.SessionCount}\t{item.PlayRevenue.ToString("N0", culture)}\t{item.ServiceRevenue.ToString("N0", culture)}\t{item.Revenue.ToString("N0", culture)}");

            return report.ToString();
        }

        public static string BuildRevenueCsvReport(
            IEnumerable<GamingSession> filteredSessions,
            DateTime fromDate,
            DateTime toDate,
            IReadOnlyDictionary<int, string>? stationNames = null)
        {
            ArgumentNullException.ThrowIfNull(filteredSessions);

            List<GamingSession> sessions = FilterCompletedRevenueSessions(filteredSessions, fromDate, toDate);
            var sb = new StringBuilder();
            sb.AppendLine("Session ID,Station,Member,Start Time,End Time,Tariff,Playtime (VND),F&B Services (VND),Total (VND),Status");

            foreach (GamingSession s in sessions)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    DBAuditLog.CsvEscape(s.SessionId.ToString(CultureInfo.InvariantCulture)),
                    DBAuditLog.CsvEscape(ResolveStationName(s.StationId, stationNames)),
                    DBAuditLog.CsvEscape(s.UserId.HasValue ? $"User #{s.UserId.Value}" : "Walk-in Guest"),
                    DBAuditLog.CsvEscape(s.StartTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)),
                    DBAuditLog.CsvEscape(s.EndTime?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) ?? string.Empty),
                    DBAuditLog.CsvEscape(s.TariffType),
                    DBAuditLog.CsvEscape(s.PlayCost.ToString("0.##", CultureInfo.InvariantCulture)),
                    DBAuditLog.CsvEscape(s.ServiceCost.ToString("0.##", CultureInfo.InvariantCulture)),
                    DBAuditLog.CsvEscape(s.TotalCost.ToString("0.##", CultureInfo.InvariantCulture)),
                    DBAuditLog.CsvEscape(s.Status)
                }));
            }

            sb.AppendLine();
            sb.AppendLine($"SUMMARY ({fromDate:dd/MM/yyyy} - {toDate:dd/MM/yyyy}),Sessions: {sessions.Count},,,,,{sessions.Sum(s => s.PlayCost).ToString("0.##", CultureInfo.InvariantCulture)},{sessions.Sum(s => s.ServiceCost).ToString("0.##", CultureInfo.InvariantCulture)},{sessions.Sum(s => s.TotalCost).ToString("0.##", CultureInfo.InvariantCulture)},");

            return sb.ToString();
        }

        public static string NormalizeTariffType(string? tariffType)
        {
            if (string.IsNullOrWhiteSpace(tariffType))
                return "Hourly";

            string trimmed = tariffType.Trim();
            if (trimmed.Equals("Hourly", StringComparison.OrdinalIgnoreCase))
                return "Hourly";
            if (trimmed.Equals("NightCombo", StringComparison.OrdinalIgnoreCase))
                return "NightCombo";
            if (trimmed.Equals("Tournament", StringComparison.OrdinalIgnoreCase))
                return "Tournament";
            if (trimmed.Equals("MemberTier", StringComparison.OrdinalIgnoreCase))
                return "MemberTier";

            throw new ArgumentException("Invalid tariff type (Hourly, NightCombo, Tournament, MemberTier).", nameof(tariffType));
        }

        public static bool IsWithinTariffHourWindow(DateTime timestamp, int? startHour, int? endHour)
        {
            if (!startHour.HasValue || !endHour.HasValue)
                return true;

            int s = Math.Clamp(startHour.Value, 0, 23);
            int e = Math.Clamp(endHour.Value, 0, 23);
            if (s == e) return true;

            int h = timestamp.Hour;
            return s > e ? (h >= s || h < e) : (h >= s && h < e);
        }

        public static TariffCalculatorBase CreateTariffCalculator(string? tariffType, string? memberTier = null) =>
            CreateTariffCalculator(tariffType, memberTier, configuredPlan: null, referenceTime: null);

        public static TariffCalculatorBase CreateTariffCalculator(
            string? tariffType,
            string? memberTier,
            TariffPlan? configuredPlan,
            DateTime? referenceTime = null)
        {
            if (string.IsNullOrWhiteSpace(tariffType))
                return BuildHourlyCalculator(configuredPlan, referenceTime);

            string trimmed = tariffType.Trim();
            if (trimmed.Equals("NightCombo", StringComparison.OrdinalIgnoreCase))
            {
                if (configuredPlan != null)
                {
                    decimal fixedPrice = configuredPlan.FixedPrice ?? NightComboTariff.DefaultFixedPrice;
                    int startH = configuredPlan.StartHour ?? NightComboTariff.DefaultStartHour;
                    int endH = configuredPlan.EndHour ?? NightComboTariff.DefaultEndHour;
                    return new NightComboTariff(fixedPrice, startH, endH, configuredPlan.PlanName);
                }
                return new NightComboTariff();
            }

            if (trimmed.Equals("Tournament", StringComparison.OrdinalIgnoreCase))
            {
                if (configuredPlan != null)
                {
                    double discount = configuredPlan.DiscountRate >= 0d && configuredPlan.DiscountRate <= 1d
                        ? configuredPlan.DiscountRate
                        : TournamentTariff.DefaultDiscountRate;
                    return new TournamentTariff(discount, configuredPlan.PlanName);
                }
                return new TournamentTariff();
            }

            if (trimmed.Equals("MemberTier", StringComparison.OrdinalIgnoreCase))
            {
                string tier = string.IsNullOrWhiteSpace(memberTier) ? "Standard" : memberTier.Trim();
                if (configuredPlan != null && configuredPlan.DiscountRate >= 0d && configuredPlan.DiscountRate <= 1d)
                {
                    string normalizedTier = MemberTierTariff.NormalizeTier(tier);
                    decimal goldRate = (decimal)configuredPlan.DiscountRate;
                    decimal effectiveRate = normalizedTier switch
                    {
                        "Gold" => goldRate,
                        "Silver" => Math.Abs(configuredPlan.DiscountRate - 0.15d) < 0.0001d
                            ? 0.10m
                            : Math.Clamp(Math.Round(goldRate * 0.65m, 2), 0m, 1m),
                        _ => 0m
                    };
                    return new MemberTierTariff(normalizedTier, effectiveRate);
                }
                return new MemberTierTariff(tier);
            }

            return BuildHourlyCalculator(configuredPlan, referenceTime);
        }

        private static HourlyTariff BuildHourlyCalculator(TariffPlan? configuredPlan, DateTime? referenceTime)
        {
            if (configuredPlan != null && configuredPlan.DiscountRate > 0d && configuredPlan.DiscountRate <= 1d)
            {
                DateTime checkTime = referenceTime ?? DateTime.Now;
                if (IsWithinTariffHourWindow(checkTime, configuredPlan.StartHour, configuredPlan.EndHour))
                {
                    return new HourlyTariff(configuredPlan.DiscountRate, configuredPlan.PlanName);
                }
            }
            return new HourlyTariff();
        }

        public static decimal ResolveEffectiveHourlyRate(
            string? tariffType,
            decimal basePricePerHour,
            DateTime referenceTime,
            out bool isHappyHourApplied,
            CenterProfile? profile = null)
        {
            isHappyHourApplied = false;
            if (basePricePerHour <= 0m)
                return 0m;

            string normalized = string.IsNullOrWhiteSpace(tariffType) ? "Hourly" : tariffType.Trim();
            if (!normalized.Equals("Hourly", StringComparison.OrdinalIgnoreCase))
                return basePricePerHour;

            var effectiveProfile = profile ?? CenterProfileService.Current;
            if (!HappyHourPricingEngine.IsHappyHour(referenceTime, effectiveProfile))
                return basePricePerHour;

            decimal happyRate = HappyHourPricingEngine.GetEffectiveHourlyRate(basePricePerHour, referenceTime, effectiveProfile);
            isHappyHourApplied = happyRate < basePricePerHour;
            return happyRate;
        }

        public TariffPlan? FindActivePlanForTariff(string? tariffType)
        {
            string normalized = string.IsNullOrWhiteSpace(tariffType) ? "Hourly" : tariffType.Trim();
            return GetAllPlans()
                .Where(p => string.Equals(p.TariffType, normalized, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.PlanId)
                .FirstOrDefault();
        }

        private static TariffPlan? QueryPlanInTransaction(SqlConnection conn, SqlTransaction trans, string tariffType)
        {
            const string sql = @"IF OBJECT_ID('dbo.TariffPlan', 'U') IS NOT NULL
                                     SELECT TOP 1 PlanId, PlanName, TariffType, FixedPrice, DiscountRate, StartHour, EndHour
                                     FROM dbo.TariffPlan
                                     WHERE LOWER(TariffType) = LOWER(@TariffType)
                                     ORDER BY PlanId DESC;";
            using var cmd = new SqlCommand(sql, conn, trans);
            cmd.Parameters.Add("@TariffType", SqlDbType.NVarChar, 50).Value = tariffType;
            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
                return null;

            return new TariffPlan
            {
                PlanId = reader.GetInt32(0),
                PlanName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                TariffType = reader.IsDBNull(2) ? tariffType : reader.GetString(2),
                FixedPrice = reader.IsDBNull(3) ? null : reader.GetDecimal(3),
                DiscountRate = reader.IsDBNull(4) ? 0d : reader.GetDouble(4),
                StartHour = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                EndHour = reader.IsDBNull(6) ? null : reader.GetInt32(6)
            };
        }

        private static bool HasSessionServiceOrderStatusColumn(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.SessionService', 'OrderStatus') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? val = cmd.ExecuteScalar();
            return val != null && val != DBNull.Value && Convert.ToInt32(val, CultureInfo.InvariantCulture) == 1;
        }

        private static SqlParameter CreateDecimalParameter(string name, decimal value)
        {
            return new SqlParameter(name, SqlDbType.Decimal)
            {
                Precision = 18,
                Scale = 2,
                Value = value
            };
        }

        private static GamingSession MapSession(SqlDataReader reader)
        {
            return new GamingSession
            {
                SessionId = reader.GetInt32(0),
                StationId = reader.GetInt32(1),
                UserId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                StartTime = reader.IsDBNull(3) ? DateTime.Now : reader.GetDateTime(3),
                EndTime = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                TariffType = reader.IsDBNull(5) ? "Hourly" : reader.GetString(5),
                PlayCost = reader.IsDBNull(6) ? 0m : reader.GetDecimal(6),
                ServiceCost = reader.IsDBNull(7) ? 0m : reader.GetDecimal(7),
                TotalCost = reader.IsDBNull(8) ? 0m : reader.GetDecimal(8),
                Status = reader.IsDBNull(9) ? "Active" : reader.GetString(9)
            };
        }


        private static void ValidateServiceItem(ServiceItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            item.ServiceName = (item.ServiceName ?? string.Empty).Trim();
            item.Category = string.IsNullOrWhiteSpace(item.Category) ? "Drinks" : item.Category.Trim();
            if (item.ServiceName.Length == 0 || item.ServiceName.Length > 100)
                throw new ArgumentException("Item name must be between 1 and 100 characters.");
            if (item.Category.Length > 50)
                throw new ArgumentException("Category cannot exceed 50 characters.");
            if (item.UnitPrice < 0m || item.StockQuantity < 0)
                throw new ArgumentException("Unit price and stock quantity cannot be negative.");
        }

        private static ServiceItem CopyServiceItem(ServiceItem item) => new()
        {
            ServiceId = item.ServiceId,
            ServiceName = item.ServiceName,
            Category = item.Category,
            UnitPrice = item.UnitPrice,
            StockQuantity = item.StockQuantity,
            IsActive = item.IsActive
        };

        public List<ServiceItem> GetLowStockItems(int threshold = 5)
        {
            if (threshold < 0)
                throw new ArgumentOutOfRangeException(nameof(threshold), "Low stock threshold cannot be negative.");
            return FilterLowStockItems(GetAllServiceItems(), threshold);
        }

        public static List<ServiceItem> FilterLowStockItems(IEnumerable<ServiceItem> items, int threshold = 5)
        {
            ArgumentNullException.ThrowIfNull(items);
            if (threshold < 0)
                throw new ArgumentOutOfRangeException(nameof(threshold), "Low stock threshold cannot be negative.");
            return items.Where(item => item != null && item.StockQuantity <= threshold).ToList();
        }

        public List<ServiceItem> GetAllServiceItems(bool activeOnly = false)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                string sql = @"SELECT ServiceId, ServiceName, Category, UnitPrice, StockQuantity, IsActive
                               FROM dbo.ServiceItem" + (activeOnly ? " WHERE IsActive = 1" : "") + " ORDER BY Category, ServiceName";
                using var cmd = new SqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                var items = new List<ServiceItem>();
                while (reader.Read())
                {
                    items.Add(new ServiceItem
                    {
                        ServiceId = reader.GetInt32(0),
                        ServiceName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                        Category = reader.IsDBNull(2) ? "Drinks" : reader.GetString(2),
                        UnitPrice = reader.IsDBNull(3) ? 0m : reader.GetDecimal(3),
                        StockQuantity = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                        IsActive = !reader.IsDBNull(5) && reader.GetBoolean(5)
                    });
                }
                return items;
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                lock (_fallbackLock)
                {
                    return _fallbackServiceItems.Where(s => !activeOnly || s.IsActive)
                        .OrderBy(s => s.Category).ThenBy(s => s.ServiceName)
                        .Select(CopyServiceItem).ToList();
                }
            }
        }

        public bool AddServiceItem(ServiceItem item)
        {
            ValidateServiceItem(item);
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string existsSql = @"SELECT COUNT(1) FROM dbo.ServiceItem
                    WHERE LOWER(LTRIM(RTRIM(ServiceName))) = LOWER(LTRIM(RTRIM(@ServiceName)))";
                using (var exists = new SqlCommand(existsSql, conn))
                {
                    exists.Parameters.Add("@ServiceName", SqlDbType.NVarChar, 100).Value = item.ServiceName;
                    if (Convert.ToInt32(exists.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                        throw new InvalidOperationException("An F&B item with the same name already exists.");
                }

                const string sql = @"INSERT INTO dbo.ServiceItem
                    (ServiceName, Category, UnitPrice, StockQuantity, IsActive)
                    OUTPUT INSERTED.ServiceId
                    VALUES (@ServiceName, @Category, @UnitPrice, @StockQuantity, @IsActive)";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@ServiceName", SqlDbType.NVarChar, 100).Value = item.ServiceName;
                cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 50).Value = item.Category;
                cmd.Parameters.Add(CreateDecimalParameter("@UnitPrice", item.UnitPrice));
                cmd.Parameters.Add("@StockQuantity", SqlDbType.Int).Value = item.StockQuantity;
                cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = item.IsActive;
                item.ServiceId = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                return item.ServiceId > 0;
            }
            catch (SqlException ex) when (opened && (ex.Number == 2627 || ex.Number == 2601))
            {
                throw new InvalidOperationException("An F&B item with the same name already exists.", ex);
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                lock (_fallbackLock)
                {
                    if (_fallbackServiceItems.Any(s => s.ServiceName.Trim().Equals(item.ServiceName, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("An F&B item with the same name already exists.");
                    item.ServiceId = _fallbackServiceItems.Count == 0 ? 1 : _fallbackServiceItems.Max(s => s.ServiceId) + 1;
                    _fallbackServiceItems.Add(CopyServiceItem(item));
                    return true;
                }
            }
        }

        public bool UpdateServiceItem(ServiceItem item) => UpdateServiceItem(item, null);

        public bool UpdateServiceItem(ServiceItem item, int? expectedStock)
        {
            ValidateServiceItem(item);
            if (item.ServiceId <= 0)
                throw new ArgumentOutOfRangeException(nameof(item.ServiceId));
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string existsSql = @"SELECT COUNT(1) FROM dbo.ServiceItem
                    WHERE ServiceId <> @ServiceId AND LOWER(LTRIM(RTRIM(ServiceName))) = LOWER(LTRIM(RTRIM(@ServiceName)))";
                using (var exists = new SqlCommand(existsSql, conn))
                {
                    exists.Parameters.Add("@ServiceId", SqlDbType.Int).Value = item.ServiceId;
                    exists.Parameters.Add("@ServiceName", SqlDbType.NVarChar, 100).Value = item.ServiceName;
                    if (Convert.ToInt32(exists.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                        throw new InvalidOperationException("This item name is already used by another item.");
                }
                const string sql = @"UPDATE dbo.ServiceItem SET ServiceName=@ServiceName, Category=@Category,
                    UnitPrice=@UnitPrice, StockQuantity=@StockQuantity, IsActive=@IsActive WHERE ServiceId=@ServiceId
                    AND (@ExpectedStock IS NULL OR StockQuantity=@ExpectedStock)";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@ServiceId", SqlDbType.Int).Value = item.ServiceId;
                cmd.Parameters.Add("@ServiceName", SqlDbType.NVarChar, 100).Value = item.ServiceName;
                cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 50).Value = item.Category;
                cmd.Parameters.Add(CreateDecimalParameter("@UnitPrice", item.UnitPrice));
                cmd.Parameters.Add("@StockQuantity", SqlDbType.Int).Value = item.StockQuantity;
                cmd.Parameters.Add("@ExpectedStock", SqlDbType.Int).Value = (object?)expectedStock ?? DBNull.Value;
                cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = item.IsActive;
                return cmd.ExecuteNonQuery() == 1;
            }
            catch (SqlException ex) when (opened && (ex.Number == 2627 || ex.Number == 2601))
            {
                throw new InvalidOperationException("This item name is already used by another item.", ex);
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                lock (_fallbackLock)
                {
                    if (_fallbackServiceItems.Any(s => s.ServiceId != item.ServiceId && s.ServiceName.Trim().Equals(item.ServiceName, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("This item name is already used by another item.");
                    int index = _fallbackServiceItems.FindIndex(s => s.ServiceId == item.ServiceId);
                    if (index < 0 || (expectedStock.HasValue && _fallbackServiceItems[index].StockQuantity != expectedStock.Value)) return false;
                    _fallbackServiceItems[index] = CopyServiceItem(item);
                    return true;
                }
            }
        }

        public bool ToggleServiceItemActive(int serviceId)
        {
            if (serviceId <= 0)
                throw new ArgumentOutOfRangeException(nameof(serviceId));
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = @"UPDATE dbo.ServiceItem SET IsActive = CASE WHEN IsActive = 1 THEN 0 ELSE 1 END
                                     OUTPUT INSERTED.IsActive WHERE ServiceId = @ServiceId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@ServiceId", SqlDbType.Int).Value = serviceId;
                return cmd.ExecuteScalar() is not null;
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                lock (_fallbackLock)
                {
                    ServiceItem? item = _fallbackServiceItems.FirstOrDefault(x => x.ServiceId == serviceId);
                    if (item is null) return false;
                    item.IsActive = !item.IsActive;
                    return true;
                }
            }
        }

        public bool RestockServiceItem(int serviceId, int addedQuantity)
        {
            if (serviceId <= 0)
                throw new ArgumentOutOfRangeException(nameof(serviceId));
            if (addedQuantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(addedQuantity), "Restock quantity must be greater than 0.");

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = @"UPDATE dbo.ServiceItem
                                     SET StockQuantity = StockQuantity + @AddedQuantity
                                     WHERE ServiceId = @ServiceId AND StockQuantity <= 2147483647 - @AddedQuantity";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@ServiceId", SqlDbType.Int).Value = serviceId;
                cmd.Parameters.Add("@AddedQuantity", SqlDbType.Int).Value = addedQuantity;
                return cmd.ExecuteNonQuery() == 1;
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                lock (_fallbackLock)
                {
                    ServiceItem? item = _fallbackServiceItems.FirstOrDefault(s => s.ServiceId == serviceId);
                    if (item == null) return false;
                    item.StockQuantity = checked(item.StockQuantity + addedQuantity);
                    return true;
                }
            }
        }

        private static SessionServiceDetail MapSessionService(SqlDataReader reader)
        {
            string status = "Pending";
            if (reader.FieldCount > 10 && !reader.IsDBNull(10))
                status = reader.GetString(10);

            return new SessionServiceDetail
            {
                SessionServiceId = reader.GetInt32(0),
                SessionId = reader.GetInt32(1),
                ServiceId = reader.GetInt32(2),
                ServiceName = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                Category = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                Quantity = reader.GetInt32(5),
                UnitPrice = reader.GetDecimal(6),
                TotalPrice = reader.GetDecimal(7),
                OrderedAt = reader.GetDateTime(8),
                Note = reader.IsDBNull(9) ? null : reader.GetString(9),
                OrderStatus = status
            };
        }

        public List<SessionServiceDetail> GetSessionServices(int sessionId)
        {
            if (sessionId <= 0)
                throw new ArgumentOutOfRangeException(nameof(sessionId));
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                bool hasStatus = HasSessionServiceOrderStatusColumn(conn);
                string sql = hasStatus
                    ? @"SELECT ss.SessionServiceId, ss.SessionId, ss.ServiceId, si.ServiceName,
                           si.Category, ss.Quantity, ss.UnitPrice, ss.TotalPrice, ss.OrderedAt, ss.Note, ss.OrderStatus
                        FROM dbo.SessionService ss INNER JOIN dbo.ServiceItem si ON ss.ServiceId = si.ServiceId
                        WHERE ss.SessionId = @SessionId ORDER BY ss.OrderedAt DESC, ss.SessionServiceId DESC"
                    : @"SELECT ss.SessionServiceId, ss.SessionId, ss.ServiceId, si.ServiceName,
                           si.Category, ss.Quantity, ss.UnitPrice, ss.TotalPrice, ss.OrderedAt, ss.Note
                        FROM dbo.SessionService ss INNER JOIN dbo.ServiceItem si ON ss.ServiceId = si.ServiceId
                        WHERE ss.SessionId = @SessionId ORDER BY ss.OrderedAt DESC, ss.SessionServiceId DESC";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                using var reader = cmd.ExecuteReader();
                var items = new List<SessionServiceDetail>();
                while (reader.Read()) items.Add(MapSessionService(reader));
                return items;
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                lock (_fallbackLock)
                {
                    return _fallbackSessionServices.Where(ss => ss.SessionId == sessionId)
                        .OrderByDescending(ss => ss.OrderedAt).ThenByDescending(ss => ss.SessionServiceId)
                        .Select(ss =>
                        {
                            ServiceItem? item = _fallbackServiceItems.FirstOrDefault(x => x.ServiceId == ss.ServiceId);
                            return new SessionServiceDetail
                            {
                                SessionServiceId = ss.SessionServiceId,
                                SessionId = ss.SessionId,
                                ServiceId = ss.ServiceId,
                                ServiceName = item?.ServiceName ?? string.Empty,
                                Category = item?.Category ?? string.Empty,
                                Quantity = ss.Quantity,
                                UnitPrice = ss.UnitPrice,
                                TotalPrice = ss.TotalPrice,
                                OrderedAt = ss.OrderedAt,
                                Note = ss.Note,
                                OrderStatus = ss.OrderStatus
                            };
                        }).ToList();
                }
            }
        }

        public List<PendingServiceOrderDetail> GetPendingServiceOrders(bool includeAllActiveSessionOrders = false)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                bool hasStatus = HasSessionServiceOrderStatusColumn(conn);
                string statusExpr = hasStatus ? "ISNULL(ss.OrderStatus, N'Pending')" : "N'Pending'";
                string statusFilter = (hasStatus && !includeAllActiveSessionOrders)
                    ? "AND ISNULL(ss.OrderStatus, N'Pending') = N'Pending'"
                    : string.Empty;

                string sql = $@"
                    SELECT ss.SessionServiceId, ss.SessionId, gs.StationId,
                           COALESCE(NULLIF(cs.StationName, N''), CONCAT(N'PC-', RIGHT(CONCAT('00', gs.StationId), 2))) AS StationName,
                           ss.ServiceId, si.ServiceName, si.Category,
                           ss.Quantity, ss.UnitPrice, ss.TotalPrice, ss.OrderedAt, ss.Note, {statusExpr} AS OrderStatus
                    FROM dbo.SessionService ss
                    INNER JOIN dbo.ServiceItem si ON ss.ServiceId = si.ServiceId
                    INNER JOIN dbo.GamingSession gs ON ss.SessionId = gs.SessionId
                    LEFT JOIN dbo.ComputerStation cs ON gs.StationId = cs.StationId
                    WHERE gs.Status = N'Active' {statusFilter}
                    ORDER BY ss.OrderedAt ASC, ss.SessionServiceId ASC;";

                using var cmd = new SqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                var list = new List<PendingServiceOrderDetail>();
                while (reader.Read())
                {
                    list.Add(new PendingServiceOrderDetail
                    {
                        SessionServiceId = reader.GetInt32(0),
                        SessionId = reader.GetInt32(1),
                        StationId = reader.GetInt32(2),
                        StationName = reader.IsDBNull(3) ? $"PC-{reader.GetInt32(2):D2}" : reader.GetString(3),
                        ServiceId = reader.GetInt32(4),
                        ServiceName = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                        Category = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                        Quantity = reader.GetInt32(7),
                        UnitPrice = reader.GetDecimal(8),
                        TotalPrice = reader.GetDecimal(9),
                        OrderedAt = reader.GetDateTime(10),
                        Note = reader.IsDBNull(11) ? null : reader.GetString(11),
                        OrderStatus = reader.IsDBNull(12) ? "Pending" : reader.GetString(12)
                    });
                }
                return list;
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                var stations = DBStation.GetFallbackStationsSnapshot()
                    .GroupBy(s => s.StationId)
                    .ToDictionary(g => g.Key, g => g.First().StationName);

                lock (_fallbackLock)
                {
                    var activeIds = _fallbackSessions
                        .Where(s => string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(s => s.SessionId, s => s.StationId);

                    return _fallbackSessionServices
                        .Where(ss => activeIds.ContainsKey(ss.SessionId)
                            && (includeAllActiveSessionOrders || string.Equals(ss.OrderStatus, "Pending", StringComparison.OrdinalIgnoreCase)))
                        .OrderBy(ss => ss.OrderedAt).ThenBy(ss => ss.SessionServiceId)
                        .Select(ss =>
                        {
                            int stId = activeIds[ss.SessionId];
                            ServiceItem? item = _fallbackServiceItems.FirstOrDefault(x => x.ServiceId == ss.ServiceId);
                            return new PendingServiceOrderDetail
                            {
                                SessionServiceId = ss.SessionServiceId,
                                SessionId = ss.SessionId,
                                StationId = stId,
                                StationName = stations.TryGetValue(stId, out string? n) ? n : $"PC-{stId:D2}",
                                ServiceId = ss.ServiceId,
                                ServiceName = item?.ServiceName ?? string.Empty,
                                Category = item?.Category ?? string.Empty,
                                Quantity = ss.Quantity,
                                UnitPrice = ss.UnitPrice,
                                TotalPrice = ss.TotalPrice,
                                OrderedAt = ss.OrderedAt,
                                Note = ss.Note,
                                OrderStatus = ss.OrderStatus
                            };
                        }).ToList();
                }
            }
        }

        public bool UpdateSessionServiceStatus(int sessionServiceId, string newStatus, out string message)
        {
            message = string.Empty;
            if (sessionServiceId <= 0)
            {
                message = "Invalid F&B order ID.";
                return false;
            }

            string normalized;
            try
            {
                normalized = SessionService.NormalizeOrderStatus(newStatus);
            }
            catch (ArgumentException ex)
            {
                message = ex.Message;
                return false;
            }

            if (string.Equals(normalized, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                message = "Orders can only be updated to Served or Cancelled (restock).";
                return false;
            }

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                if (!HasSessionServiceOrderStatusColumn(conn))
                {
                    message = "Database is missing the OrderStatus column on SessionService. Please run Database.sql migration.";
                    return false;
                }

                using var trans = conn.BeginTransaction();
                try
                {
                    int sessionId;
                    int serviceId;
                    int quantity;
                    decimal totalPrice;
                    string currentOrderStatus;
                    string sessionStatus;
                    string serviceName;

                    const string selectSql = @"
                        SELECT ss.SessionId, ss.ServiceId, ss.Quantity, ss.TotalPrice, ISNULL(ss.OrderStatus, N'Pending'),
                               gs.Status, si.ServiceName
                        FROM dbo.SessionService ss WITH (UPDLOCK, HOLDLOCK)
                        INNER JOIN dbo.GamingSession gs WITH (UPDLOCK, HOLDLOCK) ON ss.SessionId = gs.SessionId
                        INNER JOIN dbo.ServiceItem si WITH (UPDLOCK, HOLDLOCK) ON ss.ServiceId = si.ServiceId
                        WHERE ss.SessionServiceId = @Id;";

                    using (var selectCmd = new SqlCommand(selectSql, conn, trans))
                    {
                        selectCmd.Parameters.Add("@Id", SqlDbType.Int).Value = sessionServiceId;
                        using var reader = selectCmd.ExecuteReader();
                        if (!reader.Read())
                        {
                            message = "F&B order not found.";
                            return false;
                        }

                        sessionId = reader.GetInt32(0);
                        serviceId = reader.GetInt32(1);
                        quantity = reader.GetInt32(2);
                        totalPrice = reader.GetDecimal(3);
                        currentOrderStatus = reader.IsDBNull(4) ? "Pending" : reader.GetString(4);
                        sessionStatus = reader.IsDBNull(5) ? "Active" : reader.GetString(5);
                        serviceName = reader.IsDBNull(6) ? $"#{serviceId}" : reader.GetString(6);
                    }

                    if (!string.Equals(sessionStatus, "Active", StringComparison.OrdinalIgnoreCase))
                    {
                        message = "Session is already closed/settled; F&B order status cannot be changed.";
                        return false;
                    }

                    if (string.Equals(currentOrderStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                    {
                        message = "This F&B order was already cancelled and restocked.";
                        return false;
                    }

                    if (string.Equals(currentOrderStatus, "Served", StringComparison.OrdinalIgnoreCase))
                    {
                        message = string.Equals(normalized, "Served", StringComparison.OrdinalIgnoreCase)
                            ? "This F&B order is already marked as Served."
                            : "Order has already been served and cannot be cancelled or restocked.";
                        return false;
                    }

                    const string updateOrderSql = @"UPDATE dbo.SessionService SET OrderStatus = @OrderStatus WHERE SessionServiceId = @Id;";
                    using (var updateCmd = new SqlCommand(updateOrderSql, conn, trans))
                    {
                        updateCmd.Parameters.Add("@OrderStatus", SqlDbType.NVarChar, 20).Value = normalized;
                        updateCmd.Parameters.Add("@Id", SqlDbType.Int).Value = sessionServiceId;
                        if (updateCmd.ExecuteNonQuery() != 1)
                        {
                            message = "Unable to update F&B order status.";
                            return false;
                        }
                    }

                    if (string.Equals(normalized, "Cancelled", StringComparison.OrdinalIgnoreCase))
                    {
                        const string restoreStockSql = @"UPDATE dbo.ServiceItem
                                                         SET StockQuantity = StockQuantity + @Quantity
                                                         WHERE ServiceId = @ServiceId;";
                        using (var stockCmd = new SqlCommand(restoreStockSql, conn, trans))
                        {
                            stockCmd.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
                            stockCmd.Parameters.Add("@ServiceId", SqlDbType.Int).Value = serviceId;
                            stockCmd.ExecuteNonQuery();
                        }

                        const string recalcSessionSql = @"
                            UPDATE gs
                            SET ServiceCost = totals.NewServiceCost,
                                TotalCost = gs.PlayCost + totals.NewServiceCost
                            FROM dbo.GamingSession gs
                            CROSS APPLY (
                                SELECT ISNULL(SUM(ss.TotalPrice), 0) AS ActiveItemized
                                FROM dbo.SessionService ss
                                WHERE ss.SessionId = gs.SessionId AND ISNULL(ss.OrderStatus, N'Pending') <> N'Cancelled'
                            ) items
                            CROSS APPLY (
                                SELECT CASE
                                    WHEN gs.ServiceCost - @CancelledAmount > items.ActiveItemized
                                        THEN CASE WHEN gs.ServiceCost - @CancelledAmount > 0 THEN gs.ServiceCost - @CancelledAmount ELSE 0 END
                                    ELSE items.ActiveItemized
                                END AS NewServiceCost
                            ) totals
                            WHERE gs.SessionId = @SessionId;";
                        using (var sessionCmd = new SqlCommand(recalcSessionSql, conn, trans))
                        {
                            sessionCmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                            sessionCmd.Parameters.Add(CreateDecimalParameter("@CancelledAmount", totalPrice));
                            sessionCmd.ExecuteNonQuery();
                        }
                    }

                    trans.Commit();

                    bool isCancelled = string.Equals(normalized, "Cancelled", StringComparison.OrdinalIgnoreCase);
                    DBAuditLog.RecordSafe(
                        AuditActionType.OrderStatusChanged,
                        isCancelled
                            ? $"Cancelled F&B order #{sessionServiceId} ({quantity}x {serviceName}, session #{sessionId}) - restocked {quantity} and deducted {totalPrice:N0} VND"
                            : $"Marked F&B order #{sessionServiceId} ({quantity}x {serviceName}, session #{sessionId}) as Served",
                        targetEntity: "SessionService",
                        targetId: sessionServiceId.ToString(CultureInfo.InvariantCulture),
                        severity: isCancelled ? "Warning" : "Info",
                        connectionFactory: _connectionFactory);

                    message = isCancelled
                        ? $"Cancelled order #{sessionServiceId} ({quantity}x {serviceName}), restocked {quantity} item(s), and updated session total."
                        : $"Marked order #{sessionServiceId} ({quantity}x {serviceName}) as Served.";
                    return true;
                }
                catch
                {
                    try { trans.Rollback(); } catch { }
                    throw;
                }
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                bool isCancelled = string.Equals(normalized, "Cancelled", StringComparison.OrdinalIgnoreCase);
                string svcName;
                int qty;
                decimal amt;
                int sessId;
                lock (_fallbackLock)
                {
                    var order = _fallbackSessionServices.FirstOrDefault(x => x.SessionServiceId == sessionServiceId);
                    if (order == null)
                    {
                        message = "F&B order not found.";
                        return false;
                    }

                    var session = _fallbackSessions.FirstOrDefault(s => s.SessionId == order.SessionId);
                    if (session == null || !string.Equals(session.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    {
                        message = "Session is already closed/settled; F&B order status cannot be changed.";
                        return false;
                    }

                    if (string.Equals(order.OrderStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                    {
                        message = "This F&B order was already cancelled and restocked.";
                        return false;
                    }

                    if (string.Equals(order.OrderStatus, "Served", StringComparison.OrdinalIgnoreCase))
                    {
                        message = isCancelled
                            ? "Order has already been served and cannot be cancelled or restocked."
                            : "This F&B order is already marked as Served.";
                        return false;
                    }

                    var item = _fallbackServiceItems.FirstOrDefault(x => x.ServiceId == order.ServiceId);
                    svcName = item?.ServiceName ?? $"#{order.ServiceId}";
                    qty = order.Quantity;
                    amt = order.TotalPrice;
                    sessId = order.SessionId;
                    order.OrderStatus = normalized;

                    if (isCancelled)
                    {
                        if (item != null)
                            item.StockQuantity += order.Quantity;

                        decimal activeItemized = _fallbackSessionServices
                            .Where(s => s.SessionId == session.SessionId && !string.Equals(s.OrderStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                            .Sum(s => s.TotalPrice);
                        session.ServiceCost = Math.Max(activeItemized, Math.Max(0m, session.ServiceCost - order.TotalPrice));
                        session.TotalCost = session.PlayCost + session.ServiceCost;
                    }
                }

                DBAuditLog.RecordSafe(
                    AuditActionType.OrderStatusChanged,
                    isCancelled
                        ? $"Cancelled F&B order #{sessionServiceId} ({qty}x {svcName}, session #{sessId}) - restocked {qty}"
                        : $"Marked F&B order #{sessionServiceId} ({qty}x {svcName}, session #{sessId}) as Served",
                    targetEntity: "SessionService",
                    targetId: sessionServiceId.ToString(CultureInfo.InvariantCulture),
                    severity: isCancelled ? "Warning" : "Info",
                    connectionFactory: _connectionFactory);

                message = isCancelled
                    ? $"Cancelled order #{sessionServiceId} ({qty}x {svcName}), restocked {qty} item(s), and updated session total."
                    : $"Marked order #{sessionServiceId} ({qty}x {svcName}) as Served.";
                return true;
            }
        }

        public bool OrderServiceForSession(int sessionId, int serviceId, int quantity, string? note = null)
        {
            if (sessionId <= 0) throw new ArgumentOutOfRangeException(nameof(sessionId));
            if (serviceId <= 0) throw new ArgumentOutOfRangeException(nameof(serviceId));
            if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));

            string? cleanNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            if (cleanNote is { Length: > 255 })
                throw new ArgumentException("Note cannot exceed 255 characters.", nameof(note));

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();
                try
                {

                const string sessionSql = @"SELECT Status FROM dbo.GamingSession WITH (UPDLOCK, HOLDLOCK)
                                            WHERE SessionId = @SessionId";
                using (var cmd = new SqlCommand(sessionSql, conn, trans))
                {
                    cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                    string? status = cmd.ExecuteScalar() as string;
                    if (!string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Session does not exist or is already settled; cannot add more items.");
                }

                decimal unitPrice;
                using (var cmd = new SqlCommand(
                    @"SELECT ServiceName, UnitPrice, StockQuantity, IsActive FROM dbo.ServiceItem WITH (UPDLOCK, HOLDLOCK)
                      WHERE ServiceId = @ServiceId", conn, trans))
                {
                    cmd.Parameters.Add("@ServiceId", SqlDbType.Int).Value = serviceId;
                    using var reader = cmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Selected item not found.");
                    unitPrice = reader.GetDecimal(1);
                    var item = new ServiceItem
                    {
                        ServiceId = serviceId,
                        ServiceName = reader.IsDBNull(0) ? "" : reader.GetString(0),
                        UnitPrice = unitPrice,
                        StockQuantity = reader.GetInt32(2),
                        IsActive = reader.GetBoolean(3)
                    };
                    if (!item.IsActive)
                        throw new InvalidOperationException("This item is currently inactive.");
                    if (!item.IsAvailableForOrder(quantity))
                        throw new InvalidOperationException($"{item.ServiceName}: Only {item.StockQuantity} left in stock, insufficient for requested quantity.");
                }

                const string reduceSql = @"UPDATE dbo.ServiceItem SET StockQuantity = StockQuantity - @Quantity
                                           WHERE ServiceId = @ServiceId AND IsActive = 1 AND StockQuantity >= @Quantity";
                using (var cmd = new SqlCommand(reduceSql, conn, trans))
                {
                    cmd.Parameters.Add("@ServiceId", SqlDbType.Int).Value = serviceId;
                    cmd.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
                    if (cmd.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("Insufficient stock to place this order.");
                }

                var order = new SessionService
                {
                    SessionId = sessionId,
                    ServiceId = serviceId,
                    Quantity = quantity,
                    UnitPrice = unitPrice,
                    OrderedAt = DateTime.Now,
                    Note = cleanNote
                };
                order.TotalPrice = order.CalculateLineTotal();

                bool hasOrderStatus = HasSessionServiceOrderStatusColumn(conn, trans);
                string insertSql = hasOrderStatus
                    ? @"INSERT INTO dbo.SessionService
                        (SessionId, ServiceId, Quantity, UnitPrice, TotalPrice, OrderedAt, Note, OrderStatus)
                        OUTPUT INSERTED.SessionServiceId
                        VALUES (@SessionId, @ServiceId, @Quantity, @UnitPrice, @TotalPrice, @OrderedAt, @Note, N'Pending')"
                    : @"INSERT INTO dbo.SessionService
                        (SessionId, ServiceId, Quantity, UnitPrice, TotalPrice, OrderedAt, Note)
                        OUTPUT INSERTED.SessionServiceId
                        VALUES (@SessionId, @ServiceId, @Quantity, @UnitPrice, @TotalPrice, @OrderedAt, @Note)";
                using (var cmd = new SqlCommand(insertSql, conn, trans))
                {
                    cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                    cmd.Parameters.Add("@ServiceId", SqlDbType.Int).Value = serviceId;
                    cmd.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
                    cmd.Parameters.Add(CreateDecimalParameter("@UnitPrice", unitPrice));
                    cmd.Parameters.Add(CreateDecimalParameter("@TotalPrice", order.TotalPrice));
                    cmd.Parameters.Add("@OrderedAt", SqlDbType.DateTime).Value = order.OrderedAt;
                    cmd.Parameters.Add("@Note", SqlDbType.NVarChar, 255).Value = (object?)cleanNote ?? DBNull.Value;
                    object? orderId = cmd.ExecuteScalar();
                    if (orderId == null || orderId == DBNull.Value)
                        throw new InvalidOperationException("Failed to save F&B order.");
                }

                // Older sessions can include charges without itemized orders.
                string statusWhere = hasOrderStatus ? " AND ISNULL(ss.OrderStatus, N'Pending') <> N'Cancelled'" : string.Empty;
                string updateSessionSql = $@"UPDATE gs
                    SET ServiceCost = totals.Amount, TotalCost = gs.PlayCost + totals.Amount
                    FROM dbo.GamingSession gs
                    CROSS APPLY (SELECT ISNULL(SUM(ss.TotalPrice), 0) AS Itemized FROM dbo.SessionService ss
                                 WHERE ss.SessionId = gs.SessionId{statusWhere}) items
                    CROSS APPLY (SELECT CASE WHEN gs.ServiceCost + @Charge > items.Itemized
                                        THEN gs.ServiceCost + @Charge ELSE items.Itemized END AS Amount) totals
                    WHERE gs.SessionId = @SessionId";
                using (var cmd = new SqlCommand(updateSessionSql, conn, trans))
                {
                    cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                    cmd.Parameters.Add(CreateDecimalParameter("@Charge", order.TotalPrice));
                    if (cmd.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("Failed to update session service charges.");
                }

                    trans.Commit();
                    return true;
                }
                catch
                {
                    try { trans.Rollback(); } catch { }
                    throw;
                }
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                lock (_fallbackLock)
                {
                    GamingSession? session = _fallbackSessions.FirstOrDefault(s => s.SessionId == sessionId);
                    if (session == null || !string.Equals(session.Status, "Active", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Session does not exist or is already settled; cannot add more items.");
                    ServiceItem? item = _fallbackServiceItems.FirstOrDefault(s => s.ServiceId == serviceId);
                    if (item == null) throw new InvalidOperationException("Selected item not found.");
                    if (!item.IsActive) throw new InvalidOperationException("This item is currently inactive.");
                    if (!item.IsAvailableForOrder(quantity))
                        throw new InvalidOperationException($"{item.ServiceName}: Only {item.StockQuantity} left in stock, insufficient for requested quantity.");
                    var order = new SessionService
                    {
                        SessionServiceId = _fallbackSessionServices.Count == 0 ? 1 : _fallbackSessionServices.Max(s => s.SessionServiceId) + 1,
                        SessionId = sessionId, ServiceId = serviceId, Quantity = quantity,
                        UnitPrice = item.UnitPrice, OrderedAt = DateTime.Now, Note = cleanNote, OrderStatus = "Pending"
                    };
                    order.TotalPrice = order.CalculateLineTotal();
                    decimal itemized = _fallbackSessionServices
                        .Where(s => s.SessionId == sessionId && !string.Equals(s.OrderStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                        .Sum(s => s.TotalPrice);
                    decimal totalService = Math.Max(session.ServiceCost, itemized) + order.TotalPrice;
                    item.StockQuantity -= quantity;
                    _fallbackSessionServices.Add(order);
                    session.ServiceCost = totalService;
                    session.TotalCost = session.PlayCost + totalService;
                    return true;
                }
            }
        }

        public bool AddSession(GamingSession session)
        {
            ArgumentNullException.ThrowIfNull(session);

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = @"INSERT INTO dbo.GamingSession (StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status)
                                     OUTPUT INSERTED.SessionId
                                     VALUES (@StationId, @UserId, @StartTime, @EndTime, @TariffType, @PlayCost, @ServiceCost, @TotalCost, @Status)";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@StationId", SqlDbType.Int).Value = session.StationId;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = (object?)session.UserId ?? DBNull.Value;
                cmd.Parameters.Add("@StartTime", SqlDbType.DateTime).Value = session.StartTime;
                cmd.Parameters.Add("@EndTime", SqlDbType.DateTime).Value = (object?)session.EndTime ?? DBNull.Value;
                cmd.Parameters.Add("@TariffType", SqlDbType.NVarChar, 50).Value = session.TariffType;
                cmd.Parameters.Add(CreateDecimalParameter("@PlayCost", session.PlayCost));
                cmd.Parameters.Add(CreateDecimalParameter("@ServiceCost", session.ServiceCost));
                cmd.Parameters.Add(CreateDecimalParameter("@TotalCost", session.TotalCost));
                cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = session.Status;

                object? insertedId = cmd.ExecuteScalar();
                if (insertedId != null && insertedId != DBNull.Value)
                {
                    session.SessionId = Convert.ToInt32(insertedId, CultureInfo.InvariantCulture);
                    return true;
                }
                return false;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    session.SessionId = _fallbackSessions.Count > 0 ? _fallbackSessions.Max(s => s.SessionId) + 1 : 1;
                    _fallbackSessions.Insert(0, session);
                    return true;
                }
            }
        }

        public bool DeleteSession(int sessionId)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();
                try
                {

                const string cleanupSql = @"IF OBJECT_ID('dbo.SessionService', 'U') IS NOT NULL
                                                DELETE FROM dbo.SessionService WHERE SessionId = @SessionId;
                                            IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                                                DELETE FROM dbo.WalletTransaction WHERE SessionId = @SessionId;
                                            DELETE FROM dbo.GamingSession WHERE SessionId = @SessionId;";
                using var cmd = new SqlCommand(cleanupSql, conn, trans);
                cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                int affected = cmd.ExecuteNonQuery();
                trans.Commit();
                return affected > 0;
            }
            catch
            {
                try { trans.Rollback(); } catch { }
                throw;
            }
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackSessions.RemoveAll(s => s.SessionId == sessionId) > 0;
                }
            }
        }

        public GamingSession? GetActiveSession(int stationId)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                bool hasOrderStatus = HasSessionServiceOrderStatusColumn(conn);
                string statusFilter = hasOrderStatus ? " AND ISNULL(ss.OrderStatus, N'Pending') <> N'Cancelled'" : string.Empty;
                string sql = $@"IF OBJECT_ID('dbo.SessionService', 'U') IS NOT NULL
                                     SELECT TOP 1
                                         gs.SessionId, gs.StationId, gs.UserId, gs.StartTime, gs.EndTime, gs.TariffType, gs.PlayCost,
                                         CASE
                                             WHEN ISNULL((SELECT SUM(ss.TotalPrice) FROM dbo.SessionService ss WHERE ss.SessionId = gs.SessionId{statusFilter}), 0) > gs.ServiceCost
                                             THEN ISNULL((SELECT SUM(ss.TotalPrice) FROM dbo.SessionService ss WHERE ss.SessionId = gs.SessionId{statusFilter}), 0)
                                             ELSE gs.ServiceCost
                                         END AS ServiceCost,
                                         gs.TotalCost, gs.Status
                                     FROM dbo.GamingSession gs
                                     WHERE gs.StationId = @StationId AND gs.Status = N'Active'
                                     ORDER BY gs.SessionId DESC;
                                 ELSE
                                     SELECT TOP 1 SessionId, StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status
                                     FROM dbo.GamingSession
                                     WHERE StationId = @StationId AND Status = N'Active'
                                     ORDER BY SessionId DESC;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return MapSession(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackSessions.Find(s => s.StationId == stationId && s.Status == "Active");
                }
            }
        }

        public List<GamingSession> GetActiveSessions()
        {
            var list = new List<GamingSession>();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                bool hasOrderStatus = HasSessionServiceOrderStatusColumn(conn);
                string statusFilter = hasOrderStatus ? " AND ISNULL(ss.OrderStatus, N'Pending') <> N'Cancelled'" : string.Empty;
                string sql = $@"IF OBJECT_ID('dbo.SessionService', 'U') IS NOT NULL
                                     SELECT
                                         gs.SessionId, gs.StationId, gs.UserId, gs.StartTime, gs.EndTime, gs.TariffType, gs.PlayCost,
                                         CASE
                                             WHEN ISNULL((SELECT SUM(ss.TotalPrice) FROM dbo.SessionService ss WHERE ss.SessionId = gs.SessionId{statusFilter}), 0) > gs.ServiceCost
                                             THEN ISNULL((SELECT SUM(ss.TotalPrice) FROM dbo.SessionService ss WHERE ss.SessionId = gs.SessionId{statusFilter}), 0)
                                             ELSE gs.ServiceCost
                                         END AS ServiceCost,
                                         gs.TotalCost, gs.Status
                                     FROM dbo.GamingSession gs
                                     WHERE gs.Status = N'Active'
                                     ORDER BY gs.SessionId DESC;
                                 ELSE
                                     SELECT SessionId, StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status
                                     FROM dbo.GamingSession
                                     WHERE Status = N'Active'
                                     ORDER BY SessionId DESC;";
                using var cmd = new SqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(MapSession(reader));
                }
                return list;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackSessions.FindAll(s => s.Status == "Active");
                }
            }
        }

        public bool StartSession(GamingSession session)
        {
            ArgumentNullException.ThrowIfNull(session);
            session.Status = "Active";
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = @"INSERT INTO dbo.GamingSession (StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status)
                                     OUTPUT INSERTED.SessionId
                                     VALUES (@StationId, @UserId, @StartTime, NULL, @TariffType, 0, 0, 0, N'Active')";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@StationId", SqlDbType.Int).Value = session.StationId;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = (object?)session.UserId ?? DBNull.Value;
                cmd.Parameters.Add("@StartTime", SqlDbType.DateTime).Value = session.StartTime;
                cmd.Parameters.Add("@TariffType", SqlDbType.NVarChar, 50).Value = session.TariffType;

                object? newId = cmd.ExecuteScalar();
                if (newId != null && newId != DBNull.Value)
                {
                    session.SessionId = Convert.ToInt32(newId, CultureInfo.InvariantCulture);
                    return true;
                }
                return false;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    session.SessionId = _fallbackSessions.Count > 0 ? _fallbackSessions.Max(s => s.SessionId) + 1 : 1;
                    _fallbackSessions.Insert(0, session);
                    return true;
                }
            }
        }

        public bool CompleteSession(int sessionId, DateTime endTime, decimal playCost, decimal serviceCost, decimal totalCost)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = @"UPDATE dbo.GamingSession
                                     SET EndTime = @EndTime, PlayCost = @PlayCost, ServiceCost = @ServiceCost, TotalCost = @TotalCost, Status = N'Completed'
                                     WHERE SessionId = @SessionId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@EndTime", SqlDbType.DateTime).Value = endTime;
                cmd.Parameters.Add(CreateDecimalParameter("@PlayCost", playCost));
                cmd.Parameters.Add(CreateDecimalParameter("@ServiceCost", serviceCost));
                cmd.Parameters.Add(CreateDecimalParameter("@TotalCost", totalCost));
                cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;

                return cmd.ExecuteNonQuery() > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var session = _fallbackSessions.Find(s => s.SessionId == sessionId);
                    if (session != null)
                    {
                        session.EndTime = endTime;
                        session.PlayCost = playCost;
                        session.ServiceCost = serviceCost;
                        session.TotalCost = totalCost;
                        session.Status = "Completed";
                        return true;
                    }
                    return false;
                }
            }
        }

        public GamingSession OpenStationSession(
            int stationId,
            int? userId,
            string tariffType,
            DateTime? startTime = null,
            decimal minimumRequiredBalance = 1m)
        {
            if (stationId <= 0)
                throw new ArgumentException("Invalid station ID.", nameof(stationId));

            string normalizedTariff = NormalizeTariffType(tariffType);
            if (string.Equals(normalizedTariff, "MemberTier", StringComparison.OrdinalIgnoreCase) && !userId.HasValue)
                throw new InvalidOperationException("MemberTier tariff requires a registered member account.");

            DateTime effectiveStart = startTime ?? DateTime.Now;
            decimal requiredFloor = minimumRequiredBalance > 0m ? minimumRequiredBalance : 1m;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();
                try
                {

                string stationName;
                string stationStatus;
                const string stationSql = @"SELECT StationName, Status
                                            FROM dbo.ComputerStation WITH (UPDLOCK, HOLDLOCK)
                                            WHERE StationId = @StationId";
                using (var stationCmd = new SqlCommand(stationSql, conn, trans))
                {
                    stationCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    using var reader = stationCmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Selected station not found.");

                    stationName = reader.IsDBNull(0) ? $"PC-{stationId:D2}" : reader.GetString(0);
                    stationStatus = reader.IsDBNull(1) ? "Available" : reader.GetString(1);
                }

                int activeCount;
                const string activeSql = @"SELECT COUNT(1)
                                           FROM dbo.GamingSession WITH (UPDLOCK, HOLDLOCK)
                                           WHERE StationId = @StationId AND Status = N'Active'";
                using (var activeCmd = new SqlCommand(activeSql, conn, trans))
                {
                    activeCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    object? countObj = activeCmd.ExecuteScalar();
                    activeCount = countObj != null && countObj != DBNull.Value
                        ? Convert.ToInt32(countObj, CultureInfo.InvariantCulture)
                        : 0;
                }

                if (string.Equals(stationStatus, "InUse", StringComparison.OrdinalIgnoreCase) || activeCount > 0)
                    throw new StationInUseException(stationId, stationName);

                if (!string.Equals(stationStatus, "Available", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Station {stationName} is currently '{stationStatus}' and cannot be started.");

                if (userId.HasValue)
                {
                    bool hasIsActive;
                    using (var colCmd = new SqlCommand("SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'IsActive') IS NOT NULL THEN 1 ELSE 0 END", conn, trans))
                    {
                        object? colObj = colCmd.ExecuteScalar();
                        hasIsActive = colObj != null && colObj != DBNull.Value && Convert.ToInt32(colObj, CultureInfo.InvariantCulture) == 1;
                    }

                    string userSql = hasIsActive
                        ? @"SELECT Username, Balance, IsActive FROM dbo.AppUser WITH (UPDLOCK, HOLDLOCK) WHERE UserId = @UserId"
                        : @"SELECT Username, Balance FROM dbo.AppUser WITH (UPDLOCK, HOLDLOCK) WHERE UserId = @UserId";

                    using var userCmd = new SqlCommand(userSql, conn, trans);
                    userCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId.Value;
                    using var userReader = userCmd.ExecuteReader();
                    if (!userReader.Read())
                        throw new InvalidOperationException("Member account not found.");

                    string username = userReader.IsDBNull(0) ? string.Empty : userReader.GetString(0);
                    decimal balance = userReader.IsDBNull(1) ? 0m : userReader.GetDecimal(1);
                    bool isActive = !hasIsActive || userReader.IsDBNull(2) || userReader.GetBoolean(2);

                    if (!isActive)
                        throw new InvalidOperationException($"Account '{username}' is currently locked and cannot start a session.");

                    if (balance <= 0m || balance < requiredFloor)
                        throw new InsufficientBalanceException(balance, requiredFloor);
                }

                int sessionId;
                const string insertSessionSql = @"INSERT INTO dbo.GamingSession
                                                      (StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status)
                                                  OUTPUT INSERTED.SessionId
                                                  VALUES
                                                      (@StationId, @UserId, @StartTime, NULL, @TariffType, 0, 0, 0, N'Active')";
                using (var insertCmd = new SqlCommand(insertSessionSql, conn, trans))
                {
                    insertCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    insertCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = (object?)userId ?? DBNull.Value;
                    insertCmd.Parameters.Add("@StartTime", SqlDbType.DateTime).Value = effectiveStart;
                    insertCmd.Parameters.Add("@TariffType", SqlDbType.NVarChar, 50).Value = normalizedTariff;

                    object? newSessionId = insertCmd.ExecuteScalar();
                    if (newSessionId == null || newSessionId == DBNull.Value)
                        throw new InvalidOperationException("Failed to create a new gaming session.");

                    sessionId = Convert.ToInt32(newSessionId, CultureInfo.InvariantCulture);
                }

                const string updateStationSql = @"UPDATE dbo.ComputerStation
                                                  SET Status = N'InUse'
                                                  WHERE StationId = @StationId";
                using (var updateStationCmd = new SqlCommand(updateStationSql, conn, trans))
                {
                    updateStationCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    if (updateStationCmd.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("Failed to update station status.");
                }

                trans.Commit();

                return new GamingSession
                {
                    SessionId = sessionId,
                    StationId = stationId,
                    UserId = userId,
                    StartTime = effectiveStart,
                    EndTime = null,
                    TariffType = normalizedTariff,
                    PlayCost = 0m,
                    ServiceCost = 0m,
                    TotalCost = 0m,
                    Status = "Active"
                };
            }
            catch
            {
                try { trans.Rollback(); } catch { }
                throw;
            }
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException or StationInUseException or InsufficientBalanceException))
            {
                lock (_fallbackLock)
                {
                    if (_fallbackSessions.Any(s => s.StationId == stationId && s.Status == "Active"))
                        throw new StationInUseException(stationId, $"PC-{stationId:D2}");

                    var newSession = new GamingSession
                    {
                        SessionId = _fallbackSessions.Count > 0 ? _fallbackSessions.Max(s => s.SessionId) + 1 : 1,
                        StationId = stationId,
                        UserId = userId,
                        StartTime = effectiveStart,
                        EndTime = null,
                        TariffType = normalizedTariff,
                        PlayCost = 0m,
                        ServiceCost = 0m,
                        TotalCost = 0m,
                        Status = "Active"
                    };
                    _fallbackSessions.Insert(0, newSession);
                    return newSession;
                }
            }
        }

        public SessionCloseResult CloseStationSession(
            int stationId,
            decimal basePricePerHour,
            DateTime? endTime = null,
            bool allowCashSupplement = false,
            int? fallbackUserId = null,
            string? fallbackTariffType = null,
            DateTime? fallbackStartTime = null,
            int? processedByUserId = null)
        {
            if (stationId <= 0)
                throw new ArgumentException("Invalid station ID.", nameof(stationId));
            if (basePricePerHour < 0m)
                throw new ArgumentOutOfRangeException(nameof(basePricePerHour), "Hourly base rate cannot be negative.");

            DateTime effectiveEnd = endTime ?? DateTime.Now;
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();
                try
                {

                string stationName;
                string stationStatus;
                const string stationSql = @"SELECT StationName, Status
                                            FROM dbo.ComputerStation WITH (UPDLOCK, HOLDLOCK)
                                            WHERE StationId = @StationId";
                using (var stationCmd = new SqlCommand(stationSql, conn, trans))
                {
                    stationCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    using var reader = stationCmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Selected station not found.");

                    stationName = reader.IsDBNull(0) ? $"PC-{stationId:D2}" : reader.GetString(0);
                    stationStatus = reader.IsDBNull(1) ? "Available" : reader.GetString(1);
                }

                int sessionId = 0;
                int? userId = fallbackUserId;
                DateTime startTime = fallbackStartTime ?? effectiveEnd.AddHours(-1.5);
                string tariffType = string.IsNullOrWhiteSpace(fallbackTariffType) ? "Hourly" : fallbackTariffType.Trim();
                decimal existingServiceCost = 0m;

                const string activeSql = @"SELECT TOP 1 SessionId, UserId, StartTime, TariffType, ServiceCost
                                           FROM dbo.GamingSession WITH (UPDLOCK, HOLDLOCK)
                                           WHERE StationId = @StationId AND Status = N'Active'
                                           ORDER BY SessionId DESC";
                using (var activeCmd = new SqlCommand(activeSql, conn, trans))
                {
                    activeCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    using var reader = activeCmd.ExecuteReader();
                    if (reader.Read())
                    {
                        sessionId = reader.GetInt32(0);
                        userId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                        startTime = reader.IsDBNull(2) ? startTime : reader.GetDateTime(2);
                        tariffType = reader.IsDBNull(3) ? "Hourly" : reader.GetString(3);
                        existingServiceCost = reader.IsDBNull(4) ? 0m : reader.GetDecimal(4);
                    }
                    else if (!string.Equals(stationStatus, "InUse", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Station {stationName} does not have an active session.");
                    }
                }

                decimal serviceCost = existingServiceCost;
                if (sessionId > 0)
                {
                    bool hasOrderStatus = HasSessionServiceOrderStatusColumn(conn, trans);
                    string activeOrderFilter = hasOrderStatus ? " AND ISNULL(OrderStatus, N'Pending') <> N'Cancelled'" : string.Empty;
                    string serviceSql = $@"IF OBJECT_ID('dbo.SessionService', 'U') IS NOT NULL
                                               SELECT COUNT(1), ISNULL(SUM(TotalPrice), 0)
                                               FROM dbo.SessionService
                                               WHERE SessionId = @SessionId{activeOrderFilter}
                                           ELSE
                                               SELECT 0, CAST(0 AS DECIMAL(18,2));";
                    using var svcCmd = new SqlCommand(serviceSql, conn, trans);
                    svcCmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                    using var svcReader = svcCmd.ExecuteReader();
                    if (svcReader.Read())
                    {
                        int itemCount = svcReader.IsDBNull(0) ? 0 : svcReader.GetInt32(0);
                        decimal itemSum = svcReader.IsDBNull(1) ? 0m : svcReader.GetDecimal(1);
                        if (itemCount > 0)
                        {
                            serviceCost = Math.Max(existingServiceCost, itemSum);
                        }
                    }
                }

                string? username = null;
                decimal balanceBefore = 0m;
                string memberTier = "Standard";

                if (userId.HasValue)
                {
                    const string userSql = @"SELECT Username, Balance, MemberTier
                                             FROM dbo.AppUser WITH (UPDLOCK, HOLDLOCK)
                                             WHERE UserId = @UserId";
                    using var userCmd = new SqlCommand(userSql, conn, trans);
                    userCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId.Value;
                    using var userReader = userCmd.ExecuteReader();
                    if (!userReader.Read())
                        throw new InvalidOperationException("Member account for this session was not found.");

                    username = userReader.IsDBNull(0) ? string.Empty : userReader.GetString(0);
                    balanceBefore = userReader.IsDBNull(1) ? 0m : userReader.GetDecimal(1);
                    memberTier = userReader.IsDBNull(2) ? "Standard" : userReader.GetString(2);
                }

                var centerProfile = CenterProfileService.Current;
                TariffPlan? configuredPlan = QueryPlanInTransaction(conn, trans, tariffType);
                decimal appliedHourlyRate = ResolveEffectiveHourlyRate(tariffType, basePricePerHour, effectiveEnd, out bool isHappyHourApplied, centerProfile);
                TariffPlan? planForCalculator = isHappyHourApplied && tariffType.Equals("Hourly", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : configuredPlan;
                TariffCalculatorBase calculator = CreateTariffCalculator(tariffType, memberTier, planForCalculator, effectiveEnd);
                decimal playCost = calculator.CalculateCost(startTime, effectiveEnd, appliedHourlyRate);
                decimal totalCost = playCost + serviceCost;
                string tariffDisplayName = isHappyHourApplied
                    ? $"{calculator.TariffName} (Happy Hours -{centerProfile.HappyHourDiscountPercent:0.##}%)"
                    : calculator.TariffName;

                decimal walletDeducted = 0m;
                decimal cashDue = totalCost;
                decimal? balanceAfter = null;

                if (userId.HasValue)
                {
                    if (balanceBefore < totalCost)
                    {
                        if (!allowCashSupplement)
                            throw new InsufficientBalanceException(balanceBefore, totalCost);

                        walletDeducted = balanceBefore;
                        cashDue = totalCost - walletDeducted;
                        balanceAfter = 0m;
                    }
                    else
                    {
                        walletDeducted = totalCost;
                        cashDue = 0m;
                        balanceAfter = balanceBefore - walletDeducted;
                    }

                    if (walletDeducted > 0m)
                    {
                        const string deductSql = @"UPDATE dbo.AppUser
                                                   SET Balance = Balance - @Amount
                                                   WHERE UserId = @UserId AND Balance >= @Amount";
                        using var deductCmd = new SqlCommand(deductSql, conn, trans);
                        deductCmd.Parameters.Add(CreateDecimalParameter("@Amount", walletDeducted));
                        deductCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId.Value;
                        if (deductCmd.ExecuteNonQuery() != 1)
                            throw new InsufficientBalanceException(balanceBefore, totalCost);
                    }
                }

                if (sessionId > 0)
                {
                    const string completeSql = @"UPDATE dbo.GamingSession
                                                 SET EndTime = @EndTime,
                                                     PlayCost = @PlayCost,
                                                     ServiceCost = @ServiceCost,
                                                     TotalCost = @TotalCost,
                                                     Status = N'Completed'
                                                 WHERE SessionId = @SessionId AND Status = N'Active'";
                    using var completeCmd = new SqlCommand(completeSql, conn, trans);
                    completeCmd.Parameters.Add("@EndTime", SqlDbType.DateTime).Value = effectiveEnd;
                    completeCmd.Parameters.Add(CreateDecimalParameter("@PlayCost", playCost));
                    completeCmd.Parameters.Add(CreateDecimalParameter("@ServiceCost", serviceCost));
                    completeCmd.Parameters.Add(CreateDecimalParameter("@TotalCost", totalCost));
                    completeCmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                    if (completeCmd.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("This session has already been closed.");
                }
                else
                {
                    const string insertCompletedSql = @"INSERT INTO dbo.GamingSession
                                                            (StationId, UserId, StartTime, EndTime, TariffType, PlayCost, ServiceCost, TotalCost, Status)
                                                        OUTPUT INSERTED.SessionId
                                                        VALUES
                                                            (@StationId, @UserId, @StartTime, @EndTime, @TariffType, @PlayCost, @ServiceCost, @TotalCost, N'Completed')";
                    using var insertCmd = new SqlCommand(insertCompletedSql, conn, trans);
                    insertCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    insertCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = (object?)userId ?? DBNull.Value;
                    insertCmd.Parameters.Add("@StartTime", SqlDbType.DateTime).Value = startTime;
                    insertCmd.Parameters.Add("@EndTime", SqlDbType.DateTime).Value = effectiveEnd;
                    insertCmd.Parameters.Add("@TariffType", SqlDbType.NVarChar, 50).Value = tariffType;
                    insertCmd.Parameters.Add(CreateDecimalParameter("@PlayCost", playCost));
                    insertCmd.Parameters.Add(CreateDecimalParameter("@ServiceCost", serviceCost));
                    insertCmd.Parameters.Add(CreateDecimalParameter("@TotalCost", totalCost));

                    object? newSessionId = insertCmd.ExecuteScalar();
                    sessionId = newSessionId != null && newSessionId != DBNull.Value
                        ? Convert.ToInt32(newSessionId, CultureInfo.InvariantCulture)
                        : 0;
                }

                if (userId.HasValue && walletDeducted > 0m && balanceAfter.HasValue)
                {
                    string paymentMethod = cashDue > 0m ? "Member Wallet + Cash" : "Member Wallet";
                    string description = cashDue > 0m
                        ? $"Session checkout {stationName} (#{sessionId}) - wallet deducted {walletDeducted:N0} VND, cash due {cashDue:N0} VND"
                        : $"Session checkout {stationName} (#{sessionId}) via Member Wallet";

                    const string walletTxSql = @"IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                                                 BEGIN
                                                     DECLARE @SafeCreatedBy INT = CASE
                                                         WHEN @CreatedByUserId IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.AppUser WHERE UserId = @CreatedByUserId)
                                                         THEN @CreatedByUserId
                                                         ELSE NULL
                                                     END;
                                                     INSERT INTO dbo.WalletTransaction
                                                         (UserId, SessionId, TransactionType, Amount, BalanceBefore, BalanceAfter, PaymentMethod, Description, CreatedByUserId)
                                                     VALUES
                                                         (@UserId, @SessionId, N'SessionPayment', @Amount, @BalanceBefore, @BalanceAfter, @PaymentMethod, @Description, @SafeCreatedBy);
                                                 END";
                    using var txCmd = new SqlCommand(walletTxSql, conn, trans);
                    txCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId.Value;
                    txCmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                    txCmd.Parameters.Add(CreateDecimalParameter("@Amount", walletDeducted));
                    txCmd.Parameters.Add(CreateDecimalParameter("@BalanceBefore", balanceBefore));
                    txCmd.Parameters.Add(CreateDecimalParameter("@BalanceAfter", balanceAfter.Value));
                    txCmd.Parameters.Add("@PaymentMethod", SqlDbType.NVarChar, 50).Value = paymentMethod;
                    txCmd.Parameters.Add("@Description", SqlDbType.NVarChar, 255).Value = description;
                    txCmd.Parameters.Add("@CreatedByUserId", SqlDbType.Int).Value = (object?)processedByUserId ?? DBNull.Value;
                    txCmd.ExecuteNonQuery();
                }

                const string resetStationSql = @"UPDATE dbo.ComputerStation
                                                 SET Status = N'Available'
                                                 WHERE StationId = @StationId";
                using (var resetCmd = new SqlCommand(resetStationSql, conn, trans))
                {
                    resetCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    resetCmd.ExecuteNonQuery();
                }

                trans.Commit();

                DBAuditLog.RecordSafe(
                    AuditActionType.SessionClose,
                    $"Closed session #{sessionId} ({stationName}) | Tariff: {tariffDisplayName} | Playtime: {playCost:N0} VND + F&B: {serviceCost:N0} VND = {totalCost:N0} VND | Wallet: {walletDeducted:N0} VND | Cash: {cashDue:N0} VND",
                    targetEntity: "GamingSession",
                    targetId: sessionId.ToString(CultureInfo.InvariantCulture),
                    severity: cashDue > 0m ? "Warning" : "Info",
                    actorUserId: processedByUserId,
                    connectionFactory: _connectionFactory);

                return new SessionCloseResult
                {
                    SessionId = sessionId,
                    StationId = stationId,
                    StationName = stationName,
                    UserId = userId,
                    Username = username,
                    TariffType = tariffType,
                    TariffDisplayName = tariffDisplayName,
                    StartTime = startTime,
                    EndTime = effectiveEnd,
                    AppliedHourlyRate = appliedHourlyRate,
                    IsHappyHourApplied = isHappyHourApplied,
                    VatPercent = centerProfile.DefaultVatPercent,
                    PlayCost = playCost,
                    ServiceCost = serviceCost,
                    TotalCost = totalCost,
                    WalletDeducted = walletDeducted,
                    CashDue = cashDue,
                    RemainingBalance = balanceAfter
                };
            }
            catch
            {
                try { trans.Rollback(); } catch { }
                throw;
            }
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException or StationInUseException or InsufficientBalanceException))
            {
                SessionCloseResult offlineResult;
                lock (_fallbackLock)
                {
                    var active = _fallbackSessions.Find(s => s.StationId == stationId && s.Status == "Active");
                    DateTime startTime = active?.StartTime ?? fallbackStartTime ?? effectiveEnd.AddHours(-1.5);
                    int? userId = active?.UserId ?? fallbackUserId;
                    string tariffType = active?.TariffType ?? (string.IsNullOrWhiteSpace(fallbackTariffType) ? "Hourly" : fallbackTariffType);
                    decimal serviceCost = active?.ServiceCost ?? 0m;

                    var centerProfile = CenterProfileService.Current;
                    TariffPlan? configuredPlan = _fallbackPlans
                        .Where(p => string.Equals(p.TariffType, tariffType, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(p => p.PlanId)
                        .FirstOrDefault();
                    decimal appliedHourlyRate = ResolveEffectiveHourlyRate(tariffType, basePricePerHour, effectiveEnd, out bool isHappyHourApplied, centerProfile);
                    TariffPlan? planForCalculator = isHappyHourApplied && tariffType.Equals("Hourly", StringComparison.OrdinalIgnoreCase)
                        ? null
                        : configuredPlan;
                    TariffCalculatorBase calculator = CreateTariffCalculator(tariffType, "Standard", planForCalculator, effectiveEnd);
                    decimal playCost = calculator.CalculateCost(startTime, effectiveEnd, appliedHourlyRate);
                    decimal totalCost = playCost + serviceCost;
                    string tariffDisplayName = isHappyHourApplied
                        ? $"{calculator.TariffName} (Happy Hours -{centerProfile.HappyHourDiscountPercent:0.##}%)"
                        : calculator.TariffName;

                    if (active != null)
                    {
                        active.EndTime = effectiveEnd;
                        active.PlayCost = playCost;
                        active.ServiceCost = serviceCost;
                        active.TotalCost = totalCost;
                        active.Status = "Completed";
                    }

                    string fallbackStationName = DBStation.GetFallbackStationsSnapshot()
                        .FirstOrDefault(s => s.StationId == stationId)?.StationName ?? $"PC-{stationId:D2}";

                    offlineResult = new SessionCloseResult
                    {
                        SessionId = active?.SessionId ?? 0,
                        StationId = stationId,
                        StationName = fallbackStationName,
                        UserId = userId,
                        TariffType = tariffType,
                        TariffDisplayName = tariffDisplayName,
                        StartTime = startTime,
                        EndTime = effectiveEnd,
                        AppliedHourlyRate = appliedHourlyRate,
                        IsHappyHourApplied = isHappyHourApplied,
                        VatPercent = centerProfile.DefaultVatPercent,
                        PlayCost = playCost,
                        ServiceCost = serviceCost,
                        TotalCost = totalCost,
                        WalletDeducted = 0m,
                        CashDue = totalCost,
                        RemainingBalance = null
                    };
                }

                DBAuditLog.RecordSafe(
                    AuditActionType.SessionClose,
                    $"Closed session #{offlineResult.SessionId} ({offlineResult.StationName}) [Offline] | Total: {offlineResult.TotalCost:N0} VND | Cash: {offlineResult.CashDue:N0} VND",
                    targetEntity: "GamingSession",
                    targetId: offlineResult.SessionId.ToString(CultureInfo.InvariantCulture),
                    severity: "Info",
                    actorUserId: processedByUserId,
                    connectionFactory: _connectionFactory);

                return offlineResult;
            }
        }

        public string ToggleStationMaintenance(int stationId)
        {
            if (stationId <= 0)
                throw new ArgumentException("Invalid station ID.", nameof(stationId));

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();
                try
                {

                string stationName;
                string currentStatus;
                const string selectSql = @"SELECT StationName, Status
                                           FROM dbo.ComputerStation WITH (UPDLOCK, HOLDLOCK)
                                           WHERE StationId = @StationId";
                using (var cmd = new SqlCommand(selectSql, conn, trans))
                {
                    cmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    using var reader = cmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Selected station not found.");

                    stationName = reader.IsDBNull(0) ? $"PC-{stationId:D2}" : reader.GetString(0);
                    currentStatus = reader.IsDBNull(1) ? "Available" : reader.GetString(1);
                }

                int activeCount;
                const string activeSql = @"SELECT COUNT(1)
                                           FROM dbo.GamingSession WITH (UPDLOCK, HOLDLOCK)
                                           WHERE StationId = @StationId AND Status = N'Active'";
                using (var activeCmd = new SqlCommand(activeSql, conn, trans))
                {
                    activeCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    object? countObj = activeCmd.ExecuteScalar();
                    activeCount = countObj != null && countObj != DBNull.Value
                        ? Convert.ToInt32(countObj, CultureInfo.InvariantCulture)
                        : 0;
                }

                if (string.Equals(currentStatus, "InUse", StringComparison.OrdinalIgnoreCase) || activeCount > 0)
                    throw new StationInUseException(stationId, stationName);

                if (string.Equals(currentStatus, "TournamentLocked", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Station {stationName} is locked for a tournament and cannot be set to maintenance.");

                string targetStatus = string.Equals(currentStatus, "Maintenance", StringComparison.OrdinalIgnoreCase)
                    ? "Available"
                    : "Maintenance";

                const string updateSql = @"UPDATE dbo.ComputerStation
                                           SET Status = @Status
                                           WHERE StationId = @StationId";
                using (var updateCmd = new SqlCommand(updateSql, conn, trans))
                {
                    updateCmd.Parameters.Add("@Status", SqlDbType.NVarChar, 30).Value = targetStatus;
                    updateCmd.Parameters.Add("@StationId", SqlDbType.Int).Value = stationId;
                    updateCmd.ExecuteNonQuery();
                }

                trans.Commit();
                return targetStatus;
            }
            catch
            {
                try { trans.Rollback(); } catch { }
                throw;
            }
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException or StationInUseException))
            {
                return "Maintenance";
            }
        }
    }
}
