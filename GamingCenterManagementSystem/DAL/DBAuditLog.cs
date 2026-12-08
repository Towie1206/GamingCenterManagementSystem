using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using GamingCenterManagementSystem.Models;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem.DAL
{
    /// <summary>
    /// Lớp truy cập dữ liệu Nhật ký hệ thống & Bảo mật (dbo.AuditLog), hỗ trợ Fallback Offline và xuất Excel CSV.
    /// </summary>
    public sealed class DBAuditLog
    {
        private readonly Func<SqlConnection> _connectionFactory;
        private static readonly object FallbackLock = new();
        private static readonly List<AuditLogEntry> FallbackLogs = new();
        private static int _nextFallbackId = 1;

        public DBAuditLog() : this(Database.GetConnection)
        {
        }

        public DBAuditLog(Func<SqlConnection> connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(connectionFactory);
            _connectionFactory = connectionFactory;
        }

        public static string NormalizeSeverity(string? severity)
        {
            if (string.IsNullOrWhiteSpace(severity))
                return "Info";

            string trimmed = severity.Trim();
            if (trimmed.Equals("Critical", StringComparison.OrdinalIgnoreCase)) return "Critical";
            if (trimmed.Equals("Warning", StringComparison.OrdinalIgnoreCase)) return "Warning";
            return "Info";
        }

        public static void ClearFallbackLogs()
        {
            lock (FallbackLock)
            {
                FallbackLogs.Clear();
                _nextFallbackId = 1;
            }
        }

        public static List<AuditLogEntry> GetFallbackSnapshot()
        {
            lock (FallbackLock)
            {
                return FallbackLogs
                    .OrderByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.AuditId)
                    .Select(CloneEntry)
                    .ToList();
            }
        }

        /// <summary>
        /// Ghi nhật ký an toàn không bao giờ ném ngoại lệ ra luồng nghiệp vụ chính.
        /// Tự động điền thông tin người thao tác từ CurrentUserSession nếu không truyền tường minh.
        /// </summary>
        public static void RecordSafe(
            string actionType,
            string details,
            string? targetEntity = null,
            string? targetId = null,
            string severity = "Info",
            int? actorUserId = null,
            string? actorUsername = null,
            string? actorRole = null,
            Func<SqlConnection>? connectionFactory = null)
        {
            try
            {
                int? resolvedUserId = actorUserId ?? (CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null);
                string resolvedUsername = !string.IsNullOrWhiteSpace(actorUsername)
                    ? actorUsername.Trim()
                    : (CurrentUserSession.IsLoggedIn && !string.IsNullOrWhiteSpace(CurrentUserSession.Username)
                        ? CurrentUserSession.Username
                        : "system");
                string resolvedRole = !string.IsNullOrWhiteSpace(actorRole)
                    ? actorRole.Trim()
                    : (CurrentUserSession.IsLoggedIn && !string.IsNullOrWhiteSpace(CurrentUserSession.Role)
                        ? CurrentUserSession.Role
                        : "System");

                var entry = new AuditLogEntry
                {
                    CreatedAt = DateTime.Now,
                    ActorUserId = resolvedUserId,
                    ActorUsername = Truncate(resolvedUsername, 50),
                    ActorRole = Truncate(resolvedRole, 20),
                    ActionType = Truncate(string.IsNullOrWhiteSpace(actionType) ? "Other" : actionType.Trim(), 50),
                    TargetEntity = string.IsNullOrWhiteSpace(targetEntity) ? null : Truncate(targetEntity.Trim(), 100),
                    TargetId = string.IsNullOrWhiteSpace(targetId) ? null : Truncate(targetId.Trim(), 50),
                    Details = Truncate(string.IsNullOrWhiteSpace(details) ? actionType : details.Trim(), 500),
                    Severity = NormalizeSeverity(severity)
                };

                var dal = connectionFactory != null ? new DBAuditLog(connectionFactory) : new DBAuditLog();
                dal.AddLog(entry);
            }
            catch
            {
                // Best-effort audit logging must never crash core POS flows
            }
        }

        private static void EnsureAuditLogTable(SqlConnection conn)
        {
            const string ddl = """
                IF OBJECT_ID('dbo.AuditLog', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.AuditLog (
                        AuditId INT IDENTITY(1,1) PRIMARY KEY,
                        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
                        ActorUserId INT NULL,
                        ActorUsername NVARCHAR(50) NOT NULL,
                        ActorRole NVARCHAR(20) NOT NULL DEFAULT N'System',
                        ActionType NVARCHAR(50) NOT NULL,
                        TargetEntity NVARCHAR(100) NULL,
                        TargetId NVARCHAR(50) NULL,
                        Details NVARCHAR(500) NOT NULL,
                        Severity NVARCHAR(20) NOT NULL DEFAULT N'Info'
                            CHECK (Severity IN ('Info', 'Warning', 'Critical')),
                        CONSTRAINT FK_AuditLog_Actor FOREIGN KEY (ActorUserId) REFERENCES dbo.AppUser(UserId) ON DELETE SET NULL
                    );
                END
                """;
            using var cmd = new SqlCommand(ddl, conn);
            cmd.ExecuteNonQuery();
        }

        public bool AddLog(AuditLogEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (string.IsNullOrWhiteSpace(entry.ActionType))
                throw new ArgumentException("Loại hành động nhật ký không được để trống.", nameof(entry));

            entry.ActorUsername = Truncate(string.IsNullOrWhiteSpace(entry.ActorUsername) ? "system" : entry.ActorUsername.Trim(), 50);
            entry.ActorRole = Truncate(string.IsNullOrWhiteSpace(entry.ActorRole) ? "System" : entry.ActorRole.Trim(), 20);
            entry.ActionType = Truncate(entry.ActionType.Trim(), 50);
            entry.TargetEntity = string.IsNullOrWhiteSpace(entry.TargetEntity) ? null : Truncate(entry.TargetEntity.Trim(), 100);
            entry.TargetId = string.IsNullOrWhiteSpace(entry.TargetId) ? null : Truncate(entry.TargetId.Trim(), 50);
            entry.Details = Truncate(string.IsNullOrWhiteSpace(entry.Details) ? entry.ActionType : entry.Details.Trim(), 500);
            entry.Severity = NormalizeSeverity(entry.Severity);
            if (entry.CreatedAt == default)
                entry.CreatedAt = DateTime.Now;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureAuditLogTable(conn);

                const string sql = """
                    DECLARE @SafeActorId INT = CASE
                        WHEN @ActorUserId IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.AppUser WHERE UserId = @ActorUserId)
                        THEN @ActorUserId
                        ELSE NULL
                    END;
                    INSERT INTO dbo.AuditLog
                        (CreatedAt, ActorUserId, ActorUsername, ActorRole, ActionType, TargetEntity, TargetId, Details, Severity)
                    OUTPUT INSERTED.AuditId
                    VALUES
                        (@CreatedAt, @SafeActorId, @ActorUsername, @ActorRole, @ActionType, @TargetEntity, @TargetId, @Details, @Severity);
                    """;

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@CreatedAt", SqlDbType.DateTime).Value = entry.CreatedAt;
                cmd.Parameters.Add("@ActorUserId", SqlDbType.Int).Value = (object?)entry.ActorUserId ?? DBNull.Value;
                cmd.Parameters.Add("@ActorUsername", SqlDbType.NVarChar, 50).Value = entry.ActorUsername;
                cmd.Parameters.Add("@ActorRole", SqlDbType.NVarChar, 20).Value = entry.ActorRole;
                cmd.Parameters.Add("@ActionType", SqlDbType.NVarChar, 50).Value = entry.ActionType;
                cmd.Parameters.Add("@TargetEntity", SqlDbType.NVarChar, 100).Value = (object?)entry.TargetEntity ?? DBNull.Value;
                cmd.Parameters.Add("@TargetId", SqlDbType.NVarChar, 50).Value = (object?)entry.TargetId ?? DBNull.Value;
                cmd.Parameters.Add("@Details", SqlDbType.NVarChar, 500).Value = entry.Details;
                cmd.Parameters.Add("@Severity", SqlDbType.NVarChar, 20).Value = entry.Severity;

                object? idObj = cmd.ExecuteScalar();
                if (idObj != null && idObj != DBNull.Value)
                {
                    entry.AuditId = Convert.ToInt32(idObj, CultureInfo.InvariantCulture);
                    return entry.AuditId > 0;
                }
                return false;
            }
            catch when (!opened)
            {
                lock (FallbackLock)
                {
                    entry.AuditId = _nextFallbackId++;
                    FallbackLogs.Add(CloneEntry(entry));
                    if (FallbackLogs.Count > 1000)
                    {
                        FallbackLogs.RemoveRange(0, FallbackLogs.Count - 1000);
                    }
                    return true;
                }
            }
        }

        public List<AuditLogEntry> QueryLogs(
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? actorKeyword = null,
            string? actionType = null,
            string? severity = null,
            int maxRows = 500)
        {
            if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
                throw new ArgumentException("Từ ngày không được sau Đến ngày.");

            int safeLimit = Math.Clamp(maxRows, 1, 2000);
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureAuditLogTable(conn);

                var whereClauses = new List<string>();
                using var cmd = new SqlCommand { Connection = conn };

                if (fromDate.HasValue)
                {
                    whereClauses.Add("CreatedAt >= @FromDate");
                    cmd.Parameters.Add("@FromDate", SqlDbType.DateTime).Value = fromDate.Value.Date;
                }
                if (toDate.HasValue)
                {
                    whereClauses.Add("CreatedAt < @ToDateExclusive");
                    cmd.Parameters.Add("@ToDateExclusive", SqlDbType.DateTime).Value = toDate.Value.Date.AddDays(1);
                }
                if (!string.IsNullOrWhiteSpace(actorKeyword))
                {
                    whereClauses.Add("(ActorUsername LIKE @Actor OR Details LIKE @Actor OR ISNULL(TargetId, N'') LIKE @Actor)");
                    cmd.Parameters.Add("@Actor", SqlDbType.NVarChar, 120).Value = $"%{actorKeyword.Trim()}%";
                }
                if (!string.IsNullOrWhiteSpace(actionType) && !string.Equals(actionType, "Tất cả", StringComparison.OrdinalIgnoreCase))
                {
                    whereClauses.Add("ActionType = @ActionType");
                    cmd.Parameters.Add("@ActionType", SqlDbType.NVarChar, 50).Value = actionType.Trim();
                }
                if (!string.IsNullOrWhiteSpace(severity) && !string.Equals(severity, "Tất cả", StringComparison.OrdinalIgnoreCase))
                {
                    whereClauses.Add("Severity = @Severity");
                    cmd.Parameters.Add("@Severity", SqlDbType.NVarChar, 20).Value = severity.Trim();
                }

                string whereSql = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : string.Empty;
                cmd.CommandText = $@"
                    SELECT TOP ({safeLimit})
                        AuditId, CreatedAt, ActorUserId, ActorUsername, ActorRole,
                        ActionType, TargetEntity, TargetId, Details, Severity
                    FROM dbo.AuditLog
                    {whereSql}
                    ORDER BY CreatedAt DESC, AuditId DESC;";

                var list = new List<AuditLogEntry>();
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(new AuditLogEntry
                    {
                        AuditId = reader.GetInt32(0),
                        CreatedAt = reader.IsDBNull(1) ? DateTime.Now : reader.GetDateTime(1),
                        ActorUserId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        ActorUsername = reader.IsDBNull(3) ? "system" : reader.GetString(3),
                        ActorRole = reader.IsDBNull(4) ? "System" : reader.GetString(4),
                        ActionType = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                        TargetEntity = reader.IsDBNull(6) ? null : reader.GetString(6),
                        TargetId = reader.IsDBNull(7) ? null : reader.GetString(7),
                        Details = reader.IsDBNull(8) ? string.Empty : reader.GetString(8),
                        Severity = reader.IsDBNull(9) ? "Info" : reader.GetString(9)
                    });
                }
                return list;
            }
            catch when (!opened)
            {
                return FilterLogs(GetFallbackSnapshot(), fromDate, toDate, actorKeyword, actionType, severity)
                    .Take(safeLimit)
                    .ToList();
            }
        }

        public static List<AuditLogEntry> FilterLogs(
            IEnumerable<AuditLogEntry> logs,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? actorKeyword = null,
            string? actionType = null,
            string? severity = null)
        {
            ArgumentNullException.ThrowIfNull(logs);
            if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
                throw new ArgumentException("Từ ngày không được sau Đến ngày.");

            IEnumerable<AuditLogEntry> q = logs;

            if (fromDate.HasValue)
                q = q.Where(x => x.CreatedAt >= fromDate.Value.Date);
            if (toDate.HasValue)
                q = q.Where(x => x.CreatedAt < toDate.Value.Date.AddDays(1));
            if (!string.IsNullOrWhiteSpace(actorKeyword))
            {
                string kw = actorKeyword.Trim();
                q = q.Where(x =>
                    x.ActorUsername.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || x.Details.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(x.TargetId) && x.TargetId.Contains(kw, StringComparison.OrdinalIgnoreCase)));
            }
            if (!string.IsNullOrWhiteSpace(actionType) && !string.Equals(actionType, "Tất cả", StringComparison.OrdinalIgnoreCase))
            {
                string at = actionType.Trim();
                q = q.Where(x => string.Equals(x.ActionType, at, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(severity) && !string.Equals(severity, "Tất cả", StringComparison.OrdinalIgnoreCase))
            {
                string sv = severity.Trim();
                q = q.Where(x => string.Equals(x.Severity, sv, StringComparison.OrdinalIgnoreCase));
            }

            return q.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.AuditId).ToList();
        }

        public static string ExportToCsv(IEnumerable<AuditLogEntry> logs)
        {
            ArgumentNullException.ThrowIfNull(logs);
            var sb = new StringBuilder();
            sb.AppendLine("Mã log,Thời gian,Tài khoản thao tác,Vai trò,Loại hành động,Mô tả hành động,Đối tượng,Mã đối tượng,Mức độ,Chi tiết");

            foreach (var item in logs)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    CsvEscape(item.AuditId.ToString(CultureInfo.InvariantCulture)),
                    CsvEscape(item.CreatedAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)),
                    CsvEscape(item.ActorUsername),
                    CsvEscape(item.ActorRole),
                    CsvEscape(item.ActionType),
                    CsvEscape(AuditActionType.GetDisplayLabel(item.ActionType)),
                    CsvEscape(item.TargetEntity ?? string.Empty),
                    CsvEscape(item.TargetId ?? string.Empty),
                    CsvEscape(item.Severity),
                    CsvEscape(item.Details)
                }));
            }

            return sb.ToString();
        }

        public static string CsvEscape(string? value)
        {
            string s = value ?? string.Empty;
            if (s.Contains(',') || s.Contains('"') || s.Contains('\r') || s.Contains('\n'))
            {
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            }
            return s;
        }

        private static string Truncate(string s, int maxLength) =>
            s.Length <= maxLength ? s : s[..maxLength];

        private static AuditLogEntry CloneEntry(AuditLogEntry src) => new()
        {
            AuditId = src.AuditId,
            CreatedAt = src.CreatedAt,
            ActorUserId = src.ActorUserId,
            ActorUsername = src.ActorUsername,
            ActorRole = src.ActorRole,
            ActionType = src.ActionType,
            TargetEntity = src.TargetEntity,
            TargetId = src.TargetId,
            Details = src.Details,
            Severity = src.Severity
        };
    }
}
