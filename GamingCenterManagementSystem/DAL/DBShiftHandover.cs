using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using GamingCenterManagementSystem.Models;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem.DAL
{
    /// <summary>
    /// Data access layer for persisting and querying Shift Closure &amp; Cashier Handover records (dbo.ShiftHandoverLog), with Offline Fallback.
    /// </summary>
    public sealed class DBShiftHandover
    {
        private readonly Func<SqlConnection> _connectionFactory;
        private static readonly object FallbackLock = new();
        private static readonly List<ShiftHandoverRecord> FallbackRecords = new();
        private static int _nextFallbackId = 1;

        public DBShiftHandover() : this(Database.GetConnection)
        {
        }

        public DBShiftHandover(Func<SqlConnection> connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(connectionFactory);
            _connectionFactory = connectionFactory;
        }

        public static void ClearFallbackRecords()
        {
            lock (FallbackLock)
            {
                FallbackRecords.Clear();
                _nextFallbackId = 1;
            }
        }

        private static SqlParameter CreateDecimalParameter(string name, decimal value) =>
            new(name, SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = value };

        private static void EnsureShiftHandoverTable(SqlConnection conn)
        {
            const string ddl = """
                IF OBJECT_ID('dbo.ShiftHandoverLog', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.ShiftHandoverLog (
                        HandoverId INT IDENTITY(1,1) PRIMARY KEY,
                        HandoverTime DATETIME NOT NULL DEFAULT GETDATE(),
                        ShiftName NVARCHAR(60) NOT NULL,
                        CashierUserId INT NULL,
                        CashierName NVARCHAR(100) NOT NULL,
                        ReceiverName NVARCHAR(100) NULL,
                        CompletedSessionCount INT NOT NULL DEFAULT 0 CHECK (CompletedSessionCount >= 0),
                        ActiveSessionCount INT NOT NULL DEFAULT 0 CHECK (ActiveSessionCount >= 0),
                        PlayRevenue DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (PlayRevenue >= 0),
                        ServiceRevenue DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (ServiceRevenue >= 0),
                        WalletTopUpCashReceived DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalletTopUpCashReceived >= 0),
                        WalletTopUpCashDrawer DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalletTopUpCashDrawer >= 0),
                        WalletTopUpTransfer DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalletTopUpTransfer >= 0),
                        WalletTopUpPromoBonus DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalletTopUpPromoBonus >= 0),
                        WalkInCashRevenue DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (WalkInCashRevenue >= 0),
                        ExpectedCash DECIMAL(18,2) NOT NULL DEFAULT 0,
                        ActualCash DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (ActualCash >= 0),
                        Variance DECIMAL(18,2) NOT NULL DEFAULT 0,
                        StatusLabel NVARCHAR(30) NOT NULL DEFAULT N'Balanced',
                        Notes NVARCHAR(500) NULL,
                        CONSTRAINT FK_ShiftHandoverLog_Cashier FOREIGN KEY (CashierUserId) REFERENCES dbo.AppUser(UserId) ON DELETE SET NULL
                    );
                END
                """;
            using var cmd = new SqlCommand(ddl, conn);
            cmd.ExecuteNonQuery();
        }

        public bool SaveHandover(ShiftHandoverRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (string.IsNullOrWhiteSpace(record.ShiftName))
                throw new ArgumentException("Shift name cannot be empty.", nameof(record));
            if (record.ActualCash < 0m)
                throw new ArgumentOutOfRangeException(nameof(record), "Actual cash counted cannot be negative.");

            record.ShiftName = Truncate(record.ShiftName.Trim(), 60);
            record.CashierName = Truncate(string.IsNullOrWhiteSpace(record.CashierName) ? "On-Duty Cashier" : record.CashierName.Trim(), 100);
            record.ReceiverName = string.IsNullOrWhiteSpace(record.ReceiverName) ? null : Truncate(record.ReceiverName.Trim(), 100);
            record.StatusLabel = Truncate(string.IsNullOrWhiteSpace(record.StatusLabel) ? "Balanced" : record.StatusLabel.Trim(), 30);
            record.Notes = string.IsNullOrWhiteSpace(record.Notes) ? null : Truncate(record.Notes.Trim(), 500);
            if (record.HandoverTime == default)
                record.HandoverTime = DateTime.Now;

            bool opened = false;
            bool saved = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureShiftHandoverTable(conn);

                const string sql = """
                    DECLARE @SafeCashierId INT = CASE
                        WHEN @CashierUserId IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.AppUser WHERE UserId = @CashierUserId)
                        THEN @CashierUserId
                        ELSE NULL
                    END;
                    INSERT INTO dbo.ShiftHandoverLog (
                        HandoverTime, ShiftName, CashierUserId, CashierName, ReceiverName,
                        CompletedSessionCount, ActiveSessionCount,
                        PlayRevenue, ServiceRevenue,
                        WalletTopUpCashReceived, WalletTopUpCashDrawer, WalletTopUpTransfer, WalletTopUpPromoBonus,
                        WalkInCashRevenue, ExpectedCash, ActualCash, Variance, StatusLabel, Notes
                    )
                    OUTPUT INSERTED.HandoverId
                    VALUES (
                        @HandoverTime, @ShiftName, @SafeCashierId, @CashierName, @ReceiverName,
                        @CompletedSessionCount, @ActiveSessionCount,
                        @PlayRevenue, @ServiceRevenue,
                        @WalletTopUpCashReceived, @WalletTopUpCashDrawer, @WalletTopUpTransfer, @WalletTopUpPromoBonus,
                        @WalkInCashRevenue, @ExpectedCash, @ActualCash, @Variance, @StatusLabel, @Notes
                    );
                    """;

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@HandoverTime", SqlDbType.DateTime).Value = record.HandoverTime;
                cmd.Parameters.Add("@ShiftName", SqlDbType.NVarChar, 60).Value = record.ShiftName;
                cmd.Parameters.Add("@CashierUserId", SqlDbType.Int).Value = (object?)record.CashierUserId ?? DBNull.Value;
                cmd.Parameters.Add("@CashierName", SqlDbType.NVarChar, 100).Value = record.CashierName;
                cmd.Parameters.Add("@ReceiverName", SqlDbType.NVarChar, 100).Value = (object?)record.ReceiverName ?? DBNull.Value;
                cmd.Parameters.Add("@CompletedSessionCount", SqlDbType.Int).Value = Math.Max(0, record.CompletedSessionCount);
                cmd.Parameters.Add("@ActiveSessionCount", SqlDbType.Int).Value = Math.Max(0, record.ActiveSessionCount);
                cmd.Parameters.Add(CreateDecimalParameter("@PlayRevenue", Math.Max(0m, record.PlayRevenue)));
                cmd.Parameters.Add(CreateDecimalParameter("@ServiceRevenue", Math.Max(0m, record.ServiceRevenue)));
                cmd.Parameters.Add(CreateDecimalParameter("@WalletTopUpCashReceived", Math.Max(0m, record.WalletTopUpCashReceived)));
                cmd.Parameters.Add(CreateDecimalParameter("@WalletTopUpCashDrawer", Math.Max(0m, record.WalletTopUpCashDrawer)));
                cmd.Parameters.Add(CreateDecimalParameter("@WalletTopUpTransfer", Math.Max(0m, record.WalletTopUpTransfer)));
                cmd.Parameters.Add(CreateDecimalParameter("@WalletTopUpPromoBonus", Math.Max(0m, record.WalletTopUpPromoBonus)));
                cmd.Parameters.Add(CreateDecimalParameter("@WalkInCashRevenue", Math.Max(0m, record.WalkInCashRevenue)));
                cmd.Parameters.Add(CreateDecimalParameter("@ExpectedCash", record.ExpectedCash));
                cmd.Parameters.Add(CreateDecimalParameter("@ActualCash", record.ActualCash));
                cmd.Parameters.Add(CreateDecimalParameter("@Variance", record.Variance));
                cmd.Parameters.Add("@StatusLabel", SqlDbType.NVarChar, 30).Value = record.StatusLabel;
                cmd.Parameters.Add("@Notes", SqlDbType.NVarChar, 500).Value = (object?)record.Notes ?? DBNull.Value;

                object? idObj = cmd.ExecuteScalar();
                if (idObj != null && idObj != DBNull.Value)
                {
                    record.HandoverId = Convert.ToInt32(idObj, CultureInfo.InvariantCulture);
                    saved = record.HandoverId > 0;
                }
            }
            catch when (!opened)
            {
                lock (FallbackLock)
                {
                    record.HandoverId = _nextFallbackId++;
                    FallbackRecords.Add(CloneRecord(record));
                    saved = true;
                }
            }

            if (saved)
            {
                DBAuditLog.RecordSafe(
                    AuditActionType.ShiftHandover,
                    $"Closed {record.ShiftName} | Expected: {record.ExpectedCash:N0} VND | Counted: {record.ActualCash:N0} VND | {record.StatusLabel} ({record.Variance:+#,0;-#,0;0} VND) | Receiver: {record.ReceiverName ?? "Not specified"}",
                    targetEntity: "ShiftHandoverLog",
                    targetId: record.HandoverId.ToString(CultureInfo.InvariantCulture),
                    severity: record.Variance == 0m ? "Info" : "Warning",
                    actorUserId: record.CashierUserId,
                    connectionFactory: _connectionFactory);
            }

            return saved;
        }

        public List<ShiftHandoverRecord> GetHistory(DateTime? fromDate = null, DateTime? toDate = null, int maxRows = 200)
        {
            if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
                throw new ArgumentException("From date cannot be later than To date.");

            int safeLimit = Math.Clamp(maxRows, 1, 1000);
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureShiftHandoverTable(conn);

                var whereClauses = new List<string>();
                using var cmd = new SqlCommand { Connection = conn };
                if (fromDate.HasValue)
                {
                    whereClauses.Add("HandoverTime >= @FromDate");
                    cmd.Parameters.Add("@FromDate", SqlDbType.DateTime).Value = fromDate.Value.Date;
                }
                if (toDate.HasValue)
                {
                    whereClauses.Add("HandoverTime < @ToDateExclusive");
                    cmd.Parameters.Add("@ToDateExclusive", SqlDbType.DateTime).Value = toDate.Value.Date.AddDays(1);
                }

                string whereSql = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : string.Empty;
                cmd.CommandText = $@"
                    SELECT TOP ({safeLimit})
                        HandoverId, HandoverTime, ShiftName, CashierUserId, CashierName, ReceiverName,
                        CompletedSessionCount, ActiveSessionCount,
                        PlayRevenue, ServiceRevenue,
                        WalletTopUpCashReceived, WalletTopUpCashDrawer, WalletTopUpTransfer, WalletTopUpPromoBonus,
                        WalkInCashRevenue, ExpectedCash, ActualCash, Variance, StatusLabel, Notes
                    FROM dbo.ShiftHandoverLog
                    {whereSql}
                    ORDER BY HandoverTime DESC, HandoverId DESC;";

                var list = new List<ShiftHandoverRecord>();
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(new ShiftHandoverRecord
                    {
                        HandoverId = reader.GetInt32(0),
                        HandoverTime = reader.IsDBNull(1) ? DateTime.Now : reader.GetDateTime(1),
                        ShiftName = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                        CashierUserId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                        CashierName = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                        ReceiverName = reader.IsDBNull(5) ? null : reader.GetString(5),
                        CompletedSessionCount = reader.IsDBNull(6) ? 0 : reader.GetInt32(6),
                        ActiveSessionCount = reader.IsDBNull(7) ? 0 : reader.GetInt32(7),
                        PlayRevenue = reader.IsDBNull(8) ? 0m : reader.GetDecimal(8),
                        ServiceRevenue = reader.IsDBNull(9) ? 0m : reader.GetDecimal(9),
                        WalletTopUpCashReceived = reader.IsDBNull(10) ? 0m : reader.GetDecimal(10),
                        WalletTopUpCashDrawer = reader.IsDBNull(11) ? 0m : reader.GetDecimal(11),
                        WalletTopUpTransfer = reader.IsDBNull(12) ? 0m : reader.GetDecimal(12),
                        WalletTopUpPromoBonus = reader.IsDBNull(13) ? 0m : reader.GetDecimal(13),
                        WalkInCashRevenue = reader.IsDBNull(14) ? 0m : reader.GetDecimal(14),
                        ExpectedCash = reader.IsDBNull(15) ? 0m : reader.GetDecimal(15),
                        ActualCash = reader.IsDBNull(16) ? 0m : reader.GetDecimal(16),
                        Variance = reader.IsDBNull(17) ? 0m : reader.GetDecimal(17),
                        StatusLabel = reader.IsDBNull(18) ? "Balanced" : reader.GetString(18),
                        Notes = reader.IsDBNull(19) ? null : reader.GetString(19)
                    });
                }
                return list;
            }
            catch when (!opened)
            {
                lock (FallbackLock)
                {
                    IEnumerable<ShiftHandoverRecord> q = FallbackRecords;
                    if (fromDate.HasValue)
                        q = q.Where(r => r.HandoverTime >= fromDate.Value.Date);
                    if (toDate.HasValue)
                        q = q.Where(r => r.HandoverTime < toDate.Value.Date.AddDays(1));

                    return q.OrderByDescending(r => r.HandoverTime)
                        .ThenByDescending(r => r.HandoverId)
                        .Take(safeLimit)
                        .Select(CloneRecord)
                        .ToList();
                }
            }
        }

        public bool DeleteHandover(int handoverId)
        {
            if (handoverId <= 0) return false;
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var cmd = new SqlCommand("DELETE FROM dbo.ShiftHandoverLog WHERE HandoverId = @Id", conn);
                cmd.Parameters.Add("@Id", SqlDbType.Int).Value = handoverId;
                return cmd.ExecuteNonQuery() > 0;
            }
            catch when (!opened)
            {
                lock (FallbackLock)
                {
                    return FallbackRecords.RemoveAll(r => r.HandoverId == handoverId) > 0;
                }
            }
        }

        private static string Truncate(string s, int maxLength) =>
            s.Length <= maxLength ? s : s[..maxLength];

        private static ShiftHandoverRecord CloneRecord(ShiftHandoverRecord s) => new()
        {
            HandoverId = s.HandoverId,
            HandoverTime = s.HandoverTime,
            ShiftName = s.ShiftName,
            CashierUserId = s.CashierUserId,
            CashierName = s.CashierName,
            ReceiverName = s.ReceiverName,
            CompletedSessionCount = s.CompletedSessionCount,
            ActiveSessionCount = s.ActiveSessionCount,
            PlayRevenue = s.PlayRevenue,
            ServiceRevenue = s.ServiceRevenue,
            WalletTopUpCashReceived = s.WalletTopUpCashReceived,
            WalletTopUpCashDrawer = s.WalletTopUpCashDrawer,
            WalletTopUpTransfer = s.WalletTopUpTransfer,
            WalletTopUpPromoBonus = s.WalletTopUpPromoBonus,
            WalkInCashRevenue = s.WalkInCashRevenue,
            ExpectedCash = s.ExpectedCash,
            ActualCash = s.ActualCash,
            Variance = s.Variance,
            StatusLabel = s.StatusLabel,
            Notes = s.Notes
        };
    }
}
