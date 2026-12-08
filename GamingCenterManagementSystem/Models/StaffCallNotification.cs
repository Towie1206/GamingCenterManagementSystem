using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem.Models
{
    public class StaffCallNotification
    {
        private static int _idSeed = 0;

        public int CallId { get; set; } = Interlocked.Increment(ref _idSeed);
        public int StationId { get; init; }
        public string StationName { get; init; } = string.Empty;
        public string MemberUsername { get; init; } = string.Empty;
        public string MemberFullName { get; init; } = string.Empty;
        public string Reason { get; init; } = string.Empty;
        public DateTime Timestamp { get; init; } = DateTime.Now;
        public string Status { get; set; } = "Pending"; // Pending, Acknowledged, Resolved
        public string? ResolvedBy { get; set; }
        public DateTime? ResolvedAt { get; set; }

        public void MarkResolved(string staffUsername)
        {
            Status = "Resolved";
            ResolvedBy = staffUsername;
            ResolvedAt = DateTime.Now;
        }
    }

    public static class StaffCallQueue
    {
        private static readonly List<StaffCallNotification> _calls = new();
        private static readonly object _lock = new();

        public static bool EnableSqlPersistence { get; set; } = true;

        public static event Action<StaffCallNotification>? OnCallReceived;
        public static event Action<StaffCallNotification>? OnCallResolved;

        public static void Enqueue(StaffCallNotification call)
        {
            ArgumentNullException.ThrowIfNull(call);

            if (EnableSqlPersistence)
            {
                TryPersistCallToSql(call);
            }

            lock (_lock)
            {
                _calls.Add(call);
            }

            try
            {
                OnCallReceived?.Invoke(call);
            }
            catch
            {
                // Suppress subscriber errors
            }
        }

        public static bool ResolveCall(int callId, string staffUsername)
        {
            StaffCallNotification? target;
            lock (_lock)
            {
                target = _calls.FirstOrDefault(c => c.CallId == callId && c.Status != "Resolved");
                if (target == null) return false;
                target.MarkResolved(staffUsername);
            }

            if (EnableSqlPersistence)
            {
                TryResolveCallInSql(target);
            }

            try
            {
                OnCallResolved?.Invoke(target);
            }
            catch { }

            return true;
        }

        public static IReadOnlyList<StaffCallNotification> GetPendingCalls()
        {
            lock (_lock)
            {
                return _calls.Where(c => c.Status != "Resolved").ToList();
            }
        }

        public static IReadOnlyList<StaffCallNotification> GetAll()
        {
            lock (_lock)
            {
                return _calls.ToList();
            }
        }

        public static void Clear()
        {
            lock (_lock)
            {
                _calls.Clear();
            }
        }

        public static List<StaffCallNotification> LoadRecentFromSql(int maxRows = 50, Func<SqlConnection>? connectionFactory = null)
        {
            var result = new List<StaffCallNotification>();
            int safeMax = Math.Clamp(maxRows, 1, 500);

            try
            {
                using var conn = CreateFastConnection(connectionFactory);
                conn.Open();

                const string sql = @"
                    IF OBJECT_ID('dbo.StaffCallLog', 'U') IS NOT NULL
                        SELECT TOP (@MaxRows) CallId, StationId, StationName, MemberUsername, Reason, Status, CreatedAt, ResolvedBy, ResolvedAt
                        FROM dbo.StaffCallLog
                        ORDER BY CreatedAt DESC, CallId DESC;";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@MaxRows", SqlDbType.Int).Value = safeMax;

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    result.Add(new StaffCallNotification
                    {
                        CallId = reader.GetInt32(0),
                        StationId = reader.GetInt32(1),
                        StationName = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                        MemberUsername = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                        Reason = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                        Status = reader.IsDBNull(5) ? "Pending" : reader.GetString(5),
                        Timestamp = reader.IsDBNull(6) ? DateTime.Now : reader.GetDateTime(6),
                        ResolvedBy = reader.IsDBNull(7) ? null : reader.GetString(7),
                        ResolvedAt = reader.IsDBNull(8) ? null : reader.GetDateTime(8)
                    });
                }
            }
            catch
            {
                // Fallback gracefully to in-memory queue
                return GetAll().OrderByDescending(c => c.Timestamp).Take(safeMax).ToList();
            }

            return result;
        }

        private static SqlConnection CreateFastConnection(Func<SqlConnection>? connectionFactory = null)
        {
            if (connectionFactory != null)
                return connectionFactory();

            var builder = new SqlConnectionStringBuilder(Database.GetConnectionString())
            {
                ConnectTimeout = 1
            };
            return new SqlConnection(builder.ConnectionString);
        }

        private static void TryPersistCallToSql(StaffCallNotification call)
        {
            try
            {
                using var conn = CreateFastConnection();
                conn.Open();

                const string sql = @"
                    IF OBJECT_ID('dbo.StaffCallLog', 'U') IS NOT NULL
                       AND EXISTS (SELECT 1 FROM dbo.ComputerStation WHERE StationId = @StationId)
                    BEGIN
                        INSERT INTO dbo.StaffCallLog (StationId, StationName, MemberUsername, Reason, Status, CreatedAt)
                        OUTPUT INSERTED.CallId
                        VALUES (@StationId, @StationName, @MemberUsername, @Reason, @Status, @CreatedAt);
                    END";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@StationId", SqlDbType.Int).Value = call.StationId;
                cmd.Parameters.Add("@StationName", SqlDbType.NVarChar, 50).Value =
                    string.IsNullOrWhiteSpace(call.StationName) ? $"PC-{call.StationId:D2}" : call.StationName.Trim();
                cmd.Parameters.Add("@MemberUsername", SqlDbType.NVarChar, 50).Value =
                    string.IsNullOrWhiteSpace(call.MemberUsername) ? "guest" : call.MemberUsername.Trim();
                cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 200).Value =
                    string.IsNullOrWhiteSpace(call.Reason) ? "Assistance requested" : call.Reason.Trim();
                cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = call.Status;
                cmd.Parameters.Add("@CreatedAt", SqlDbType.DateTime).Value = call.Timestamp;

                object? insertedId = cmd.ExecuteScalar();
                if (insertedId != null && insertedId != DBNull.Value)
                {
                    call.CallId = Convert.ToInt32(insertedId, CultureInfo.InvariantCulture);
                }
            }
            catch
            {
                // Best-effort persistence: do not break real-time in-memory queue when offline
            }
        }

        private static void TryResolveCallInSql(StaffCallNotification call)
        {
            try
            {
                using var conn = CreateFastConnection();
                conn.Open();

                const string sql = @"
                    IF OBJECT_ID('dbo.StaffCallLog', 'U') IS NOT NULL
                    BEGIN
                        UPDATE dbo.StaffCallLog
                        SET Status = @Status,
                            ResolvedBy = @ResolvedBy,
                            ResolvedAt = @ResolvedAt
                        WHERE CallId = @CallId;
                    END";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = call.Status;
                cmd.Parameters.Add("@ResolvedBy", SqlDbType.NVarChar, 50).Value = (object?)call.ResolvedBy ?? DBNull.Value;
                cmd.Parameters.Add("@ResolvedAt", SqlDbType.DateTime).Value = (object?)call.ResolvedAt ?? DBNull.Value;
                cmd.Parameters.Add("@CallId", SqlDbType.Int).Value = call.CallId;
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // Best-effort persistence
            }
        }
    }
}
