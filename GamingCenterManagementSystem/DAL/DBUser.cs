using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GamingCenterManagementSystem.Exceptions;
using GamingCenterManagementSystem.Models;
using GamingCenterManagementSystem.OOP;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem.DAL
{
    public sealed class MemberTopUpSummary
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string MemberTier { get; set; } = "Standard";
        public int TopUpCount { get; set; }
        public decimal TotalTopUpAmount { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class DBUser : IRepository<AppUser>
    {
        public const decimal MinimumMemberInitialBalance = 10000m;
        public const decimal MaximumTopUpAmount = 50000000m;
        public const int Pbkdf2Iterations = 100000;

        private static readonly string[] AllowedRoles = { "Member", "Staff", "Admin" };
        private static readonly string[] AllowedTiers = { "Standard", "Silver", "Gold" };
        private static readonly object _fallbackLock = new();

        private readonly Func<SqlConnection> _connectionFactory;

        public static readonly Regex CitizenIdRegex = new(@"^\d{12}$|^\d{9}$", RegexOptions.Compiled);
        public static readonly Regex PhoneNumberRegex = new(@"^(0[3|5|7|8|9])+([0-9]{8})$", RegexOptions.Compiled);

        // Mock fallback data in case database is offline
        private static readonly List<AppUser> _fallbackUsers = new()
        {
            new AppUser { UserId = 1, Username = "admin", PasswordHash = HashPassword("123456"), FullName = "Quản Lý Cyber", Role = "Admin", Balance = 0, MemberTier = "Standard", PhoneNumber = "0981000001", CitizenId = "001099000001", LoyaltyPoints = 0, CreatedAt = DateTime.Now.AddMonths(-3), IsActive = true },
            new AppUser { UserId = 2, Username = "gamer01", PasswordHash = HashPassword("123456"), FullName = "Nguyễn Văn A", Role = "Member", Balance = 50000, MemberTier = "Standard", PhoneNumber = "0981000002", CitizenId = "001099000002", LoyaltyPoints = 50, CreatedAt = DateTime.Now.AddDays(-20), IsActive = true },
            new AppUser { UserId = 3, Username = "gamer02", PasswordHash = HashPassword("123456"), FullName = "Trần Thị B", Role = "Member", Balance = 120000, MemberTier = "Silver", PhoneNumber = "0981000003", CitizenId = "001099000003", LoyaltyPoints = 180, CreatedAt = DateTime.Now.AddDays(-10), IsActive = true },
            new AppUser { UserId = 4, Username = "gamer03", PasswordHash = HashPassword("123456"), FullName = "Lê Hoàng C", Role = "Member", Balance = 300000, MemberTier = "Gold", PhoneNumber = "0981000004", CitizenId = "001099000004", LoyaltyPoints = 600, CreatedAt = DateTime.Now.AddDays(-5), IsActive = true },
            new AppUser { UserId = 5, Username = "staff01", PasswordHash = HashPassword("123456"), FullName = "Nhân Viên Quầy", Role = "Staff", Balance = 0, MemberTier = "Standard", PhoneNumber = "0981000005", CitizenId = "001099000005", LoyaltyPoints = 0, CreatedAt = DateTime.Now.AddDays(-2), IsActive = true }
        };

        public static bool IsValidCitizenId(string? citizenId)
        {
            if (string.IsNullOrWhiteSpace(citizenId))
                return false;
            return CitizenIdRegex.IsMatch(citizenId.Trim());
        }

        public static bool IsValidPhoneNumber(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone))
                return false;

            string trimmed = phone.Trim();
            return trimmed.Length == 10 && trimmed.All(char.IsDigit) && PhoneNumberRegex.IsMatch(trimmed);
        }

        private static readonly List<WalletTransaction> _fallbackWalletTransactions = new()
        {
            new WalletTransaction
            {
                TransactionId = 1,
                UserId = 2,
                SessionId = null,
                TransactionType = "TopUp",
                Amount = 50000m,
                BalanceBefore = 0m,
                BalanceAfter = 50000m,
                PaymentMethod = "Tiền mặt tại quầy",
                Description = "Nạp khởi tạo tài khoản hội viên",
                CreatedByUserId = 1,
                CreatedAt = DateTime.Now.AddDays(-20)
            }
        };

        public DBUser() : this(Database.GetConnection)
        {
        }

        public DBUser(Func<SqlConnection> connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(connectionFactory);
            _connectionFactory = connectionFactory;
        }

        // ==========================================
        // PASSWORD HASHING & VERIFICATION (PBKDF2-SHA256)
        // ==========================================

        public static string HashPassword(string password)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("Mật khẩu không được để trống.", nameof(password));

            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                Pbkdf2Iterations,
                HashAlgorithmName.SHA256,
                32);

            return $"PBKDF2${Pbkdf2Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }

        public static bool VerifyPassword(string password, string storedPassword)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedPassword))
                return false;

            // Backward compatibility with legacy plaintext seed accounts (upgraded to PBKDF2 on login)
            if (!storedPassword.StartsWith("PBKDF2$", StringComparison.Ordinal))
            {
                return string.Equals(password, storedPassword, StringComparison.Ordinal);
            }

            try
            {
                string[] parts = storedPassword.Split('$');
                if (parts.Length != 4)
                    return false;

                if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int iterations)
                    || iterations <= 0
                    || iterations > 1_000_000)
                {
                    return false;
                }

                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] storedHash = Convert.FromBase64String(parts[3]);
                if (salt.Length == 0 || storedHash.Length == 0)
                    return false;

                byte[] inputHash = Rfc2898DeriveBytes.Pbkdf2(
                    password,
                    salt,
                    iterations,
                    HashAlgorithmName.SHA256,
                    storedHash.Length);

                return CryptographicOperations.FixedTimeEquals(inputHash, storedHash);
            }
            catch
            {
                return false;
            }
        }

        public static string EnsurePasswordHash(string? passwordOrHash)
        {
            if (string.IsNullOrEmpty(passwordOrHash))
                return HashPassword("123456");

            if (passwordOrHash.StartsWith("PBKDF2$", StringComparison.Ordinal))
                return passwordOrHash;

            return HashPassword(passwordOrHash);
        }

        // ==========================================
        // DATA MAPPING, PARSING & PARAMETER HELPERS
        // ==========================================

        public static bool TryParseCurrencyAmount(string? rawText, out decimal amount)
        {
            amount = 0m;
            if (string.IsNullOrWhiteSpace(rawText))
                return false;

            string cleaned = rawText
                .Replace("VNĐ", "", StringComparison.OrdinalIgnoreCase)
                .Replace("VND", "", StringComparison.OrdinalIgnoreCase)
                .Replace("đ", "", StringComparison.OrdinalIgnoreCase)
                .Trim();

            if (Regex.IsMatch(cleaned, @"^[+-]?\d{1,3}(\.\d{3})+$"))
                cleaned = cleaned.Replace(".", "");
            else if (Regex.IsMatch(cleaned, @"^[+-]?\d{1,3}(,\d{3})+$"))
                cleaned = cleaned.Replace(",", "");

            const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands;

            if (decimal.TryParse(cleaned, style, CultureInfo.InvariantCulture, out amount))
                return true;

            if (decimal.TryParse(cleaned, style, CultureInfo.CurrentCulture, out amount))
                return true;

            return decimal.TryParse(cleaned, style, CultureInfo.GetCultureInfo("vi-VN"), out amount);
        }

        private static AppUser MapUser(SqlDataReader reader)
        {
            var user = new AppUser
            {
                UserId = reader.GetInt32(0),
                Username = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                PasswordHash = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                FullName = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                Role = reader.IsDBNull(4) ? "Member" : reader.GetString(4),
                Balance = reader.IsDBNull(5) ? 0m : reader.GetDecimal(5),
                MemberTier = reader.IsDBNull(6) ? "Standard" : reader.GetString(6),
                CreatedAt = reader.IsDBNull(7) ? DateTime.Now : reader.GetDateTime(7)
            };

            for (int i = 8; i < reader.FieldCount; i++)
            {
                string colName = reader.GetName(i);
                if (string.Equals(colName, "IsActive", StringComparison.OrdinalIgnoreCase))
                {
                    user.IsActive = reader.IsDBNull(i) || reader.GetBoolean(i);
                }
                else if (string.Equals(colName, "CitizenId", StringComparison.OrdinalIgnoreCase))
                {
                    user.CitizenId = reader.IsDBNull(i) ? null : reader.GetString(i);
                }
                else if (string.Equals(colName, "PhoneNumber", StringComparison.OrdinalIgnoreCase))
                {
                    user.PhoneNumber = reader.IsDBNull(i) ? null : reader.GetString(i);
                }
                else if (string.Equals(colName, "LoyaltyPoints", StringComparison.OrdinalIgnoreCase))
                {
                    int pts = reader.IsDBNull(i) ? 0 : reader.GetInt32(i);
                    user.LoyaltyPoints = Math.Max(0, pts);
                }
            }

            return user;
        }

        private static bool HasIsActiveColumn(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'IsActive') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) == 1;
        }

        private static async Task<bool> HasIsActiveColumnAsync(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'IsActive') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) == 1;
        }

        private static bool HasCitizenIdColumn(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'CitizenId') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) == 1;
        }

        private static async Task<bool> HasCitizenIdColumnAsync(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'CitizenId') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) == 1;
        }

        private static bool HasPhoneNumberColumn(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'PhoneNumber') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) == 1;
        }

        private static async Task<bool> HasPhoneNumberColumnAsync(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'PhoneNumber') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) == 1;
        }

        private static bool HasLoyaltyPointsColumn(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'LoyaltyPoints') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) == 1;
        }

        private static async Task<bool> HasLoyaltyPointsColumnAsync(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = "SELECT CASE WHEN COL_LENGTH('dbo.AppUser', 'LoyaltyPoints') IS NOT NULL THEN 1 ELSE 0 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            object? result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) == 1;
        }

        private static string GetUserSelectColumns(bool includeIsActive, bool includeCitizenId = false, bool includePhoneNumber = false, bool includeLoyaltyPoints = false)
        {
            var cols = new List<string>
            {
                "UserId", "Username", "PasswordHash", "FullName", "Role", "Balance", "MemberTier", "CreatedAt"
            };
            if (includeIsActive) cols.Add("IsActive");
            if (includeCitizenId) cols.Add("CitizenId");
            if (includePhoneNumber) cols.Add("PhoneNumber");
            if (includeLoyaltyPoints) cols.Add("LoyaltyPoints");
            return string.Join(", ", cols);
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

        private static string NormalizeRole(string? role)
        {
            if (string.IsNullOrWhiteSpace(role))
                return "Member";

            string trimmed = role.Trim();
            string? match = AllowedRoles.FirstOrDefault(r => string.Equals(r, trimmed, StringComparison.OrdinalIgnoreCase));
            return match ?? string.Empty;
        }

        private static bool TryNormalizeTier(string? tier, out string normalizedTier)
        {
            if (string.IsNullOrWhiteSpace(tier))
            {
                normalizedTier = "Standard";
                return true;
            }

            string trimmed = tier.Trim();
            string? match = AllowedTiers.FirstOrDefault(t => string.Equals(t, trimmed, StringComparison.OrdinalIgnoreCase));
            if (match == null)
            {
                normalizedTier = string.Empty;
                return false;
            }

            normalizedTier = match;
            return true;
        }

        // ==========================================
        // CRUD OPERATIONS (IRepository<AppUser>)
        // ==========================================

        public List<AppUser> GetAll()
        {
            var list = new List<AppUser>();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                string cols = GetUserSelectColumns(HasIsActiveColumn(conn), HasCitizenIdColumn(conn), HasPhoneNumberColumn(conn), HasLoyaltyPointsColumn(conn));
                string sql = $@"SELECT {cols}
                                FROM AppUser
                                ORDER BY UserId";
                using var cmd = new SqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(MapUser(reader));
                }
                return list;
            }
            catch when (!opened)
            {
                return CloneFallbackUsers();
            }
        }

        public async Task<List<AppUser>> GetAllAsync()
        {
            var list = new List<AppUser>();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                bool hasIsActive = await HasIsActiveColumnAsync(conn).ConfigureAwait(false);
                bool hasCitizenId = await HasCitizenIdColumnAsync(conn).ConfigureAwait(false);
                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false);
                bool hasLoyaltyPoints = await HasLoyaltyPointsColumnAsync(conn).ConfigureAwait(false);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, hasPhoneNumber, hasLoyaltyPoints);
                string sql = $@"SELECT {cols}
                                FROM AppUser
                                ORDER BY UserId";
                using var cmd = new SqlCommand(sql, conn);
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    list.Add(MapUser(reader));
                }
                return list;
            }
            catch when (!opened)
            {
                return CloneFallbackUsers();
            }
        }

        public AppUser? GetById(int id)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                string cols = GetUserSelectColumns(HasIsActiveColumn(conn), HasCitizenIdColumn(conn), HasPhoneNumberColumn(conn), HasLoyaltyPointsColumn(conn));
                string sql = $@"SELECT {cols}
                                FROM AppUser
                                WHERE UserId = @UserId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u => u.UserId == id);
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public async Task<AppUser?> GetByIdAsync(int id)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                bool hasIsActive = await HasIsActiveColumnAsync(conn).ConfigureAwait(false);
                bool hasCitizenId = await HasCitizenIdColumnAsync(conn).ConfigureAwait(false);
                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false);
                bool hasLoyaltyPoints = await HasLoyaltyPointsColumnAsync(conn).ConfigureAwait(false);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, hasPhoneNumber, hasLoyaltyPoints);
                string sql = $@"SELECT {cols}
                                FROM AppUser
                                WHERE UserId = @UserId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                if (await reader.ReadAsync().ConfigureAwait(false))
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u => u.UserId == id);
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public AppUser? GetByUsername(string usernameOrPhone)
        {
            if (string.IsNullOrWhiteSpace(usernameOrPhone))
                return null;

            string trimmedInput = usernameOrPhone.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                bool hasIsActive = HasIsActiveColumn(conn);
                bool hasCitizenId = HasCitizenIdColumn(conn);
                bool hasPhoneNumber = HasPhoneNumberColumn(conn);
                bool hasLoyaltyPoints = HasLoyaltyPointsColumn(conn);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, hasPhoneNumber, hasLoyaltyPoints);
                string sql = hasPhoneNumber
                    ? $@"SELECT {cols}
                        FROM AppUser
                        WHERE Username = @Input OR PhoneNumber = @Input"
                    : $@"SELECT {cols}
                        FROM AppUser
                        WHERE Username = @Input";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Input", SqlDbType.NVarChar, 50).Value = trimmedInput;
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u =>
                        u.Username.Equals(trimmedInput, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(trimmedInput, StringComparison.OrdinalIgnoreCase)));
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public async Task<AppUser?> GetByUsernameAsync(string usernameOrPhone)
        {
            if (string.IsNullOrWhiteSpace(usernameOrPhone))
                return null;

            string trimmedInput = usernameOrPhone.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                bool hasIsActive = await HasIsActiveColumnAsync(conn).ConfigureAwait(false);
                bool hasCitizenId = await HasCitizenIdColumnAsync(conn).ConfigureAwait(false);
                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false);
                bool hasLoyaltyPoints = await HasLoyaltyPointsColumnAsync(conn).ConfigureAwait(false);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, hasPhoneNumber, hasLoyaltyPoints);
                string sql = hasPhoneNumber
                    ? $@"SELECT {cols}
                        FROM AppUser
                        WHERE Username = @Input OR PhoneNumber = @Input"
                    : $@"SELECT {cols}
                        FROM AppUser
                        WHERE Username = @Input";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Input", SqlDbType.NVarChar, 50).Value = trimmedInput;
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                if (await reader.ReadAsync().ConfigureAwait(false))
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u =>
                        u.Username.Equals(trimmedInput, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(trimmedInput, StringComparison.OrdinalIgnoreCase)));
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public AppUser? GetByPhoneNumber(string phoneNumber)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return null;

            string trimmed = phoneNumber.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                if (!HasPhoneNumberColumn(conn))
                    return null;

                string cols = GetUserSelectColumns(HasIsActiveColumn(conn), HasCitizenIdColumn(conn), true, HasLoyaltyPointsColumn(conn));
                string sql = $@"SELECT {cols}
                                FROM AppUser
                                WHERE PhoneNumber = @PhoneNumber";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = trimmed;
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u => !string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public async Task<AppUser?> GetByPhoneNumberAsync(string phoneNumber)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return null;

            string trimmed = phoneNumber.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                if (!await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false))
                    return null;

                bool hasIsActive = await HasIsActiveColumnAsync(conn).ConfigureAwait(false);
                bool hasCitizenId = await HasCitizenIdColumnAsync(conn).ConfigureAwait(false);
                bool hasLoyaltyPoints = await HasLoyaltyPointsColumnAsync(conn).ConfigureAwait(false);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, true, hasLoyaltyPoints);
                string sql = $@"SELECT {cols}
                                FROM AppUser
                                WHERE PhoneNumber = @PhoneNumber";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = trimmed;
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                if (await reader.ReadAsync().ConfigureAwait(false))
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u => !string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public AppUser? GetByUsernameOrPhone(string identifier)
        {
            if (string.IsNullOrWhiteSpace(identifier))
                return null;

            string trimmed = identifier.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                bool hasIsActive = HasIsActiveColumn(conn);
                bool hasCitizenId = HasCitizenIdColumn(conn);
                bool hasPhoneNumber = HasPhoneNumberColumn(conn);
                bool hasLoyaltyPoints = HasLoyaltyPointsColumn(conn);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, hasPhoneNumber, hasLoyaltyPoints);

                var whereClauses = new List<string> { "Username = @Identifier" };
                if (hasPhoneNumber) whereClauses.Add("PhoneNumber = @Identifier");
                if (hasCitizenId) whereClauses.Add("CitizenId = @Identifier");

                string sql = $@"SELECT {cols}
                                FROM AppUser
                                WHERE {string.Join(" OR ", whereClauses)}";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Identifier", SqlDbType.NVarChar, 50).Value = trimmed;
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u =>
                        u.Username.Equals(trimmed, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrEmpty(u.CitizenId) && u.CitizenId.Equals(trimmed, StringComparison.OrdinalIgnoreCase)));
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public async Task<AppUser?> GetByUsernameOrPhoneAsync(string identifier)
        {
            if (string.IsNullOrWhiteSpace(identifier))
                return null;

            string trimmed = identifier.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                bool hasIsActive = await HasIsActiveColumnAsync(conn).ConfigureAwait(false);
                bool hasCitizenId = await HasCitizenIdColumnAsync(conn).ConfigureAwait(false);
                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false);
                bool hasLoyaltyPoints = await HasLoyaltyPointsColumnAsync(conn).ConfigureAwait(false);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, hasPhoneNumber, hasLoyaltyPoints);

                var whereClauses = new List<string> { "Username = @Identifier" };
                if (hasPhoneNumber) whereClauses.Add("PhoneNumber = @Identifier");
                if (hasCitizenId) whereClauses.Add("CitizenId = @Identifier");

                string sql = $@"SELECT {cols}
                                FROM AppUser
                                WHERE {string.Join(" OR ", whereClauses)}";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Identifier", SqlDbType.NVarChar, 50).Value = trimmed;
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                if (await reader.ReadAsync().ConfigureAwait(false))
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u =>
                        u.Username.Equals(trimmed, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrEmpty(u.CitizenId) && u.CitizenId.Equals(trimmed, StringComparison.OrdinalIgnoreCase)));
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public AppUser? GetByCitizenId(string citizenId)
        {
            if (string.IsNullOrWhiteSpace(citizenId))
                return null;

            string trimmed = citizenId.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                if (!HasCitizenIdColumn(conn))
                    return null;

                bool hasPhoneNumber = HasPhoneNumberColumn(conn);
                bool hasLoyaltyPoints = HasLoyaltyPointsColumn(conn);
                string cols = GetUserSelectColumns(HasIsActiveColumn(conn), true, hasPhoneNumber, hasLoyaltyPoints);
                string sql = $@"SELECT {cols}
                                FROM AppUser
                                WHERE CitizenId = @CitizenId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = trimmed;
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u => !string.IsNullOrEmpty(u.CitizenId) && u.CitizenId.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public async Task<AppUser?> GetByCitizenIdAsync(string citizenId)
        {
            if (string.IsNullOrWhiteSpace(citizenId))
                return null;

            string trimmed = citizenId.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                if (!await HasCitizenIdColumnAsync(conn).ConfigureAwait(false))
                    return null;

                bool hasIsActive = await HasIsActiveColumnAsync(conn).ConfigureAwait(false);
                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false);
                bool hasLoyaltyPoints = await HasLoyaltyPointsColumnAsync(conn).ConfigureAwait(false);
                string cols = GetUserSelectColumns(hasIsActive, true, hasPhoneNumber, hasLoyaltyPoints);
                string sql = $@"SELECT {cols}
                                FROM AppUser
                                WHERE CitizenId = @CitizenId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = trimmed;
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                if (await reader.ReadAsync().ConfigureAwait(false))
                {
                    return MapUser(reader);
                }
                return null;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u => !string.IsNullOrEmpty(u.CitizenId) && u.CitizenId.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
                    return found == null ? null : CloneUser(found);
                }
            }
        }

        public bool IsCitizenIdExists(string citizenId, int? excludeUserId = null)
        {
            if (string.IsNullOrWhiteSpace(citizenId))
                return false;

            string trimmed = citizenId.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                if (!HasCitizenIdColumn(conn))
                    return false;

                string sql = excludeUserId.HasValue
                    ? "SELECT COUNT(1) FROM dbo.AppUser WHERE CitizenId = @CitizenId AND UserId <> @ExcludeUserId"
                    : "SELECT COUNT(1) FROM dbo.AppUser WHERE CitizenId = @CitizenId";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = trimmed;
                if (excludeUserId.HasValue)
                    cmd.Parameters.Add("@ExcludeUserId", SqlDbType.Int).Value = excludeUserId.Value;

                object? result = cmd.ExecuteScalar();
                return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackUsers.Any(u =>
                        !string.IsNullOrEmpty(u.CitizenId) &&
                        string.Equals(u.CitizenId, trimmed, StringComparison.OrdinalIgnoreCase) &&
                        (!excludeUserId.HasValue || u.UserId != excludeUserId.Value));
                }
            }
        }

        public async Task<bool> IsCitizenIdExistsAsync(string citizenId, int? excludeUserId = null)
        {
            if (string.IsNullOrWhiteSpace(citizenId))
                return false;

            string trimmed = citizenId.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                if (!await HasCitizenIdColumnAsync(conn).ConfigureAwait(false))
                    return false;

                string sql = excludeUserId.HasValue
                    ? "SELECT COUNT(1) FROM dbo.AppUser WHERE CitizenId = @CitizenId AND UserId <> @ExcludeUserId"
                    : "SELECT COUNT(1) FROM dbo.AppUser WHERE CitizenId = @CitizenId";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = trimmed;
                if (excludeUserId.HasValue)
                    cmd.Parameters.Add("@ExcludeUserId", SqlDbType.Int).Value = excludeUserId.Value;

                object? result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
                return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackUsers.Any(u =>
                        !string.IsNullOrEmpty(u.CitizenId) &&
                        string.Equals(u.CitizenId, trimmed, StringComparison.OrdinalIgnoreCase) &&
                        (!excludeUserId.HasValue || u.UserId != excludeUserId.Value));
                }
            }
        }

        public bool IsPhoneNumberExists(string phoneNumber, int? excludeUserId = null)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return false;

            string trimmed = phoneNumber.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                if (!HasPhoneNumberColumn(conn))
                    return false;

                string sql = excludeUserId.HasValue
                    ? "SELECT COUNT(1) FROM dbo.AppUser WHERE PhoneNumber = @PhoneNumber AND UserId <> @ExcludeUserId"
                    : "SELECT COUNT(1) FROM dbo.AppUser WHERE PhoneNumber = @PhoneNumber";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = trimmed;
                if (excludeUserId.HasValue)
                    cmd.Parameters.Add("@ExcludeUserId", SqlDbType.Int).Value = excludeUserId.Value;

                object? result = cmd.ExecuteScalar();
                return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackUsers.Any(u =>
                        !string.IsNullOrEmpty(u.PhoneNumber) &&
                        string.Equals(u.PhoneNumber, trimmed, StringComparison.OrdinalIgnoreCase) &&
                        (!excludeUserId.HasValue || u.UserId != excludeUserId.Value));
                }
            }
        }

        public async Task<bool> IsPhoneNumberExistsAsync(string phoneNumber, int? excludeUserId = null)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return false;

            string trimmed = phoneNumber.Trim();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                if (!await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false))
                    return false;

                string sql = excludeUserId.HasValue
                    ? "SELECT COUNT(1) FROM dbo.AppUser WHERE PhoneNumber = @PhoneNumber AND UserId <> @ExcludeUserId"
                    : "SELECT COUNT(1) FROM dbo.AppUser WHERE PhoneNumber = @PhoneNumber";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = trimmed;
                if (excludeUserId.HasValue)
                    cmd.Parameters.Add("@ExcludeUserId", SqlDbType.Int).Value = excludeUserId.Value;

                object? result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
                return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackUsers.Any(u =>
                        !string.IsNullOrEmpty(u.PhoneNumber) &&
                        string.Equals(u.PhoneNumber, trimmed, StringComparison.OrdinalIgnoreCase) &&
                        (!excludeUserId.HasValue || u.UserId != excludeUserId.Value));
                }
            }
        }

        // ==========================================
        // AUTHENTICATION (LOGIN & SESSION)
        // ==========================================

        public bool TryAuthenticate(string? usernameOrPhone, string? password, out AppUser? authenticatedUser, out string errorMessage)
        {
            authenticatedUser = null;
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(usernameOrPhone) || string.IsNullOrEmpty(password))
            {
                errorMessage = "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.";
                return false;
            }

            AppUser? found = GetByUsername(usernameOrPhone.Trim());
            if (found == null || !VerifyPassword(password, found.PasswordHash))
            {
                DBAuditLog.RecordSafe(
                    AuditActionType.LoginFailed,
                    $"Đăng nhập thất bại cho tài khoản '{usernameOrPhone.Trim()}' (sai tên đăng nhập hoặc mật khẩu)",
                    targetEntity: "AppUser",
                    targetId: found?.UserId.ToString(CultureInfo.InvariantCulture),
                    severity: "Warning",
                    actorUserId: found?.UserId,
                    actorUsername: usernameOrPhone.Trim(),
                    actorRole: found?.Role ?? "Guest",
                    connectionFactory: _connectionFactory);
                errorMessage = "Tên đăng nhập hoặc mật khẩu không chính xác.";
                return false;
            }

            if (!found.IsActive)
            {
                DBAuditLog.RecordSafe(
                    AuditActionType.LoginFailed,
                    $"Từ chối đăng nhập vì tài khoản '{found.Username}' đang bị khóa",
                    targetEntity: "AppUser",
                    targetId: found.UserId.ToString(CultureInfo.InvariantCulture),
                    severity: "Warning",
                    actorUserId: found.UserId,
                    actorUsername: found.Username,
                    actorRole: found.Role,
                    connectionFactory: _connectionFactory);
                errorMessage = "Tài khoản này đã bị khóa. Vui lòng liên hệ Quản lý.";
                return false;
            }

            // Tự động nâng cấp mật khẩu cũ dạng văn bản thuần sang PBKDF2-SHA256 trong CSDL ngay khi đăng nhập thành công
            if (!found.PasswordHash.StartsWith("PBKDF2$", StringComparison.Ordinal))
            {
                TryUpgradeLegacyPasswordHash(found.UserId, password);
            }

            found.PasswordHash = string.Empty;
            authenticatedUser = found;
            DBAuditLog.RecordSafe(
                AuditActionType.LoginSuccess,
                $"Đăng nhập thành công vào hệ thống ({found.FullName} — {found.Role})",
                targetEntity: "AppUser",
                targetId: found.UserId.ToString(CultureInfo.InvariantCulture),
                severity: "Info",
                actorUserId: found.UserId,
                actorUsername: found.Username,
                actorRole: found.Role,
                connectionFactory: _connectionFactory);
            return true;
        }

        public async Task<(bool Success, AppUser? User, string ErrorMessage)> AuthenticateAsync(string? usernameOrPhone, string? password)
        {
            if (string.IsNullOrWhiteSpace(usernameOrPhone) || string.IsNullOrEmpty(password))
            {
                return (false, null, "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.");
            }

            AppUser? found = await GetByUsernameAsync(usernameOrPhone.Trim()).ConfigureAwait(false);
            if (found == null || !VerifyPassword(password, found.PasswordHash))
            {
                DBAuditLog.RecordSafe(
                    AuditActionType.LoginFailed,
                    $"Đăng nhập thất bại cho tài khoản '{usernameOrPhone.Trim()}' (sai tên đăng nhập hoặc mật khẩu)",
                    targetEntity: "AppUser",
                    targetId: found?.UserId.ToString(CultureInfo.InvariantCulture),
                    severity: "Warning",
                    actorUserId: found?.UserId,
                    actorUsername: usernameOrPhone.Trim(),
                    actorRole: found?.Role ?? "Guest",
                    connectionFactory: _connectionFactory);
                return (false, null, "Tên đăng nhập hoặc mật khẩu không chính xác.");
            }

            if (!found.IsActive)
            {
                DBAuditLog.RecordSafe(
                    AuditActionType.LoginFailed,
                    $"Từ chối đăng nhập vì tài khoản '{found.Username}' đang bị khóa",
                    targetEntity: "AppUser",
                    targetId: found.UserId.ToString(CultureInfo.InvariantCulture),
                    severity: "Warning",
                    actorUserId: found.UserId,
                    actorUsername: found.Username,
                    actorRole: found.Role,
                    connectionFactory: _connectionFactory);
                return (false, null, "Tài khoản này đã bị khóa. Vui lòng liên hệ Quản lý.");
            }

            if (!found.PasswordHash.StartsWith("PBKDF2$", StringComparison.Ordinal))
            {
                TryUpgradeLegacyPasswordHash(found.UserId, password);
            }

            found.PasswordHash = string.Empty;
            DBAuditLog.RecordSafe(
                AuditActionType.LoginSuccess,
                $"Đăng nhập thành công vào hệ thống ({found.FullName} — {found.Role})",
                targetEntity: "AppUser",
                targetId: found.UserId.ToString(CultureInfo.InvariantCulture),
                severity: "Info",
                actorUserId: found.UserId,
                actorUsername: found.Username,
                actorRole: found.Role,
                connectionFactory: _connectionFactory);
            return (true, found, string.Empty);
        }

        private void TryUpgradeLegacyPasswordHash(int userId, string rawPassword)
        {
            if (userId <= 0 || string.IsNullOrEmpty(rawPassword))
                return;

            try
            {
                string upgradedHash = HashPassword(rawPassword);
                using var conn = _connectionFactory();
                conn.Open();
                const string sql = "UPDATE dbo.AppUser SET PasswordHash = @Hash WHERE UserId = @UserId AND PasswordHash NOT LIKE 'PBKDF2$%'";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Hash", SqlDbType.NVarChar, 255).Value = upgradedHash;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // Best-effort upgrade; non-fatal in offline mode
            }
        }

        public AppUser? Authenticate(string? usernameOrPhone, string? password) =>
            TryAuthenticate(usernameOrPhone, password, out AppUser? user, out _) ? user : null;

        /// <summary>
        /// Khóa hoặc kích hoạt lại tài khoản hội viên vi phạm quy định phòng máy (cập nhật cột IsActive).
        /// Trả về false nếu DB chưa có cột IsActive hoặc không tìm thấy userId; khi mất kết nối SQL sẽ chuyển sang dữ liệu dự phòng.
        /// </summary>
        public bool SetUserActiveStatus(int userId, bool isActive)
        {
            if (userId <= 0)
                return false;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                if (!HasIsActiveColumn(conn))
                    return false;

                const string sql = "UPDATE AppUser SET IsActive = @IsActive WHERE UserId = @UserId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = isActive;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                bool ok = cmd.ExecuteNonQuery() > 0;
                if (ok)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.AccountLockToggle,
                        isActive ? $"Mở khóa tài khoản UserId #{userId}" : $"Khóa tài khoản UserId #{userId}",
                        targetEntity: "AppUser",
                        targetId: userId.ToString(CultureInfo.InvariantCulture),
                        severity: isActive ? "Warning" : "Critical",
                        connectionFactory: _connectionFactory);
                }
                return ok;
            }
            catch when (!opened)
            {
                bool ok;
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u => u.UserId == userId);
                    if (found == null)
                        return false;

                    found.IsActive = isActive;
                    ok = true;
                }
                if (ok)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.AccountLockToggle,
                        isActive ? $"Mở khóa tài khoản UserId #{userId}" : $"Khóa tài khoản UserId #{userId}",
                        targetEntity: "AppUser",
                        targetId: userId.ToString(CultureInfo.InvariantCulture),
                        severity: isActive ? "Warning" : "Critical",
                        connectionFactory: _connectionFactory);
                }
                return ok;
            }
        }

        /// <summary>
        /// Phiên bản bất đồng bộ của <see cref="SetUserActiveStatus"/>: khóa hoặc kích hoạt lại tài khoản hội viên (IsActive).
        /// Trả về false nếu userId không hợp lệ (&lt;= 0), DB chưa có cột IsActive hoặc không tìm thấy tài khoản.
        /// </summary>
        public async Task<bool> SetUserActiveStatusAsync(int userId, bool isActive)
        {
            if (userId <= 0)
                return false;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                if (!await HasIsActiveColumnAsync(conn).ConfigureAwait(false))
                    return false;

                const string sql = "UPDATE dbo.AppUser SET IsActive = @IsActive WHERE UserId = @UserId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = isActive;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                bool ok = await cmd.ExecuteNonQueryAsync().ConfigureAwait(false) > 0;
                if (ok)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.AccountLockToggle,
                        isActive ? $"Mở khóa tài khoản UserId #{userId}" : $"Khóa tài khoản UserId #{userId}",
                        targetEntity: "AppUser",
                        targetId: userId.ToString(CultureInfo.InvariantCulture),
                        severity: isActive ? "Warning" : "Critical",
                        connectionFactory: _connectionFactory);
                }
                return ok;
            }
            catch when (!opened)
            {
                bool ok;
                lock (_fallbackLock)
                {
                    var found = _fallbackUsers.Find(u => u.UserId == userId);
                    if (found == null)
                        return false;
                    found.IsActive = isActive;
                    ok = true;
                }
                if (ok)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.AccountLockToggle,
                        isActive ? $"Mở khóa tài khoản UserId #{userId}" : $"Khóa tài khoản UserId #{userId}",
                        targetEntity: "AppUser",
                        targetId: userId.ToString(CultureInfo.InvariantCulture),
                        severity: isActive ? "Warning" : "Critical",
                        connectionFactory: _connectionFactory);
                }
                return ok;
            }
        }

        private static WalletTransaction MapWalletTransaction(SqlDataReader reader)
        {
            return new WalletTransaction
            {
                TransactionId = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                SessionId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                TransactionType = reader.IsDBNull(3) ? "TopUp" : reader.GetString(3),
                Amount = reader.IsDBNull(4) ? 0m : reader.GetDecimal(4),
                BalanceBefore = reader.IsDBNull(5) ? 0m : reader.GetDecimal(5),
                BalanceAfter = reader.IsDBNull(6) ? 0m : reader.GetDecimal(6),
                PaymentMethod = reader.IsDBNull(7) ? null : reader.GetString(7),
                Description = reader.IsDBNull(8) ? null : reader.GetString(8),
                CreatedByUserId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                CreatedAt = reader.IsDBNull(10) ? DateTime.Now : reader.GetDateTime(10)
            };
        }

        private static WalletTransaction CloneWalletTransaction(WalletTransaction transaction) =>
            new()
            {
                TransactionId = transaction.TransactionId,
                UserId = transaction.UserId,
                SessionId = transaction.SessionId,
                TransactionType = transaction.TransactionType,
                Amount = transaction.Amount,
                BalanceBefore = transaction.BalanceBefore,
                BalanceAfter = transaction.BalanceAfter,
                PaymentMethod = transaction.PaymentMethod,
                Description = transaction.Description,
                CreatedByUserId = transaction.CreatedByUserId,
                CreatedAt = transaction.CreatedAt
            };

        /// <summary>
        /// Truy vấn lịch sử giao dịch ví (Nạp tiền, Trừ cước, Hoàn tiền) của một hội viên, mới nhất xếp trước.
        /// Trả về danh sách rỗng nếu userId không hợp lệ; khi mất kết nối SQL sẽ đọc từ dữ liệu dự phòng.
        /// </summary>
        public List<WalletTransaction> GetWalletTransactionsByUserId(int userId)
        {
            if (userId <= 0)
                return new List<WalletTransaction>();

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = @"
                    IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                        SELECT TransactionId, UserId, SessionId, TransactionType, Amount,
                               BalanceBefore, BalanceAfter, PaymentMethod, Description,
                               CreatedByUserId, CreatedAt
                        FROM dbo.WalletTransaction
                        WHERE UserId = @UserId
                        ORDER BY CreatedAt DESC, TransactionId DESC;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                using var reader = cmd.ExecuteReader();
                var result = new List<WalletTransaction>();
                while (reader.Read())
                    result.Add(MapWalletTransaction(reader));
                return result;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackWalletTransactions
                        .Where(t => t.UserId == userId)
                        .OrderByDescending(t => t.CreatedAt)
                        .ThenByDescending(t => t.TransactionId)
                        .Select(CloneWalletTransaction)
                        .ToList();
                }
            }
        }

        /// <summary>
        /// Phiên bản bất đồng bộ của <see cref="GetWalletTransactionsByUserId"/>: lấy lịch sử giao dịch ví của hội viên, mới nhất xếp trước.
        /// </summary>
        public async Task<List<WalletTransaction>> GetWalletTransactionsByUserIdAsync(int userId)
        {
            if (userId <= 0)
                return new List<WalletTransaction>();

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                const string sql = @"
                    IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                        SELECT TransactionId, UserId, SessionId, TransactionType, Amount,
                               BalanceBefore, BalanceAfter, PaymentMethod, Description,
                               CreatedByUserId, CreatedAt
                        FROM dbo.WalletTransaction
                        WHERE UserId = @UserId
                        ORDER BY CreatedAt DESC, TransactionId DESC;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                var result = new List<WalletTransaction>();
                while (await reader.ReadAsync().ConfigureAwait(false))
                    result.Add(MapWalletTransaction(reader));
                return result;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackWalletTransactions
                        .Where(t => t.UserId == userId)
                        .OrderByDescending(t => t.CreatedAt)
                        .ThenByDescending(t => t.TransactionId)
                        .Select(CloneWalletTransaction)
                        .ToList();
                }
            }
        }

        public List<WalletTransaction> GetWalletTransactions(int userId) =>
            GetWalletTransactionsByUserId(userId);

        public Task<List<WalletTransaction>> GetWalletTransactionsAsync(int userId) =>
            GetWalletTransactionsByUserIdAsync(userId);

        public List<WalletTransaction> GetWalletTransactions()
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = @"
                    IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                        SELECT TransactionId, UserId, SessionId, TransactionType, Amount,
                               BalanceBefore, BalanceAfter, PaymentMethod, Description,
                               CreatedByUserId, CreatedAt
                        FROM dbo.WalletTransaction
                        ORDER BY CreatedAt DESC, TransactionId DESC;";
                using var cmd = new SqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                var result = new List<WalletTransaction>();
                while (reader.Read())
                    result.Add(MapWalletTransaction(reader));
                return result;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackWalletTransactions
                        .OrderByDescending(t => t.CreatedAt)
                        .ThenByDescending(t => t.TransactionId)
                        .Select(CloneWalletTransaction)
                        .ToList();
                }
            }
        }

        public async Task<List<WalletTransaction>> GetWalletTransactionsAsync()
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                const string sql = @"
                    IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                        SELECT TransactionId, UserId, SessionId, TransactionType, Amount,
                               BalanceBefore, BalanceAfter, PaymentMethod, Description,
                               CreatedByUserId, CreatedAt
                        FROM dbo.WalletTransaction
                        ORDER BY CreatedAt DESC, TransactionId DESC;";
                using var cmd = new SqlCommand(sql, conn);
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                var result = new List<WalletTransaction>();
                while (await reader.ReadAsync().ConfigureAwait(false))
                    result.Add(MapWalletTransaction(reader));
                return result;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackWalletTransactions
                        .OrderByDescending(t => t.CreatedAt)
                        .ThenByDescending(t => t.TransactionId)
                        .Select(CloneWalletTransaction)
                        .ToList();
                }
            }
        }

        /// <summary>
        /// Xếp hạng các hội viên (Role = Member) có số dư ví cao nhất bằng LINQ.
        /// Khi số dư bằng nhau thì xếp theo UserId tăng dần; topCount &lt;= 0 trả về danh sách rỗng.
        /// </summary>
        public static List<AppUser> GetTopMembersByBalance(IEnumerable<AppUser> users, int topCount = 5)
        {
            ArgumentNullException.ThrowIfNull(users);
            if (topCount <= 0)
                return new List<AppUser>();

            return users
                .Where(u => string.Equals(u.Role, "Member", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(u => u.Balance)
                .ThenBy(u => u.UserId)
                .Take(topCount)
                .ToList();
        }

        /// <summary>
        /// Xếp hạng hội viên nạp tiền nhiều nhất bằng LINQ (GroupBy theo UserId trên các giao dịch TopUp) phục vụ chính sách chăm sóc khách hàng.
        /// Sắp xếp theo tổng tiền nạp giảm dần, rồi số lần nạp, rồi UserId; chỉ tính tài khoản có Role = Member.
        /// </summary>
        public static List<MemberTopUpSummary> BuildTopMembersByTopUp(
            IEnumerable<AppUser> users,
            IEnumerable<WalletTransaction> transactions,
            int topCount = 5)
        {
            ArgumentNullException.ThrowIfNull(users);
            ArgumentNullException.ThrowIfNull(transactions);
            if (topCount <= 0)
                return new List<MemberTopUpSummary>();

            var memberLookup = users
                .Where(u => string.Equals(u.Role, "Member", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(u => u.UserId);

            return transactions
                .Where(t => string.Equals(t.TransactionType, "TopUp", StringComparison.OrdinalIgnoreCase))
                .Where(t => !IsPromoBonusTransaction(t.PaymentMethod))
                .GroupBy(t => t.UserId)
                .Where(g => memberLookup.ContainsKey(g.Key))
                .Select(g =>
                {
                    var user = memberLookup[g.Key];
                    return new MemberTopUpSummary
                    {
                        UserId = user.UserId,
                        Username = user.Username,
                        FullName = user.FullName,
                        MemberTier = user.MemberTier,
                        IsActive = user.IsActive,
                        TopUpCount = g.Count(),
                        TotalTopUpAmount = g.Sum(x => x.Amount)
                    };
                })
                .OrderByDescending(x => x.TotalTopUpAmount)
                .ThenByDescending(x => x.TopUpCount)
                .ThenBy(x => x.UserId)
                .Take(topCount)
                .ToList();
        }

        /// <summary>
        /// Lấy Top hội viên nạp tiền nhiều nhất: tổng hợp giao dịch TopUp từ bảng WalletTransaction rồi ghép với danh sách hội viên đã cache.
        /// Khi mất kết nối SQL sẽ chuyển sang <see cref="BuildTopMembersByTopUp"/> trên dữ liệu dự phòng.
        /// </summary>
        public async Task<List<MemberTopUpSummary>> GetTopMembersByTopUpAsync(
            IEnumerable<AppUser> cachedUsers, int topCount = 5)
        {
            ArgumentNullException.ThrowIfNull(cachedUsers);
            if (topCount <= 0)
                return new List<MemberTopUpSummary>();

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;

                const string sql = @"
                    IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                        SELECT UserId, COUNT(1) AS TopUpCount, SUM(Amount) AS TotalTopUp
                        FROM dbo.WalletTransaction
                        WHERE TransactionType = N'TopUp'
                          AND ISNULL(PaymentMethod, N'') <> @BonusMethod
                        GROUP BY UserId;";
                var totals = new Dictionary<int, (int Count, decimal Amount)>();
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@BonusMethod", SqlDbType.NVarChar, 50).Value = DepositPromotionEngine.BonusPaymentMethod;
                using (var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false))
                {
                    while (await reader.ReadAsync().ConfigureAwait(false))
                    {
                        int userId = reader.GetInt32(0);
                        int count = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                        decimal amount = reader.IsDBNull(2) ? 0m : reader.GetDecimal(2);
                        totals[userId] = (count, amount);
                    }
                }

                return cachedUsers
                    .Where(u => string.Equals(u.Role, "Member", StringComparison.OrdinalIgnoreCase)
                        && totals.ContainsKey(u.UserId))
                    .Select(u => new MemberTopUpSummary
                    {
                        UserId = u.UserId,
                        Username = u.Username,
                        FullName = u.FullName,
                        MemberTier = u.MemberTier,
                        IsActive = u.IsActive,
                        TopUpCount = totals[u.UserId].Count,
                        TotalTopUpAmount = totals[u.UserId].Amount
                    })
                    .OrderByDescending(x => x.TotalTopUpAmount)
                    .ThenByDescending(x => x.TopUpCount)
                    .ThenBy(x => x.UserId)
                    .Take(topCount)
                    .ToList();
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                    return BuildTopMembersByTopUp(cachedUsers, _fallbackWalletTransactions, topCount);
            }
        }

        public async Task<List<MemberTopUpSummary>> GetTopMembersByTopUpAsync(int topCount = 5)
        {
            var users = await GetAllAsync().ConfigureAwait(false);
            return await GetTopMembersByTopUpAsync(users, topCount).ConfigureAwait(false);
        }

        public List<MemberTopUpSummary> GetTopMembersByTopUp(IEnumerable<AppUser>? cachedUsers = null, int topCount = 5)
        {
            if (topCount <= 0)
                return new List<MemberTopUpSummary>();

            cachedUsers ??= GetAll();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;

                const string sql = @"
                    IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                        SELECT UserId, COUNT(1) AS TopUpCount, SUM(Amount) AS TotalTopUp
                        FROM dbo.WalletTransaction
                        WHERE TransactionType = N'TopUp'
                        GROUP BY UserId;";
                var totals = new Dictionary<int, (int Count, decimal Amount)>();
                using (var cmd = new SqlCommand(sql, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int userId = reader.GetInt32(0);
                        int count = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                        decimal amount = reader.IsDBNull(2) ? 0m : reader.GetDecimal(2);
                        totals[userId] = (count, amount);
                    }
                }

                return cachedUsers
                    .Where(u => string.Equals(u.Role, "Member", StringComparison.OrdinalIgnoreCase)
                        && totals.ContainsKey(u.UserId))
                    .Select(u => new MemberTopUpSummary
                    {
                        UserId = u.UserId,
                        Username = u.Username,
                        FullName = u.FullName,
                        MemberTier = u.MemberTier,
                        IsActive = u.IsActive,
                        TopUpCount = totals[u.UserId].Count,
                        TotalTopUpAmount = totals[u.UserId].Amount
                    })
                    .OrderByDescending(x => x.TotalTopUpAmount)
                    .ThenByDescending(x => x.TopUpCount)
                    .ThenBy(x => x.UserId)
                    .Take(topCount)
                    .ToList();
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                    return BuildTopMembersByTopUp(cachedUsers, _fallbackWalletTransactions, topCount);
            }
        }

        public bool Add(AppUser entity)
        {
            ArgumentNullException.ThrowIfNull(entity);

            string username = entity.Username?.Trim() ?? string.Empty;
            string fullName = entity.FullName?.Trim() ?? string.Empty;
            string citizenId = entity.CitizenId?.Trim() ?? string.Empty;
            string phoneNumber = entity.PhoneNumber?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(username) || username.Length > 50 || username.Any(char.IsWhiteSpace))
                throw new ArgumentException("Tên đăng nhập không hợp lệ.", nameof(entity));
            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 100)
                throw new ArgumentException("Họ và tên không hợp lệ.", nameof(entity));
            if (entity.Balance < 0 || decimal.Round(entity.Balance, 2) != entity.Balance)
                throw new ArgumentException("Số dư tài khoản không hợp lệ.", nameof(entity));
            if (!string.IsNullOrEmpty(citizenId) && !IsValidCitizenId(citizenId))
                throw new ArgumentException("Số CCCD/CMND không đúng định dạng (phải gồm 12 số CCCD hoặc 9 số CMND cũ).", nameof(entity));
            if (!string.IsNullOrEmpty(phoneNumber) && !IsValidPhoneNumber(phoneNumber))
                throw new ArgumentException("Số điện thoại không đúng định dạng (phải gồm 10 số, bắt đầu bằng 03, 05, 07, 08, 09).", nameof(entity));

            string role = NormalizeRole(entity.Role);
            if (string.IsNullOrEmpty(role))
                throw new ArgumentException("Vai trò tài khoản không hợp lệ.", nameof(entity));

            if (!TryNormalizeTier(entity.MemberTier, out string normalizedTier))
                throw new ArgumentException("Hạng thẻ không hợp lệ (Standard, Silver, Gold).", nameof(entity));

            string tier = AppUser.ResolveUpgradedTier(normalizedTier, entity.Balance);
            string passwordHash = EnsurePasswordHash(entity.PasswordHash);

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                bool hasIsActive = HasIsActiveColumn(conn);
                bool hasCitizenId = HasCitizenIdColumn(conn);
                bool hasPhoneNumber = HasPhoneNumberColumn(conn);

                string colList = "Username, PasswordHash, FullName, Role, Balance, MemberTier, CreatedAt";
                string valList = "@Username, @PasswordHash, @FullName, @Role, @Balance, @MemberTier, GETDATE()";
                if (hasIsActive)
                {
                    colList += ", IsActive";
                    valList += ", @IsActive";
                }
                if (hasPhoneNumber)
                {
                    colList += ", PhoneNumber";
                    valList += ", @PhoneNumber";
                }
                if (hasCitizenId)
                {
                    colList += ", CitizenId";
                    valList += ", @CitizenId";
                }

                string sql = $@"INSERT INTO AppUser ({colList})
                                OUTPUT INSERTED.UserId, INSERTED.CreatedAt
                                VALUES ({valList})";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = username;
                cmd.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 255).Value = passwordHash;
                cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = fullName;
                cmd.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = role;
                cmd.Parameters.Add(CreateDecimalParameter("@Balance", entity.Balance));
                cmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = tier;
                if (hasIsActive)
                    cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = entity.IsActive;
                if (hasPhoneNumber)
                    cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = string.IsNullOrEmpty(phoneNumber) ? DBNull.Value : phoneNumber;
                if (hasCitizenId)
                    cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = string.IsNullOrEmpty(citizenId) ? DBNull.Value : citizenId;

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    entity.UserId = reader.GetInt32(0);
                    entity.CreatedAt = reader.IsDBNull(1) ? DateTime.Now : reader.GetDateTime(1);
                    entity.Username = username;
                    entity.FullName = fullName;
                    entity.Role = role;
                    entity.MemberTier = tier;
                    entity.PasswordHash = passwordHash;
                    entity.PhoneNumber = string.IsNullOrEmpty(phoneNumber) ? null : phoneNumber;
                    entity.CitizenId = string.IsNullOrEmpty(citizenId) ? null : citizenId;
                    return true;
                }
                return false;
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                if (ex.Message.Contains("PhoneNumber", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Số điện thoại đã tồn tại trong hệ thống.", ex);
                if (ex.Message.Contains("CitizenId", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Số CCCD/CMND đã tồn tại trong hệ thống.", ex);
                throw new InvalidOperationException("Tên đăng nhập đã tồn tại trong hệ thống.", ex);
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                lock (_fallbackLock)
                {
                    if (_fallbackUsers.Any(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Tên đăng nhập đã tồn tại trong hệ thống.", ex);

                    if (!string.IsNullOrEmpty(phoneNumber) && _fallbackUsers.Any(u => !string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(phoneNumber, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Số điện thoại đã tồn tại trong hệ thống.", ex);

                    if (!string.IsNullOrEmpty(citizenId) && _fallbackUsers.Any(u => !string.IsNullOrEmpty(u.CitizenId) && u.CitizenId.Equals(citizenId, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Số CCCD/CMND đã tồn tại trong hệ thống.", ex);

                    entity.UserId = _fallbackUsers.Count > 0 ? _fallbackUsers.Max(u => u.UserId) + 1 : 1;
                    entity.CreatedAt = DateTime.Now;
                    entity.Username = username;
                    entity.FullName = fullName;
                    entity.Role = role;
                    entity.MemberTier = tier;
                    entity.PasswordHash = passwordHash;
                    entity.PhoneNumber = string.IsNullOrEmpty(phoneNumber) ? null : phoneNumber;
                    entity.CitizenId = string.IsNullOrEmpty(citizenId) ? null : citizenId;
                    _fallbackUsers.Add(CloneUser(entity));
                    return true;
                }
            }
        }

        public bool Update(AppUser entity)
        {
            ValidateUpdateEntity(entity, out string username, out string fullName, out string role, out string tier);

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                bool hasCitizenId = HasCitizenIdColumn(conn);
                bool hasPhoneNumber = HasPhoneNumberColumn(conn);

                var setClauses = new List<string>
                {
                    "Username = @Username",
                    "FullName = @FullName",
                    "Role = @Role",
                    "MemberTier = @MemberTier"
                };
                if (hasCitizenId) setClauses.Add("CitizenId = @CitizenId");
                if (hasPhoneNumber) setClauses.Add("PhoneNumber = @PhoneNumber");

                string sql = $@"UPDATE AppUser
                                SET {string.Join(", ", setClauses)}
                                WHERE UserId = @UserId";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = username;
                cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = fullName;
                cmd.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = role;
                cmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = tier;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = entity.UserId;
                if (hasCitizenId)
                    cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = string.IsNullOrWhiteSpace(entity.CitizenId) ? DBNull.Value : entity.CitizenId.Trim();
                if (hasPhoneNumber)
                    cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = string.IsNullOrWhiteSpace(entity.PhoneNumber) ? DBNull.Value : entity.PhoneNumber.Trim();

                bool ok = cmd.ExecuteNonQuery() > 0;
                if (ok)
                {
                    entity.Username = username;
                    entity.FullName = fullName;
                    entity.Role = role;
                    entity.MemberTier = tier;
                    entity.CitizenId = string.IsNullOrWhiteSpace(entity.CitizenId) ? null : entity.CitizenId.Trim();
                    entity.PhoneNumber = string.IsNullOrWhiteSpace(entity.PhoneNumber) ? null : entity.PhoneNumber.Trim();
                }
                return ok;
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                if (ex.Message.Contains("PhoneNumber", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Số điện thoại mới đã thuộc về một tài khoản khác.", ex);
                if (ex.Message.Contains("CitizenId", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Số CCCD/CMND mới đã thuộc về một tài khoản khác.", ex);
                throw new InvalidOperationException("Tên đăng nhập mới đã thuộc về một tài khoản khác.", ex);
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                return UpdateFallback(entity, username, fullName, role, tier, ex);
            }
        }

        public async Task<bool> UpdateAsync(AppUser entity)
        {
            ValidateUpdateEntity(entity, out string username, out string fullName, out string role, out string tier);

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                bool hasCitizenId = await HasCitizenIdColumnAsync(conn).ConfigureAwait(false);
                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false);

                var setClauses = new List<string>
                {
                    "Username = @Username",
                    "FullName = @FullName",
                    "Role = @Role",
                    "MemberTier = @MemberTier"
                };
                if (hasCitizenId) setClauses.Add("CitizenId = @CitizenId");
                if (hasPhoneNumber) setClauses.Add("PhoneNumber = @PhoneNumber");

                string sql = $@"UPDATE AppUser
                                SET {string.Join(", ", setClauses)}
                                WHERE UserId = @UserId";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = username;
                cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = fullName;
                cmd.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = role;
                cmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = tier;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = entity.UserId;
                if (hasCitizenId)
                    cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = string.IsNullOrWhiteSpace(entity.CitizenId) ? DBNull.Value : entity.CitizenId.Trim();
                if (hasPhoneNumber)
                    cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = string.IsNullOrWhiteSpace(entity.PhoneNumber) ? DBNull.Value : entity.PhoneNumber.Trim();

                bool ok = await cmd.ExecuteNonQueryAsync().ConfigureAwait(false) > 0;
                if (ok)
                {
                    entity.Username = username;
                    entity.FullName = fullName;
                    entity.Role = role;
                    entity.MemberTier = tier;
                    entity.CitizenId = string.IsNullOrWhiteSpace(entity.CitizenId) ? null : entity.CitizenId.Trim();
                    entity.PhoneNumber = string.IsNullOrWhiteSpace(entity.PhoneNumber) ? null : entity.PhoneNumber.Trim();
                }
                return ok;
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                if (ex.Message.Contains("PhoneNumber", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Số điện thoại mới đã thuộc về một tài khoản khác.", ex);
                if (ex.Message.Contains("CitizenId", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Số CCCD/CMND mới đã thuộc về một tài khoản khác.", ex);
                throw new InvalidOperationException("Tên đăng nhập mới đã thuộc về một tài khoản khác.", ex);
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                return UpdateFallback(entity, username, fullName, role, tier, ex);
            }
        }

        public bool UpdateUser(AppUser entity) => Update(entity);
        public Task<bool> UpdateUserAsync(AppUser entity) => UpdateAsync(entity);
        public bool UpdateUser(AppUser entity, out string errorMessage)
        {
            ArgumentNullException.ThrowIfNull(entity);
            try
            {
                bool ok = Update(entity);
                errorMessage = ok ? string.Empty : "Không tìm thấy người dùng để cập nhật.";
                return ok;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        private static void ValidateUpdateEntity(
            AppUser entity,
            out string username,
            out string fullName,
            out string role,
            out string tier)
        {
            ArgumentNullException.ThrowIfNull(entity);

            username = entity.Username?.Trim() ?? string.Empty;
            fullName = entity.FullName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(username) || username.Length > 50 || username.Any(char.IsWhiteSpace))
                throw new ArgumentException("Tên đăng nhập không hợp lệ.", nameof(entity));
            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 100)
                throw new ArgumentException("Họ và tên không hợp lệ.", nameof(entity));

            if (!string.IsNullOrWhiteSpace(entity.CitizenId))
            {
                string cleanCccd = entity.CitizenId.Trim();
                if (!IsValidCitizenId(cleanCccd))
                    throw new ArgumentException("Số CCCD/CMND không đúng định dạng (phải gồm 12 số CCCD hoặc 9 số CMND cũ).", nameof(entity));
            }

            if (!string.IsNullOrWhiteSpace(entity.PhoneNumber))
            {
                string cleanPhone = entity.PhoneNumber.Trim();
                if (!IsValidPhoneNumber(cleanPhone))
                    throw new ArgumentException("Số điện thoại không đúng định dạng (phải gồm 10 số, bắt đầu bằng 03, 05, 07, 08, 09).", nameof(entity));
            }

            role = NormalizeRole(entity.Role);
            if (string.IsNullOrEmpty(role))
                throw new ArgumentException("Vai trò tài khoản không hợp lệ.", nameof(entity));

            if (!TryNormalizeTier(entity.MemberTier, out tier))
                throw new ArgumentException("Hạng thẻ không hợp lệ (Standard, Silver, Gold).", nameof(entity));
        }

        private static bool UpdateFallback(
            AppUser entity,
            string username,
            string fullName,
            string role,
            string tier,
            Exception inner)
        {
            lock (_fallbackLock)
            {
                int userId = entity.UserId;
                if (_fallbackUsers.Any(u => u.UserId != userId && u.Username.Equals(username, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Tên đăng nhập mới đã thuộc về một tài khoản khác.", inner);

                string? cleanPhone = string.IsNullOrWhiteSpace(entity.PhoneNumber) ? null : entity.PhoneNumber.Trim();
                if (cleanPhone != null && _fallbackUsers.Any(u => u.UserId != userId && !string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(cleanPhone, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Số điện thoại mới đã thuộc về một tài khoản khác.", inner);

                string? cleanCccd = string.IsNullOrWhiteSpace(entity.CitizenId) ? null : entity.CitizenId.Trim();
                if (cleanCccd != null && _fallbackUsers.Any(u => u.UserId != userId && !string.IsNullOrEmpty(u.CitizenId) && u.CitizenId.Equals(cleanCccd, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Số CCCD/CMND mới đã thuộc về một tài khoản khác.", inner);

                var idx = _fallbackUsers.FindIndex(u => u.UserId == userId);
                if (idx >= 0)
                {
                    _fallbackUsers[idx].Username = username;
                    _fallbackUsers[idx].FullName = fullName;
                    _fallbackUsers[idx].Role = role;
                    _fallbackUsers[idx].MemberTier = tier;
                    _fallbackUsers[idx].PhoneNumber = cleanPhone;
                    _fallbackUsers[idx].CitizenId = cleanCccd;
                    return true;
                }
                return false;
            }
        }

        public bool Delete(int id)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = @"
                    IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                        DELETE FROM dbo.WalletTransaction WHERE UserId = @UserId;
                    DELETE FROM dbo.AppUser WHERE UserId = @UserId;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
                return cmd.ExecuteNonQuery() > 0;
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("Không thể xóa hội viên đã có lịch sử phiên chơi trong hệ thống.", ex);
            }
            catch (Exception ex) when (!opened && ex is not InvalidOperationException)
            {
                lock (_fallbackLock)
                {
                    _fallbackWalletTransactions.RemoveAll(t => t.UserId == id);
                    return _fallbackUsers.RemoveAll(u => u.UserId == id) > 0;
                }
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                const string sql = @"
                    IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                        DELETE FROM dbo.WalletTransaction WHERE UserId = @UserId;
                    DELETE FROM dbo.AppUser WHERE UserId = @UserId;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
                return await cmd.ExecuteNonQueryAsync().ConfigureAwait(false) > 0;
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("Không thể xóa hội viên đã có lịch sử phiên chơi trong hệ thống.", ex);
            }
            catch (Exception ex) when (!opened && ex is not InvalidOperationException)
            {
                lock (_fallbackLock)
                {
                    _fallbackWalletTransactions.RemoveAll(t => t.UserId == id);
                    return _fallbackUsers.RemoveAll(u => u.UserId == id) > 0;
                }
            }
        }

        // ==========================================
        // LOGIC 1: CHANGE PASSWORD (SECURE PBKDF2)
        // ==========================================

        public bool ChangePassword(string username, string oldPassword, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrEmpty(oldPassword) ||
                string.IsNullOrEmpty(newPassword))
            {
                throw new ArgumentException("Vui lòng nhập đầy đủ tên đăng nhập, mật khẩu cũ và mật khẩu mới.");
            }

            if (newPassword.Length < 6 || newPassword.Length > 100)
            {
                throw new ArgumentException("Mật khẩu mới phải có độ dài từ 6 đến 100 ký tự.", nameof(newPassword));
            }

            return ChangePassword(username, oldPassword, newPassword, out _);
        }

        public bool ChangePassword(string username, string oldPassword, string newPassword, out string errorMessage)
        {
            if (!ValidatePasswordChangeInput(username, oldPassword, newPassword, out string trimmedUsername, out errorMessage))
                return false;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();

                int userId;
                string storedPassword;

                bool hasPhoneNumber = HasPhoneNumberColumn(conn, trans);
                string selectQuery = hasPhoneNumber
                    ? @"SELECT UserId, PasswordHash
                        FROM AppUser WITH (UPDLOCK, HOLDLOCK)
                        WHERE Username = @Identifier OR PhoneNumber = @Identifier"
                    : @"SELECT UserId, PasswordHash
                        FROM AppUser WITH (UPDLOCK, HOLDLOCK)
                        WHERE Username = @Identifier";
                using (var cmd = new SqlCommand(selectQuery, conn, trans))
                {
                    cmd.Parameters.Add("@Identifier", SqlDbType.NVarChar, 50).Value = trimmedUsername;
                    using var reader = cmd.ExecuteReader();
                    if (!reader.Read())
                    {
                        errorMessage = "Tên đăng nhập hoặc mật khẩu hiện tại không chính xác.";
                        return false;
                    }

                    userId = reader.GetInt32(0);
                    storedPassword = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                }

                if (!VerifyPassword(oldPassword, storedPassword))
                {
                    errorMessage = "Tên đăng nhập hoặc mật khẩu hiện tại không chính xác.";
                    return false;
                }

                string newHash = HashPassword(newPassword);

                const string updateQuery = @"UPDATE AppUser
                                             SET PasswordHash = @NewPassword
                                             WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(updateQuery, conn, trans))
                {
                    cmd.Parameters.Add("@NewPassword", SqlDbType.NVarChar, 255).Value = newHash;
                    cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    bool updated = cmd.ExecuteNonQuery() > 0;
                    trans.Commit();
                    if (!updated)
                    {
                        errorMessage = "Không thể cập nhật mật khẩu.";
                    }
                    else
                    {
                        DBAuditLog.RecordSafe(
                            AuditActionType.PasswordReset,
                            $"Đổi mật khẩu cho tài khoản '{trimmedUsername}' (UserId #{userId})",
                            targetEntity: "AppUser",
                            targetId: userId.ToString(CultureInfo.InvariantCulture),
                            severity: "Info",
                            connectionFactory: _connectionFactory);
                    }
                    return updated;
                }
            }
            catch when (!opened)
            {
                return ChangePasswordFallback(trimmedUsername, oldPassword, newPassword, out errorMessage);
            }
        }

        public async Task<(bool Success, string ErrorMessage)> ChangePasswordAsync(
            string username,
            string oldPassword,
            string newPassword)
        {
            if (!ValidatePasswordChangeInput(username, oldPassword, newPassword, out string trimmedUsername, out string errorMessage))
                return (false, errorMessage);

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                using var trans = conn.BeginTransaction();

                int userId;
                string storedPassword;

                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn, trans).ConfigureAwait(false);
                string selectQuery = hasPhoneNumber
                    ? @"SELECT UserId, PasswordHash
                        FROM AppUser WITH (UPDLOCK, HOLDLOCK)
                        WHERE Username = @Identifier OR PhoneNumber = @Identifier"
                    : @"SELECT UserId, PasswordHash
                        FROM AppUser WITH (UPDLOCK, HOLDLOCK)
                        WHERE Username = @Identifier";
                using (var cmd = new SqlCommand(selectQuery, conn, trans))
                {
                    cmd.Parameters.Add("@Identifier", SqlDbType.NVarChar, 50).Value = trimmedUsername;
                    using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                    if (!await reader.ReadAsync().ConfigureAwait(false))
                    {
                        return (false, "Tên đăng nhập hoặc mật khẩu hiện tại không chính xác.");
                    }

                    userId = reader.GetInt32(0);
                    storedPassword = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                }

                if (!VerifyPassword(oldPassword, storedPassword))
                {
                    return (false, "Tên đăng nhập hoặc mật khẩu hiện tại không chính xác.");
                }

                string newHash = HashPassword(newPassword);

                const string updateQuery = @"UPDATE AppUser
                                             SET PasswordHash = @NewPassword
                                             WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(updateQuery, conn, trans))
                {
                    cmd.Parameters.Add("@NewPassword", SqlDbType.NVarChar, 255).Value = newHash;
                    cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    bool updated = await cmd.ExecuteNonQueryAsync().ConfigureAwait(false) > 0;
                    await trans.CommitAsync().ConfigureAwait(false);
                    if (updated)
                    {
                        DBAuditLog.RecordSafe(
                            AuditActionType.PasswordReset,
                            $"Đổi mật khẩu cho tài khoản '{trimmedUsername}' (UserId #{userId})",
                            targetEntity: "AppUser",
                            targetId: userId.ToString(CultureInfo.InvariantCulture),
                            severity: "Info",
                            connectionFactory: _connectionFactory);
                    }
                    return updated
                        ? (true, string.Empty)
                        : (false, "Không thể cập nhật mật khẩu.");
                }
            }
            catch when (!opened)
            {
                bool ok = ChangePasswordFallback(trimmedUsername, oldPassword, newPassword, out string fallbackError);
                return (ok, fallbackError);
            }
        }

        private static bool ValidatePasswordChangeInput(
            string username,
            string oldPassword,
            string newPassword,
            out string trimmedUsername,
            out string errorMessage)
        {
            errorMessage = string.Empty;
            trimmedUsername = username?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(trimmedUsername) ||
                string.IsNullOrEmpty(oldPassword) ||
                string.IsNullOrEmpty(newPassword))
            {
                errorMessage = "Vui lòng nhập đầy đủ tên đăng nhập, mật khẩu hiện tại và mật khẩu mới.";
                return false;
            }

            if (newPassword.Length < 6 || newPassword.Length > 100)
            {
                errorMessage = "Mật khẩu mới phải có độ dài từ 6 đến 100 ký tự.";
                return false;
            }

            if (string.Equals(oldPassword, newPassword, StringComparison.Ordinal))
            {
                errorMessage = "Mật khẩu mới phải khác mật khẩu hiện tại.";
                return false;
            }

            return true;
        }

        private static bool ChangePasswordFallback(
            string trimmedUsername,
            string oldPassword,
            string newPassword,
            out string errorMessage)
        {
            errorMessage = string.Empty;
            lock (_fallbackLock)
            {
                var user = _fallbackUsers.Find(u =>
                    u.Username.Equals(trimmedUsername, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(trimmedUsername, StringComparison.OrdinalIgnoreCase)));
                if (user == null || !VerifyPassword(oldPassword, user.PasswordHash))
                {
                    errorMessage = "Tên đăng nhập hoặc mật khẩu hiện tại không chính xác.";
                    return false;
                }

                user.PasswordHash = HashPassword(newPassword);
                return true;
            }
        }

        public bool ResetPassword(int userId, string newPassword, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (userId <= 0)
            {
                errorMessage = "Mã người dùng không hợp lệ.";
                return false;
            }

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6 || newPassword.Length > 100)
            {
                errorMessage = "Mật khẩu mới phải có độ dài từ 6 đến 100 ký tự.";
                return false;
            }

            string newHash = HashPassword(newPassword);
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string updateQuery = @"UPDATE AppUser
                                             SET PasswordHash = @NewPassword
                                             WHERE UserId = @UserId";
                using var cmd = new SqlCommand(updateQuery, conn);
                cmd.Parameters.Add("@NewPassword", SqlDbType.NVarChar, 255).Value = newHash;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                bool ok = cmd.ExecuteNonQuery() > 0;
                if (!ok) errorMessage = "Không tìm thấy người dùng để đặt lại mật khẩu.";
                return ok;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var user = _fallbackUsers.Find(u => u.UserId == userId);
                    if (user == null)
                    {
                        errorMessage = "Không tìm thấy người dùng để đặt lại mật khẩu.";
                        return false;
                    }
                    user.PasswordHash = newHash;
                    return true;
                }
            }
        }

        public async Task<(bool Success, string ErrorMessage)> ResetPasswordAsync(int userId, string newPassword)
        {
            if (userId <= 0)
            {
                return (false, "Mã người dùng không hợp lệ.");
            }

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6 || newPassword.Length > 100)
            {
                return (false, "Mật khẩu mới phải có độ dài từ 6 đến 100 ký tự.");
            }

            string newHash = HashPassword(newPassword);
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                const string updateQuery = @"UPDATE AppUser
                                             SET PasswordHash = @NewPassword
                                             WHERE UserId = @UserId";
                using var cmd = new SqlCommand(updateQuery, conn);
                cmd.Parameters.Add("@NewPassword", SqlDbType.NVarChar, 255).Value = newHash;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                bool ok = await cmd.ExecuteNonQueryAsync().ConfigureAwait(false) > 0;
                return ok ? (true, string.Empty) : (false, "Không tìm thấy người dùng để đặt lại mật khẩu.");
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var user = _fallbackUsers.Find(u => u.UserId == userId);
                    if (user == null)
                    {
                        return (false, "Không tìm thấy người dùng để đặt lại mật khẩu.");
                    }
                    user.PasswordHash = newHash;
                    return (true, string.Empty);
                }
            }
        }

        /// <summary>
        /// Kiểm tra phân quyền RBAC khi Admin/Staff cấp lại mật khẩu cho tài khoản tại quầy:
        /// - Hội viên (Member) bị cấm thực hiện.
        /// - Nhân viên (Staff) không được cấp lại mật khẩu của tài khoản Quản trị viên (Admin).
        /// </summary>
        public static bool CanResetTargetPassword(string? actorRole, string? targetRole, out string errorMessage)
        {
            errorMessage = string.Empty;
            string actor = (actorRole ?? string.Empty).Trim();
            string target = (targetRole ?? string.Empty).Trim();

            bool isAdmin = actor.Equals("Admin", StringComparison.OrdinalIgnoreCase);
            bool isStaff = actor.Equals("Staff", StringComparison.OrdinalIgnoreCase);

            if (!isAdmin && !isStaff)
            {
                errorMessage = "Chỉ Quản trị viên (Admin) hoặc Nhân viên (Staff) mới có quyền cấp lại mật khẩu tại quầy.";
                return false;
            }

            if (isStaff && target.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = "Nhân viên (Staff) không có quyền cấp lại mật khẩu cho tài khoản Quản trị viên (Admin)!";
                return false;
            }

            return true;
        }

        public bool AdminResetPassword(
            int targetUserId,
            string newPassword,
            string? actorRole,
            string? actorUsername,
            int? actorUserId,
            out string errorMessage)
        {
            errorMessage = string.Empty;
            if (targetUserId <= 0)
            {
                errorMessage = "Mã tài khoản cần cấp lại mật khẩu không hợp lệ.";
                return false;
            }

            AppUser? target = GetById(targetUserId);
            if (target == null)
            {
                errorMessage = "Không tìm thấy tài khoản cần cấp lại mật khẩu.";
                return false;
            }

            if (!CanResetTargetPassword(actorRole, target.Role, out errorMessage))
                return false;

            if (!ResetPassword(targetUserId, newPassword, out errorMessage))
                return false;

            DBAuditLog.RecordSafe(
                AuditActionType.PasswordReset,
                $"Cấp lại mật khẩu tại quầy cho tài khoản '{target.Username}' ({target.FullName} — vai trò {target.Role})",
                targetEntity: "AppUser",
                targetId: target.UserId.ToString(CultureInfo.InvariantCulture),
                severity: "Critical",
                actorUserId: actorUserId,
                actorUsername: actorUsername,
                actorRole: actorRole,
                connectionFactory: _connectionFactory);
            return true;
        }

        public async Task<(bool Success, string ErrorMessage)> AdminResetPasswordAsync(
            int targetUserId,
            string newPassword,
            string? actorRole,
            string? actorUsername,
            int? actorUserId)
        {
            if (targetUserId <= 0)
                return (false, "Mã tài khoản cần cấp lại mật khẩu không hợp lệ.");

            AppUser? target = await GetByIdAsync(targetUserId).ConfigureAwait(false);
            if (target == null)
                return (false, "Không tìm thấy tài khoản cần cấp lại mật khẩu.");

            if (!CanResetTargetPassword(actorRole, target.Role, out string rbacError))
                return (false, rbacError);

            var (ok, err) = await ResetPasswordAsync(targetUserId, newPassword).ConfigureAwait(false);
            if (!ok)
                return (false, err);

            DBAuditLog.RecordSafe(
                AuditActionType.PasswordReset,
                $"Cấp lại mật khẩu tại quầy cho tài khoản '{target.Username}' ({target.FullName} — vai trò {target.Role})",
                targetEntity: "AppUser",
                targetId: target.UserId.ToString(CultureInfo.InvariantCulture),
                severity: "Critical",
                actorUserId: actorUserId,
                actorUsername: actorUsername,
                actorRole: actorRole,
                connectionFactory: _connectionFactory);
            return (true, string.Empty);
        }

        // ==========================================
        // LOGIC 2: INSTANT LINQ SEARCH & FILTERING
        // ==========================================

        public static List<AppUser> SearchUsers(
            IEnumerable<AppUser> users,
            string? keyword,
            string? roleFilter = null,
            string? tierFilter = null)
        {
            ArgumentNullException.ThrowIfNull(users);

            string trimmedKeyword = keyword?.Trim() ?? string.Empty;
            IEnumerable<AppUser> query = users;

            if (!string.IsNullOrEmpty(trimmedKeyword))
            {
                query = query.Where(u =>
                    u.Username.Contains(trimmedKeyword, StringComparison.OrdinalIgnoreCase) ||
                    u.FullName.Contains(trimmedKeyword, StringComparison.OrdinalIgnoreCase) ||
                    u.Role.Contains(trimmedKeyword, StringComparison.OrdinalIgnoreCase) ||
                    u.MemberTier.Contains(trimmedKeyword, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Contains(trimmedKeyword, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(u.CitizenId) && u.CitizenId.Contains(trimmedKeyword, StringComparison.OrdinalIgnoreCase)));
            }

            if (!string.IsNullOrWhiteSpace(roleFilter) &&
                !string.Equals(roleFilter, "Tất cả", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(u => string.Equals(u.Role, roleFilter.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(tierFilter) &&
                !string.Equals(tierFilter, "Tất cả hạng", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(tierFilter, "Tất cả", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(u => string.Equals(u.MemberTier, tierFilter.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            return query.OrderBy(u => u.UserId).ToList();
        }

        public List<AppUser> SearchUsers(string? keyword, string? roleFilter = null, string? tierFilter = null)
        {
            string trimmedKeyword = keyword?.Trim() ?? string.Empty;
            string? normalizedRole = !string.IsNullOrWhiteSpace(roleFilter) && !string.Equals(roleFilter, "Tất cả", StringComparison.OrdinalIgnoreCase)
                ? roleFilter.Trim()
                : null;
            string? normalizedTier = !string.IsNullOrWhiteSpace(tierFilter) && !string.Equals(tierFilter, "Tất cả hạng", StringComparison.OrdinalIgnoreCase) && !string.Equals(tierFilter, "Tất cả", StringComparison.OrdinalIgnoreCase)
                ? tierFilter.Trim()
                : null;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;

                bool hasIsActive = HasIsActiveColumn(conn);
                bool hasCitizenId = HasCitizenIdColumn(conn);
                bool hasPhoneNumber = HasPhoneNumberColumn(conn);
                bool hasLoyaltyPoints = HasLoyaltyPointsColumn(conn);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, hasPhoneNumber, hasLoyaltyPoints);

                var whereClauses = new List<string>();
                using var cmd = new SqlCommand();
                cmd.Connection = conn;

                if (!string.IsNullOrEmpty(trimmedKeyword))
                {
                    var keywordClauses = new List<string>
                    {
                        "Username LIKE @Keyword",
                        "FullName LIKE @Keyword",
                        "Role LIKE @Keyword",
                        "MemberTier LIKE @Keyword"
                    };
                    if (hasPhoneNumber) keywordClauses.Add("PhoneNumber LIKE @Keyword");
                    if (hasCitizenId) keywordClauses.Add("CitizenId LIKE @Keyword");

                    whereClauses.Add($"({string.Join(" OR ", keywordClauses)})");
                    cmd.Parameters.Add("@Keyword", SqlDbType.NVarChar, 100).Value = $"%{trimmedKeyword}%";
                }

                if (!string.IsNullOrEmpty(normalizedRole))
                {
                    whereClauses.Add("Role = @RoleFilter");
                    cmd.Parameters.Add("@RoleFilter", SqlDbType.NVarChar, 20).Value = normalizedRole;
                }

                if (!string.IsNullOrEmpty(normalizedTier))
                {
                    whereClauses.Add("MemberTier = @TierFilter");
                    cmd.Parameters.Add("@TierFilter", SqlDbType.NVarChar, 20).Value = normalizedTier;
                }

                string whereSql = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : string.Empty;
                cmd.CommandText = $@"SELECT {cols}
                                    FROM AppUser
                                    {whereSql}
                                    ORDER BY UserId";

                var list = new List<AppUser>();
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(MapUser(reader));
                }
                return list;
            }
            catch when (!opened)
            {
                return SearchUsers(CloneFallbackUsers(), keyword, roleFilter, tierFilter);
            }
        }

        public async Task<List<AppUser>> SearchUsersAsync(string? keyword, string? roleFilter = null, string? tierFilter = null)
        {
            string trimmedKeyword = keyword?.Trim() ?? string.Empty;
            string? normalizedRole = !string.IsNullOrWhiteSpace(roleFilter) && !string.Equals(roleFilter, "Tất cả", StringComparison.OrdinalIgnoreCase)
                ? roleFilter.Trim()
                : null;
            string? normalizedTier = !string.IsNullOrWhiteSpace(tierFilter) && !string.Equals(tierFilter, "Tất cả hạng", StringComparison.OrdinalIgnoreCase) && !string.Equals(tierFilter, "Tất cả", StringComparison.OrdinalIgnoreCase)
                ? tierFilter.Trim()
                : null;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;

                bool hasIsActive = await HasIsActiveColumnAsync(conn).ConfigureAwait(false);
                bool hasCitizenId = await HasCitizenIdColumnAsync(conn).ConfigureAwait(false);
                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false);
                bool hasLoyaltyPoints = await HasLoyaltyPointsColumnAsync(conn).ConfigureAwait(false);
                string cols = GetUserSelectColumns(hasIsActive, hasCitizenId, hasPhoneNumber, hasLoyaltyPoints);

                var whereClauses = new List<string>();
                using var cmd = new SqlCommand();
                cmd.Connection = conn;

                if (!string.IsNullOrEmpty(trimmedKeyword))
                {
                    var keywordClauses = new List<string>
                    {
                        "Username LIKE @Keyword",
                        "FullName LIKE @Keyword",
                        "Role LIKE @Keyword",
                        "MemberTier LIKE @Keyword"
                    };
                    if (hasPhoneNumber) keywordClauses.Add("PhoneNumber LIKE @Keyword");
                    if (hasCitizenId) keywordClauses.Add("CitizenId LIKE @Keyword");

                    whereClauses.Add($"({string.Join(" OR ", keywordClauses)})");
                    cmd.Parameters.Add("@Keyword", SqlDbType.NVarChar, 100).Value = $"%{trimmedKeyword}%";
                }

                if (!string.IsNullOrEmpty(normalizedRole))
                {
                    whereClauses.Add("Role = @RoleFilter");
                    cmd.Parameters.Add("@RoleFilter", SqlDbType.NVarChar, 20).Value = normalizedRole;
                }

                if (!string.IsNullOrEmpty(normalizedTier))
                {
                    whereClauses.Add("MemberTier = @TierFilter");
                    cmd.Parameters.Add("@TierFilter", SqlDbType.NVarChar, 20).Value = normalizedTier;
                }

                string whereSql = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : string.Empty;
                cmd.CommandText = $@"SELECT {cols}
                                    FROM AppUser
                                    {whereSql}
                                    ORDER BY UserId";

                var list = new List<AppUser>();
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    list.Add(MapUser(reader));
                }
                return list;
            }
            catch when (!opened)
            {
                return SearchUsers(CloneFallbackUsers(), keyword, roleFilter, tierFilter);
            }
        }

        // ==========================================
        // LOGIC 3: REGISTRATION VALIDATION & CREATION
        // ==========================================

        public static bool ValidateMemberInput(
            string? username,
            string? fullName,
            string? password,
            decimal initialBalance,
            string? role,
            out string errorMessage) =>
            ValidateMemberInput(username, fullName, password, initialBalance, role, citizenId: null, phoneNumber: null, out errorMessage, requireCitizenId: false, requirePhoneNumber: false);

        public static bool ValidateMemberInput(
            string? username,
            string? fullName,
            string? password,
            decimal initialBalance,
            string? role,
            string? citizenId,
            out string errorMessage,
            bool requireCitizenId = true) =>
            ValidateMemberInput(username, fullName, password, initialBalance, role, citizenId, phoneNumber: null, out errorMessage, requireCitizenId, requirePhoneNumber: false);

        public static bool ValidateMemberInput(
            string? username,
            string? fullName,
            string? password,
            decimal initialBalance,
            string? role,
            string? citizenId,
            string? phoneNumber,
            out string errorMessage,
            bool requireCitizenId = true,
            bool requirePhoneNumber = false)
        {
            errorMessage = string.Empty;

            string trimmedUsername = username?.Trim() ?? string.Empty;
            string trimmedFullName = fullName?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(trimmedUsername))
            {
                errorMessage = "Tên đăng nhập không được để trống.";
                return false;
            }

            if (trimmedUsername.Any(char.IsWhiteSpace))
            {
                errorMessage = "Tên đăng nhập không được chứa khoảng trắng.";
                return false;
            }

            if (trimmedUsername.Length > 50)
            {
                errorMessage = "Tên đăng nhập không được vượt quá 50 ký tự.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(trimmedFullName))
            {
                errorMessage = "Họ và tên không được để trống.";
                return false;
            }

            if (trimmedFullName.Length > 100)
            {
                errorMessage = "Họ và tên không được vượt quá 100 ký tự.";
                return false;
            }

            if (string.IsNullOrEmpty(password) || password.Length < 6)
            {
                errorMessage = "Mật khẩu phải có ít nhất 6 ký tự.";
                return false;
            }

            if (password.Length > 100)
            {
                errorMessage = "Mật khẩu không được vượt quá 100 ký tự.";
                return false;
            }

            string normalizedRole = NormalizeRole(role);
            if (string.IsNullOrEmpty(normalizedRole))
            {
                errorMessage = "Vai trò tài khoản phải là Member, Staff hoặc Admin.";
                return false;
            }

            if (requireCitizenId)
            {
                if (string.IsNullOrWhiteSpace(citizenId))
                {
                    errorMessage = "Số CCCD/CMND không được để trống theo quy định Nghị định 72/2013/NĐ-CP.";
                    return false;
                }

                if (!IsValidCitizenId(citizenId))
                {
                    errorMessage = "Số CCCD/CMND không đúng định dạng (phải gồm 12 số CCCD hoặc 9 số CMND cũ).";
                    return false;
                }
            }
            else if (!string.IsNullOrWhiteSpace(citizenId) && !IsValidCitizenId(citizenId))
            {
                errorMessage = "Số CCCD/CMND không đúng định dạng (phải gồm 12 số CCCD hoặc 9 số CMND cũ).";
                return false;
            }

            if (requirePhoneNumber)
            {
                if (string.IsNullOrWhiteSpace(phoneNumber))
                {
                    errorMessage = "Số điện thoại không được để trống.";
                    return false;
                }

                if (!IsValidPhoneNumber(phoneNumber))
                {
                    errorMessage = "Số điện thoại không đúng định dạng (phải gồm 10 số, bắt đầu bằng 03, 05, 07, 08, 09).";
                    return false;
                }
            }
            else if (!string.IsNullOrWhiteSpace(phoneNumber) && !IsValidPhoneNumber(phoneNumber))
            {
                errorMessage = "Số điện thoại không đúng định dạng (phải gồm 10 số, bắt đầu bằng 03, 05, 07, 08, 09).";
                return false;
            }

            if (initialBalance < 0)
            {
                errorMessage = "Số dư ban đầu không được âm.";
                return false;
            }

            if (string.Equals(normalizedRole, "Member", StringComparison.OrdinalIgnoreCase) &&
                initialBalance < MinimumMemberInitialBalance)
            {
                errorMessage = "Số dư ban đầu của hội viên phải từ 10.000 VNĐ trở lên.";
                return false;
            }

            if (initialBalance > MaximumTopUpAmount)
            {
                errorMessage = "Số dư ban đầu không được vượt quá 50.000.000 VNĐ.";
                return false;
            }

            if (decimal.Round(initialBalance, 2) != initialBalance)
            {
                errorMessage = "Số dư chỉ được có tối đa 2 chữ số thập phân.";
                return false;
            }

            return true;
        }

        public bool IsUsernameExists(string username, int? excludeUserId = null)
        {
            if (string.IsNullOrWhiteSpace(username))
                return false;

            string trimmedUsername = username.Trim();
            bool opened = false;

            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                string sql = excludeUserId.HasValue
                    ? "SELECT COUNT(1) FROM AppUser WHERE Username = @Username AND UserId <> @ExcludeUserId"
                    : "SELECT COUNT(1) FROM AppUser WHERE Username = @Username";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = trimmedUsername;
                if (excludeUserId.HasValue)
                    cmd.Parameters.Add("@ExcludeUserId", SqlDbType.Int).Value = excludeUserId.Value;

                object? result = cmd.ExecuteScalar();
                return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    return _fallbackUsers.Any(u =>
                        u.Username.Equals(trimmedUsername, StringComparison.OrdinalIgnoreCase) &&
                        (!excludeUserId.HasValue || u.UserId != excludeUserId.Value));
                }
            }
        }

        /// <summary>
        /// Đặt lại mật khẩu (đã băm PBKDF2) cho hội viên sau khi xác thực OTP.
        /// Trả về false nếu userId không hợp lệ, mật khẩu dưới 6 ký tự hoặc không tìm thấy tài khoản.
        /// </summary>
        public bool UpdatePassword(int userId, string newPassword)
        {
            if (userId <= 0 || string.IsNullOrWhiteSpace(newPassword) || newPassword.Trim().Length < 6)
                return false;

            string newHash = HashPassword(newPassword.Trim());
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                const string sql = "UPDATE dbo.AppUser SET PasswordHash = @Hash WHERE UserId = @UserId";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Hash", SqlDbType.NVarChar, 255).Value = newHash;
                cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                return cmd.ExecuteNonQuery() > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackLock)
                {
                    var user = _fallbackUsers.Find(u => u.UserId == userId);
                    if (user == null)
                        return false;
                    user.PasswordHash = newHash;
                    return true;
                }
            }
        }

        public bool ValidateNewMember(
            string username,
            string fullName,
            string password,
            decimal initialBalance,
            out string errorMessage,
            string role = "Member",
            string? citizenId = null,
            bool requireCitizenId = false,
            string? phoneNumber = null,
            bool requirePhoneNumber = false)
        {
            if (!ValidateMemberInput(username, fullName, password, initialBalance, role, citizenId, phoneNumber, out errorMessage, requireCitizenId, requirePhoneNumber))
                return false;

            if (IsUsernameExists(username.Trim()))
            {
                errorMessage = "Tên đăng nhập đã tồn tại trong hệ thống.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(citizenId) && IsCitizenIdExists(citizenId.Trim()))
            {
                errorMessage = "Số CCCD/CMND đã tồn tại trong hệ thống.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(phoneNumber) && IsPhoneNumberExists(phoneNumber.Trim()))
            {
                errorMessage = "Số điện thoại đã tồn tại trong hệ thống.";
                return false;
            }

            return true;
        }

        public bool CreateMember(
            string username,
            string fullName,
            string password,
            decimal initialBalance,
            out string errorMessage,
            string role = "Member",
            string? requestedTier = null,
            string? citizenId = null,
            string? phoneNumber = null)
        {
            if (!ValidateMemberInput(username, fullName, password, initialBalance, role, citizenId, phoneNumber, out errorMessage, requireCitizenId: false))
                return false;

            if (!TryNormalizeTier(requestedTier, out string normalizedTier))
            {
                errorMessage = "Hạng thẻ không hợp lệ (Standard, Silver, Gold).";
                return false;
            }

            var user = new AppUser
            {
                Username = username.Trim(),
                FullName = fullName.Trim(),
                CitizenId = string.IsNullOrWhiteSpace(citizenId) ? null : citizenId.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
                Role = NormalizeRole(role),
                MemberTier = normalizedTier,
                Balance = initialBalance
            };

            return CreateMember(user, password, out errorMessage);
        }

        public bool CreateMember(AppUser entity, string rawPassword, out string errorMessage)
        {
            ArgumentNullException.ThrowIfNull(entity);

            if (!TryPrepareNewMember(entity, rawPassword, out string trimmedUsername, out string trimmedFullName,
                out string normalizedRole, out string resolvedTier, out string passwordHash, out errorMessage))
            {
                return false;
            }

            string? cleanPhone = string.IsNullOrWhiteSpace(entity.PhoneNumber) ? null : entity.PhoneNumber.Trim();
            if (cleanPhone != null)
            {
                if (!IsValidPhoneNumber(cleanPhone))
                {
                    errorMessage = "Số điện thoại không đúng định dạng (phải gồm 10 số, bắt đầu bằng 03, 05, 07, 08, 09).";
                    return false;
                }

                if (IsPhoneNumberExists(cleanPhone))
                {
                    errorMessage = "Số điện thoại đã tồn tại trong hệ thống.";
                    return false;
                }
            }

            string? cleanCccd = string.IsNullOrWhiteSpace(entity.CitizenId) ? null : entity.CitizenId.Trim();
            if (cleanCccd != null)
            {
                if (!IsValidCitizenId(cleanCccd))
                {
                    errorMessage = "Số CCCD/CMND không đúng định dạng (phải gồm 12 số CCCD hoặc 9 số CMND cũ).";
                    return false;
                }

                if (IsCitizenIdExists(cleanCccd))
                {
                    errorMessage = "Số CCCD/CMND đã tồn tại trong hệ thống.";
                    return false;
                }
            }

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;

                if (IsUsernameExistsOnConnection(conn, trimmedUsername))
                {
                    errorMessage = "Tên đăng nhập đã tồn tại trong hệ thống.";
                    return false;
                }

                bool hasIsActive = HasIsActiveColumn(conn);
                bool hasPhoneNumber = HasPhoneNumberColumn(conn);
                bool hasCitizenId = HasCitizenIdColumn(conn);

                string colList = "Username, PasswordHash, FullName, Role, Balance, MemberTier, CreatedAt";
                string valList = "@Username, @PasswordHash, @FullName, @Role, @Balance, @MemberTier, GETDATE()";
                if (hasIsActive)
                {
                    colList += ", IsActive";
                    valList += ", @IsActive";
                }
                if (hasPhoneNumber)
                {
                    colList += ", PhoneNumber";
                    valList += ", @PhoneNumber";
                }
                if (hasCitizenId)
                {
                    colList += ", CitizenId";
                    valList += ", @CitizenId";
                }

                string sql = $@"INSERT INTO AppUser ({colList})
                                OUTPUT INSERTED.UserId, INSERTED.CreatedAt
                                VALUES ({valList})";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = trimmedUsername;
                cmd.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 255).Value = passwordHash;
                cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = trimmedFullName;
                cmd.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = normalizedRole;
                cmd.Parameters.Add(CreateDecimalParameter("@Balance", entity.Balance));
                cmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = resolvedTier;
                if (hasIsActive)
                    cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = entity.IsActive;
                if (hasPhoneNumber)
                    cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = (object?)cleanPhone ?? DBNull.Value;
                if (hasCitizenId)
                    cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = (object?)cleanCccd ?? DBNull.Value;

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    entity.UserId = reader.GetInt32(0);
                    entity.CreatedAt = reader.IsDBNull(1) ? DateTime.Now : reader.GetDateTime(1);
                    entity.Username = trimmedUsername;
                    entity.FullName = trimmedFullName;
                    entity.Role = normalizedRole;
                    entity.MemberTier = resolvedTier;
                    entity.PasswordHash = passwordHash;
                    entity.PhoneNumber = cleanPhone;
                    entity.CitizenId = cleanCccd;
                    return true;
                }

                errorMessage = "Không thể tạo tài khoản hội viên.";
                return false;
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                if (ex.Message.Contains("PhoneNumber", StringComparison.OrdinalIgnoreCase))
                    errorMessage = "Số điện thoại đã tồn tại trong hệ thống.";
                else if (ex.Message.Contains("CitizenId", StringComparison.OrdinalIgnoreCase))
                    errorMessage = "Số CCCD/CMND đã tồn tại trong hệ thống.";
                else
                    errorMessage = "Tên đăng nhập đã tồn tại trong hệ thống.";
                return false;
            }
            catch when (!opened)
            {
                return CreateMemberFallback(entity, trimmedUsername, trimmedFullName, normalizedRole, resolvedTier, passwordHash, cleanCccd, cleanPhone, out errorMessage);
            }
        }

        public async Task<(bool Success, string ErrorMessage)> CreateMemberAsync(
            AppUser entity,
            string rawPassword)
        {
            ArgumentNullException.ThrowIfNull(entity);

            if (!TryPrepareNewMember(entity, rawPassword, out string trimmedUsername, out string trimmedFullName,
                out string normalizedRole, out string resolvedTier, out string passwordHash, out string errorMessage))
            {
                return (false, errorMessage);
            }

            string? cleanPhone = string.IsNullOrWhiteSpace(entity.PhoneNumber) ? null : entity.PhoneNumber.Trim();
            if (cleanPhone != null)
            {
                if (!IsValidPhoneNumber(cleanPhone))
                {
                    return (false, "Số điện thoại không đúng định dạng (phải gồm 10 số, bắt đầu bằng 03, 05, 07, 08, 09).");
                }

                if (await IsPhoneNumberExistsAsync(cleanPhone).ConfigureAwait(false))
                {
                    return (false, "Số điện thoại đã tồn tại trong hệ thống.");
                }
            }

            string? cleanCccd = string.IsNullOrWhiteSpace(entity.CitizenId) ? null : entity.CitizenId.Trim();
            if (cleanCccd != null)
            {
                if (!IsValidCitizenId(cleanCccd))
                {
                    return (false, "Số CCCD/CMND không đúng định dạng (phải gồm 12 số CCCD hoặc 9 số CMND cũ).");
                }

                if (await IsCitizenIdExistsAsync(cleanCccd).ConfigureAwait(false))
                {
                    return (false, "Số CCCD/CMND đã tồn tại trong hệ thống.");
                }
            }

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;

                if (await IsUsernameExistsOnConnectionAsync(conn, trimmedUsername).ConfigureAwait(false))
                {
                    return (false, "Tên đăng nhập đã tồn tại trong hệ thống.");
                }

                bool hasIsActive = await HasIsActiveColumnAsync(conn).ConfigureAwait(false);
                bool hasPhoneNumber = await HasPhoneNumberColumnAsync(conn).ConfigureAwait(false);
                bool hasCitizenId = await HasCitizenIdColumnAsync(conn).ConfigureAwait(false);

                string colList = "Username, PasswordHash, FullName, Role, Balance, MemberTier, CreatedAt";
                string valList = "@Username, @PasswordHash, @FullName, @Role, @Balance, @MemberTier, GETDATE()";
                if (hasIsActive)
                {
                    colList += ", IsActive";
                    valList += ", @IsActive";
                }
                if (hasPhoneNumber)
                {
                    colList += ", PhoneNumber";
                    valList += ", @PhoneNumber";
                }
                if (hasCitizenId)
                {
                    colList += ", CitizenId";
                    valList += ", @CitizenId";
                }

                string sql = $@"INSERT INTO AppUser ({colList})
                                OUTPUT INSERTED.UserId, INSERTED.CreatedAt
                                VALUES ({valList})";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = trimmedUsername;
                cmd.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 255).Value = passwordHash;
                cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = trimmedFullName;
                cmd.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = normalizedRole;
                cmd.Parameters.Add(CreateDecimalParameter("@Balance", entity.Balance));
                cmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = resolvedTier;
                if (hasIsActive)
                    cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = entity.IsActive;
                if (hasPhoneNumber)
                    cmd.Parameters.Add("@PhoneNumber", SqlDbType.VarChar, 15).Value = (object?)cleanPhone ?? DBNull.Value;
                if (hasCitizenId)
                    cmd.Parameters.Add("@CitizenId", SqlDbType.VarChar, 12).Value = (object?)cleanCccd ?? DBNull.Value;

                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                if (await reader.ReadAsync().ConfigureAwait(false))
                {
                    entity.UserId = reader.GetInt32(0);
                    entity.CreatedAt = reader.IsDBNull(1) ? DateTime.Now : reader.GetDateTime(1);
                    entity.Username = trimmedUsername;
                    entity.FullName = trimmedFullName;
                    entity.Role = normalizedRole;
                    entity.MemberTier = resolvedTier;
                    entity.PasswordHash = passwordHash;
                    entity.PhoneNumber = cleanPhone;
                    entity.CitizenId = cleanCccd;
                    return (true, string.Empty);
                }

                return (false, "Không thể tạo tài khoản hội viên.");
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                if (ex.Message.Contains("PhoneNumber", StringComparison.OrdinalIgnoreCase))
                    return (false, "Số điện thoại đã tồn tại trong hệ thống.");
                if (ex.Message.Contains("CitizenId", StringComparison.OrdinalIgnoreCase))
                    return (false, "Số CCCD/CMND đã tồn tại trong hệ thống.");
                return (false, "Tên đăng nhập đã tồn tại trong hệ thống.");
            }
            catch when (!opened)
            {
                bool ok = CreateMemberFallback(entity, trimmedUsername, trimmedFullName, normalizedRole, resolvedTier, passwordHash, cleanCccd, cleanPhone, out string err);
                return (ok, err);
            }
        }

        public bool RegisterUser(AppUser entity, string rawPassword, out string errorMessage)
        {
            ArgumentNullException.ThrowIfNull(entity);
            if (string.IsNullOrWhiteSpace(entity.CitizenId))
            {
                errorMessage = "Số CCCD/CMND không được để trống theo quy định Nghị định 72/2013/NĐ-CP.";
                return false;
            }
            return CreateMember(entity, rawPassword, out errorMessage);
        }

        public async Task<(bool Success, string ErrorMessage)> RegisterUserAsync(AppUser entity, string rawPassword)
        {
            ArgumentNullException.ThrowIfNull(entity);
            if (string.IsNullOrWhiteSpace(entity.CitizenId))
            {
                return (false, "Số CCCD/CMND không được để trống theo quy định Nghị định 72/2013/NĐ-CP.");
            }
            return await CreateMemberAsync(entity, rawPassword).ConfigureAwait(false);
        }

        public bool CreateUser(AppUser entity, string rawPassword, out string errorMessage) =>
            RegisterUser(entity, rawPassword, out errorMessage);

        public Task<(bool Success, string ErrorMessage)> CreateUserAsync(AppUser entity, string rawPassword) =>
            RegisterUserAsync(entity, rawPassword);

        private static bool TryPrepareNewMember(
            AppUser entity,
            string rawPassword,
            out string trimmedUsername,
            out string trimmedFullName,
            out string normalizedRole,
            out string resolvedTier,
            out string passwordHash,
            out string errorMessage)
        {
            trimmedUsername = string.Empty;
            trimmedFullName = string.Empty;
            normalizedRole = string.Empty;
            resolvedTier = string.Empty;
            passwordHash = string.Empty;

            if (!ValidateMemberInput(entity.Username, entity.FullName, rawPassword, entity.Balance, entity.Role, entity.CitizenId, entity.PhoneNumber, out errorMessage, requireCitizenId: false))
                return false;

            if (!TryNormalizeTier(entity.MemberTier, out string normalizedTier))
            {
                errorMessage = "Hạng thẻ không hợp lệ (Standard, Silver, Gold).";
                return false;
            }

            trimmedUsername = entity.Username.Trim();
            trimmedFullName = entity.FullName.Trim();
            normalizedRole = NormalizeRole(entity.Role);
            resolvedTier = AppUser.ResolveUpgradedTier(normalizedTier, entity.Balance);
            passwordHash = HashPassword(rawPassword);
            return true;
        }

        private static bool IsUsernameExistsOnConnection(SqlConnection conn, string trimmedUsername)
        {
            const string sql = "SELECT COUNT(1) FROM AppUser WHERE Username = @Username";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = trimmedUsername;
            object? result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
        }

        private static async Task<bool> IsUsernameExistsOnConnectionAsync(SqlConnection conn, string trimmedUsername)
        {
            const string sql = "SELECT COUNT(1) FROM AppUser WHERE Username = @Username";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = trimmedUsername;
            object? result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return result != null && result != DBNull.Value && Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
        }

        private static bool CreateMemberFallback(
            AppUser entity,
            string trimmedUsername,
            string trimmedFullName,
            string normalizedRole,
            string resolvedTier,
            string passwordHash,
            string? cleanCccd,
            string? cleanPhone,
            out string errorMessage)
        {
            errorMessage = string.Empty;
            lock (_fallbackLock)
            {
                if (_fallbackUsers.Any(u => u.Username.Equals(trimmedUsername, StringComparison.OrdinalIgnoreCase)))
                {
                    errorMessage = "Tên đăng nhập đã tồn tại trong hệ thống.";
                    return false;
                }

                if (cleanPhone != null && _fallbackUsers.Any(u => !string.IsNullOrEmpty(u.PhoneNumber) && u.PhoneNumber.Equals(cleanPhone, StringComparison.OrdinalIgnoreCase)))
                {
                    errorMessage = "Số điện thoại đã tồn tại trong hệ thống.";
                    return false;
                }

                if (cleanCccd != null && _fallbackUsers.Any(u => !string.IsNullOrEmpty(u.CitizenId) && u.CitizenId.Equals(cleanCccd, StringComparison.OrdinalIgnoreCase)))
                {
                    errorMessage = "Số CCCD/CMND đã tồn tại trong hệ thống.";
                    return false;
                }

                entity.UserId = _fallbackUsers.Count > 0 ? _fallbackUsers.Max(u => u.UserId) + 1 : 1;
                entity.CreatedAt = DateTime.Now;
                entity.Username = trimmedUsername;
                entity.FullName = trimmedFullName;
                entity.Role = normalizedRole;
                entity.MemberTier = resolvedTier;
                entity.PasswordHash = passwordHash;
                entity.PhoneNumber = cleanPhone;
                entity.CitizenId = cleanCccd;
                _fallbackUsers.Add(CloneUser(entity));
                return true;
            }
        }

        // ==========================================
        // WALLET TOP-UP & SAFE DEDUCTION
        // ==========================================

        public bool TopUpBalance(int userId, decimal amount, string? paymentMethod = "Tiền mặt tại quầy")
        {
            if (amount <= 0 || amount > MaximumTopUpAmount || decimal.Round(amount, 2) != amount)
                return false;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();

                decimal balanceBefore;
                string currentTier;
                string selectSql = BuildTopUpSelectSql(HasIsActiveColumn(conn, trans));
                using (var selectCmd = new SqlCommand(selectSql, conn, trans))
                {
                    selectCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    using var reader = selectCmd.ExecuteReader();
                    if (!reader.Read())
                        return false;

                    balanceBefore = reader.IsDBNull(0) ? 0m : reader.GetDecimal(0);
                    currentTier = reader.IsDBNull(1) ? "Standard" : reader.GetString(1);
                }

                decimal balanceAfter = balanceBefore + amount;
                string nextTier = AppUser.ResolveUpgradedTier(currentTier, balanceAfter);
                bool hasLoyalty = HasLoyaltyPointsColumn(conn, trans);
                int earnedPoints = IsPromoBonusTransaction(paymentMethod) ? 0 : LoyaltyReward.CalculatePoints(amount, nextTier);

                string updateSql = hasLoyalty
                    ? @"UPDATE dbo.AppUser
                        SET Balance = @BalanceAfter, MemberTier = @MemberTier, LoyaltyPoints = LoyaltyPoints + @EarnedPoints
                        WHERE UserId = @UserId"
                    : @"UPDATE dbo.AppUser
                        SET Balance = @BalanceAfter, MemberTier = @MemberTier
                        WHERE UserId = @UserId";
                using (var updateCmd = new SqlCommand(updateSql, conn, trans))
                {
                    updateCmd.Parameters.Add(CreateDecimalParameter("@BalanceAfter", balanceAfter));
                    updateCmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = nextTier;
                    if (hasLoyalty)
                        updateCmd.Parameters.Add("@EarnedPoints", SqlDbType.Int).Value = earnedPoints;
                    updateCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    if (updateCmd.ExecuteNonQuery() <= 0)
                        return false;
                }

                string safeMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Tiền mặt tại quầy" : paymentMethod.Trim();
                InsertWalletTransactionIfTableExists(
                    conn,
                    trans,
                    userId,
                    sessionId: null,
                    transactionType: "TopUp",
                    amount: amount,
                    balanceBefore: balanceBefore,
                    balanceAfter: balanceAfter,
                    paymentMethod: safeMethod,
                    description: $"Nạp tiền vào ví (+{amount:N0} VNĐ)",
                    createdByUserId: CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null);

                trans.Commit();
                DBAuditLog.RecordSafe(
                    AuditActionType.WalletTopUp,
                    $"Nạp ví UserId #{userId}: +{amount:N0}đ ({safeMethod}) | Tích +{earnedPoints} điểm | Số dư sau: {balanceAfter:N0}đ",
                    targetEntity: "AppUser",
                    targetId: userId.ToString(CultureInfo.InvariantCulture),
                    severity: "Info",
                    connectionFactory: _connectionFactory);
                return true;
            }
            catch when (!opened)
            {
                bool ok = TopUpFallback(userId, amount, paymentMethod);
                if (ok)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.WalletTopUp,
                        $"Nạp ví UserId #{userId} [Offline]: +{amount:N0}đ ({paymentMethod ?? "Tiền mặt tại quầy"})",
                        targetEntity: "AppUser",
                        targetId: userId.ToString(CultureInfo.InvariantCulture),
                        severity: "Info",
                        connectionFactory: _connectionFactory);
                }
                return ok;
            }
        }

        public async Task<bool> TopUpBalanceAsync(int userId, decimal amount, string? paymentMethod = "Tiền mặt tại quầy")
        {
            if (amount <= 0 || amount > MaximumTopUpAmount || decimal.Round(amount, 2) != amount)
                return false;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                using var trans = conn.BeginTransaction();

                decimal balanceBefore;
                string currentTier;
                string selectSql = BuildTopUpSelectSql(await HasIsActiveColumnAsync(conn, trans).ConfigureAwait(false));
                using (var selectCmd = new SqlCommand(selectSql, conn, trans))
                {
                    selectCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    using var reader = await selectCmd.ExecuteReaderAsync().ConfigureAwait(false);
                    if (!await reader.ReadAsync().ConfigureAwait(false))
                        return false;

                    balanceBefore = reader.IsDBNull(0) ? 0m : reader.GetDecimal(0);
                    currentTier = reader.IsDBNull(1) ? "Standard" : reader.GetString(1);
                }

                decimal balanceAfter = balanceBefore + amount;
                string nextTier = AppUser.ResolveUpgradedTier(currentTier, balanceAfter);
                bool hasLoyalty = await HasLoyaltyPointsColumnAsync(conn, trans).ConfigureAwait(false);
                int earnedPoints = IsPromoBonusTransaction(paymentMethod) ? 0 : LoyaltyReward.CalculatePoints(amount, nextTier);

                string updateSql = hasLoyalty
                    ? @"UPDATE dbo.AppUser
                        SET Balance = @BalanceAfter, MemberTier = @MemberTier, LoyaltyPoints = LoyaltyPoints + @EarnedPoints
                        WHERE UserId = @UserId"
                    : @"UPDATE dbo.AppUser
                        SET Balance = @BalanceAfter, MemberTier = @MemberTier
                        WHERE UserId = @UserId";
                using (var updateCmd = new SqlCommand(updateSql, conn, trans))
                {
                    updateCmd.Parameters.Add(CreateDecimalParameter("@BalanceAfter", balanceAfter));
                    updateCmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = nextTier;
                    if (hasLoyalty)
                        updateCmd.Parameters.Add("@EarnedPoints", SqlDbType.Int).Value = earnedPoints;
                    updateCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    if (await updateCmd.ExecuteNonQueryAsync().ConfigureAwait(false) <= 0)
                        return false;
                }

                string safeMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Tiền mặt tại quầy" : paymentMethod.Trim();
                await InsertWalletTransactionIfTableExistsAsync(
                    conn,
                    trans,
                    userId,
                    sessionId: null,
                    transactionType: "TopUp",
                    amount: amount,
                    balanceBefore: balanceBefore,
                    balanceAfter: balanceAfter,
                    paymentMethod: safeMethod,
                    description: $"Nạp tiền vào ví (+{amount:N0} VNĐ)",
                    createdByUserId: CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null).ConfigureAwait(false);

                await trans.CommitAsync().ConfigureAwait(false);
                DBAuditLog.RecordSafe(
                    AuditActionType.WalletTopUp,
                    $"Nạp ví UserId #{userId}: +{amount:N0}đ ({safeMethod}) | Tích +{earnedPoints} điểm | Số dư sau: {balanceAfter:N0}đ",
                    targetEntity: "AppUser",
                    targetId: userId.ToString(CultureInfo.InvariantCulture),
                    severity: "Info",
                    connectionFactory: _connectionFactory);
                return true;
            }
            catch when (!opened)
            {
                bool ok = TopUpFallback(userId, amount, paymentMethod);
                if (ok)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.WalletTopUp,
                        $"Nạp ví UserId #{userId} [Offline]: +{amount:N0}đ ({paymentMethod ?? "Tiền mặt tại quầy"})",
                        targetEntity: "AppUser",
                        targetId: userId.ToString(CultureInfo.InvariantCulture),
                        severity: "Info",
                        connectionFactory: _connectionFactory);
                }
                return ok;
            }
        }

        /// <summary>
        /// Câu SELECT khóa dòng hội viên khi nạp tiền: chỉ nạp được cho tài khoản đang hoạt động (IsActive = 1).
        /// DB cũ chưa có cột IsActive thì bỏ điều kiện để không phát sinh lỗi SQL.
        /// </summary>
        private static string BuildTopUpSelectSql(bool hasIsActive) =>
            @"SELECT Balance, MemberTier
              FROM dbo.AppUser WITH (UPDLOCK, HOLDLOCK)
              WHERE UserId = @UserId" + (hasIsActive ? " AND IsActive = 1" : string.Empty);

        /// <summary>Giao dịch TopUp ghi phần tiền quán tặng (hình thức "Khuyến mãi nạp ví") - không tính là tiền khách nạp.</summary>
        public static bool IsPromoBonusTransaction(string? paymentMethod) =>
            string.Equals(paymentMethod?.Trim(), DepositPromotionEngine.BonusPaymentMethod, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Nạp tiền kèm thưởng khuyến mãi trong MỘT transaction SQL:
        /// cộng (tiền nạp + tiền thưởng) vào ví, ghi 2 dòng WalletTransaction loại TopUp:
        ///   1) Amount = tiền mặt thu ngân nhận (GiaTriNap), PaymentMethod = hình thức khách chọn;
        ///   2) Amount = tiền quán tặng (TienKhuyenMai), PaymentMethod = "Khuyến mãi nạp ví".
        /// Chưa đạt mốc thưởng thì hoạt động y hệt <see cref="TopUpBalanceAsync"/>.
        /// </summary>
        public async Task<bool> TopUpWithPromotionAsync(int userId, decimal cashAmount, string? paymentMethod = "Tiền mặt tại quầy")
        {
            if (cashAmount <= 0 || cashAmount > MaximumTopUpAmount || decimal.Round(cashAmount, 2) != cashAmount)
                return false;

            var promo = DepositPromotionEngine.Calculate(cashAmount);
            if (!promo.HasBonus)
                return await TopUpBalanceAsync(userId, cashAmount, paymentMethod).ConfigureAwait(false);

            string cashMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Tiền mặt tại quầy" : paymentMethod.Trim();
            int? createdBy = CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                await conn.OpenAsync().ConfigureAwait(false);
                opened = true;
                using var trans = conn.BeginTransaction();

                decimal balanceBefore;
                string currentTier;
                string selectSql = BuildTopUpSelectSql(await HasIsActiveColumnAsync(conn, trans).ConfigureAwait(false));
                using (var selectCmd = new SqlCommand(selectSql, conn, trans))
                {
                    selectCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    using var reader = await selectCmd.ExecuteReaderAsync().ConfigureAwait(false);
                    if (!await reader.ReadAsync().ConfigureAwait(false))
                        return false;

                    balanceBefore = reader.IsDBNull(0) ? 0m : reader.GetDecimal(0);
                    currentTier = reader.IsDBNull(1) ? "Standard" : reader.GetString(1);
                }

                decimal balanceAfterCash = balanceBefore + promo.CashAmount;
                decimal balanceAfter = balanceAfterCash + promo.BonusAmount;
                string nextTier = AppUser.ResolveUpgradedTier(currentTier, balanceAfter);
                bool hasLoyalty = await HasLoyaltyPointsColumnAsync(conn, trans).ConfigureAwait(false);
                int earnedPoints = LoyaltyReward.CalculatePoints(promo.CashAmount, nextTier);

                string updateSql = hasLoyalty
                    ? @"UPDATE dbo.AppUser
                        SET Balance = @BalanceAfter, MemberTier = @MemberTier, LoyaltyPoints = LoyaltyPoints + @EarnedPoints
                        WHERE UserId = @UserId"
                    : @"UPDATE dbo.AppUser
                        SET Balance = @BalanceAfter, MemberTier = @MemberTier
                        WHERE UserId = @UserId";
                using (var updateCmd = new SqlCommand(updateSql, conn, trans))
                {
                    updateCmd.Parameters.Add(CreateDecimalParameter("@BalanceAfter", balanceAfter));
                    updateCmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = nextTier;
                    if (hasLoyalty)
                        updateCmd.Parameters.Add("@EarnedPoints", SqlDbType.Int).Value = earnedPoints;
                    updateCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    if (await updateCmd.ExecuteNonQueryAsync().ConfigureAwait(false) <= 0)
                        return false;
                }

                await InsertWalletTransactionIfTableExistsAsync(
                    conn, trans, userId, sessionId: null,
                    transactionType: "TopUp",
                    amount: promo.CashAmount,
                    balanceBefore: balanceBefore,
                    balanceAfter: balanceAfterCash,
                    paymentMethod: cashMethod,
                    description: $"Nạp tiền vào ví (+{promo.CashAmount:N0} VNĐ)",
                    createdByUserId: createdBy).ConfigureAwait(false);

                await InsertWalletTransactionIfTableExistsAsync(
                    conn, trans, userId, sessionId: null,
                    transactionType: "TopUp",
                    amount: promo.BonusAmount,
                    balanceBefore: balanceAfterCash,
                    balanceAfter: balanceAfter,
                    paymentMethod: DepositPromotionEngine.BonusPaymentMethod,
                    description: $"Thưởng khuyến mãi nạp ví {promo.BonusPercent:0.##}% (+{promo.BonusAmount:N0} VNĐ)",
                    createdByUserId: createdBy).ConfigureAwait(false);

                await trans.CommitAsync().ConfigureAwait(false);
                DBAuditLog.RecordSafe(
                    AuditActionType.WalletTopUp,
                    $"Nạp ví KM UserId #{userId}: thực thu {promo.CashAmount:N0}đ + thưởng {promo.BonusAmount:N0}đ ({cashMethod}) | Tích +{earnedPoints} điểm | Số dư sau: {balanceAfter:N0}đ",
                    targetEntity: "AppUser",
                    targetId: userId.ToString(CultureInfo.InvariantCulture),
                    severity: "Info",
                    connectionFactory: _connectionFactory);
                return true;
            }
            catch when (!opened)
            {
                bool ok;
                lock (_fallbackLock)
                {
                    ok = TopUpFallback(userId, promo.CashAmount, cashMethod)
                        && TopUpFallback(userId, promo.BonusAmount, DepositPromotionEngine.BonusPaymentMethod);
                }
                if (ok)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.WalletTopUp,
                        $"Nạp ví KM UserId #{userId} [Offline]: {promo.CashAmount:N0}đ + KM {promo.BonusAmount:N0}đ ({cashMethod})",
                        targetEntity: "AppUser",
                        targetId: userId.ToString(CultureInfo.InvariantCulture),
                        severity: "Info",
                        connectionFactory: _connectionFactory);
                }
                return ok;
            }
        }

        private static bool TopUpFallback(int userId, decimal amount, string? paymentMethod = "Tiền mặt tại quầy")
        {
            lock (_fallbackLock)
            {
                var user = _fallbackUsers.Find(u => u.UserId == userId);
                if (user == null)
                    return false;

                decimal balanceBefore = user.Balance;
                decimal balanceAfter = balanceBefore + amount;
                user.Balance = balanceAfter;
                user.MemberTier = AppUser.ResolveUpgradedTier(user.MemberTier, user.Balance);
                if (!IsPromoBonusTransaction(paymentMethod))
                {
                    user.LoyaltyPoints += LoyaltyReward.CalculatePoints(amount, user.MemberTier);
                }

                _fallbackWalletTransactions.Add(new WalletTransaction
                {
                    TransactionId = _fallbackWalletTransactions.Count > 0
                        ? _fallbackWalletTransactions.Max(t => t.TransactionId) + 1 : 1,
                    UserId = userId,
                    TransactionType = "TopUp",
                    Amount = amount,
                    BalanceBefore = balanceBefore,
                    BalanceAfter = balanceAfter,
                    PaymentMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Tiền mặt tại quầy" : paymentMethod.Trim(),
                    Description = $"Nạp tiền vào ví (+{amount:N0} VNĐ)",
                    CreatedByUserId = CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null,
                    CreatedAt = DateTime.Now
                });
                return true;
            }
        }

        public bool RedeemLoyaltyPoints(int userId, int pointsToRedeem, out decimal cashCredited, out string errorMessage)
        {
            cashCredited = 0m;
            errorMessage = string.Empty;

            if (userId <= 0)
            {
                errorMessage = "Mã tài khoản hội viên không hợp lệ.";
                return false;
            }

            if (pointsToRedeem < LoyaltyReward.MinimumRedeemPoints)
            {
                errorMessage = $"Số điểm quy đổi tối thiểu là {LoyaltyReward.MinimumRedeemPoints} điểm.";
                return false;
            }

            decimal expectedCash = LoyaltyReward.RedeemPointsToCash(pointsToRedeem);
            if (expectedCash <= 0m)
            {
                errorMessage = "Số điểm quy đổi không hợp lệ.";
                return false;
            }

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                if (!HasLoyaltyPointsColumn(conn))
                {
                    errorMessage = "CSDL chưa có cột LoyaltyPoints. Vui lòng cập nhật Database.sql.";
                    return false;
                }

                using var trans = conn.BeginTransaction();
                try
                {
                    string username;
                    decimal balanceBefore;
                    string currentTier;
                    int currentPoints;
                    bool isActive;
                    bool hasIsActive = HasIsActiveColumn(conn, trans);

                    string selectSql = hasIsActive
                        ? @"SELECT Username, Balance, MemberTier, LoyaltyPoints, IsActive
                            FROM dbo.AppUser WITH (UPDLOCK, HOLDLOCK)
                            WHERE UserId = @UserId"
                        : @"SELECT Username, Balance, MemberTier, LoyaltyPoints
                            FROM dbo.AppUser WITH (UPDLOCK, HOLDLOCK)
                            WHERE UserId = @UserId";

                    using (var cmd = new SqlCommand(selectSql, conn, trans))
                    {
                        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                        using var reader = cmd.ExecuteReader();
                        if (!reader.Read())
                        {
                            errorMessage = "Không tìm thấy tài khoản hội viên.";
                            return false;
                        }

                        username = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                        balanceBefore = reader.IsDBNull(1) ? 0m : reader.GetDecimal(1);
                        currentTier = reader.IsDBNull(2) ? "Standard" : reader.GetString(2);
                        currentPoints = reader.IsDBNull(3) ? 0 : reader.GetInt32(3);
                        isActive = !hasIsActive || reader.IsDBNull(4) || reader.GetBoolean(4);
                    }

                    if (!isActive)
                    {
                        errorMessage = "Tài khoản đang bị khóa, không thể đổi điểm thưởng.";
                        return false;
                    }

                    if (currentPoints < pointsToRedeem)
                    {
                        errorMessage = $"Điểm thưởng hiện có ({currentPoints:N0} điểm) không đủ để đổi {pointsToRedeem:N0} điểm.";
                        return false;
                    }

                    decimal balanceAfter = balanceBefore + expectedCash;
                    string nextTier = AppUser.ResolveUpgradedTier(currentTier, balanceAfter);

                    const string updateSql = @"UPDATE dbo.AppUser
                                               SET LoyaltyPoints = LoyaltyPoints - @Points,
                                                   Balance = @BalanceAfter,
                                                   MemberTier = @MemberTier
                                               WHERE UserId = @UserId AND LoyaltyPoints >= @Points";
                    using (var updateCmd = new SqlCommand(updateSql, conn, trans))
                    {
                        updateCmd.Parameters.Add("@Points", SqlDbType.Int).Value = pointsToRedeem;
                        updateCmd.Parameters.Add(CreateDecimalParameter("@BalanceAfter", balanceAfter));
                        updateCmd.Parameters.Add("@MemberTier", SqlDbType.NVarChar, 20).Value = nextTier;
                        updateCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                        if (updateCmd.ExecuteNonQuery() != 1)
                        {
                            errorMessage = "Không thể trừ điểm thưởng (số điểm đã thay đổi).";
                            return false;
                        }
                    }

                    InsertWalletTransactionIfTableExists(
                        conn,
                        trans,
                        userId,
                        sessionId: null,
                        transactionType: "Refund",
                        amount: expectedCash,
                        balanceBefore: balanceBefore,
                        balanceAfter: balanceAfter,
                        paymentMethod: LoyaltyReward.RedemptionPaymentMethod,
                        description: $"Quy đổi {pointsToRedeem:N0} điểm thưởng thành +{expectedCash:N0} VNĐ vào ví",
                        createdByUserId: CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null);

                    trans.Commit();
                    cashCredited = expectedCash;

                    DBAuditLog.RecordSafe(
                        AuditActionType.LoyaltyRedeem,
                        $"Hội viên '{username}' (UserId #{userId}) đổi {pointsToRedeem:N0} điểm -> +{expectedCash:N0}đ vào ví (còn {currentPoints - pointsToRedeem:N0} điểm)",
                        targetEntity: "AppUser",
                        targetId: userId.ToString(CultureInfo.InvariantCulture),
                        severity: "Info",
                        connectionFactory: _connectionFactory);
                    return true;
                }
                catch
                {
                    try { trans.Rollback(); } catch { }
                    throw;
                }
            }
            catch when (!opened)
            {
                string username;
                int remainingPoints;
                lock (_fallbackLock)
                {
                    var user = _fallbackUsers.Find(u => u.UserId == userId);
                    if (user == null)
                    {
                        errorMessage = "Không tìm thấy tài khoản hội viên.";
                        return false;
                    }
                    if (!user.IsActive)
                    {
                        errorMessage = "Tài khoản đang bị khóa, không thể đổi điểm thưởng.";
                        return false;
                    }
                    if (user.LoyaltyPoints < pointsToRedeem)
                    {
                        errorMessage = $"Điểm thưởng hiện có ({user.LoyaltyPoints:N0} điểm) không đủ để đổi {pointsToRedeem:N0} điểm.";
                        return false;
                    }

                    decimal balanceBefore = user.Balance;
                    decimal balanceAfter = balanceBefore + expectedCash;
                    user.LoyaltyPoints -= pointsToRedeem;
                    user.Balance = balanceAfter;
                    user.MemberTier = AppUser.ResolveUpgradedTier(user.MemberTier, user.Balance);
                    username = user.Username;
                    remainingPoints = user.LoyaltyPoints;

                    _fallbackWalletTransactions.Add(new WalletTransaction
                    {
                        TransactionId = _fallbackWalletTransactions.Count > 0
                            ? _fallbackWalletTransactions.Max(t => t.TransactionId) + 1 : 1,
                        UserId = userId,
                        TransactionType = "Refund",
                        Amount = expectedCash,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = balanceAfter,
                        PaymentMethod = LoyaltyReward.RedemptionPaymentMethod,
                        Description = $"Quy đổi {pointsToRedeem:N0} điểm thưởng thành +{expectedCash:N0} VNĐ vào ví",
                        CreatedByUserId = CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null,
                        CreatedAt = DateTime.Now
                    });
                }

                cashCredited = expectedCash;
                DBAuditLog.RecordSafe(
                    AuditActionType.LoyaltyRedeem,
                    $"Hội viên '{username}' (UserId #{userId}) [Offline] đổi {pointsToRedeem:N0} điểm -> +{expectedCash:N0}đ (còn {remainingPoints:N0} điểm)",
                    targetEntity: "AppUser",
                    targetId: userId.ToString(CultureInfo.InvariantCulture),
                    severity: "Info",
                    connectionFactory: _connectionFactory);
                return true;
            }
        }

        public Task<(bool Success, decimal CashCredited, string ErrorMessage)> RedeemLoyaltyPointsAsync(int userId, int pointsToRedeem)
        {
            return Task.Run(() =>
            {
                bool ok = RedeemLoyaltyPoints(userId, pointsToRedeem, out decimal cash, out string err);
                return (ok, cash, err);
            });
        }

        public bool DeductBalance(int userId, decimal amount)
        {
            if (amount <= 0 || decimal.Round(amount, 2) != amount)
                return false;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();

                decimal balanceBefore;
                const string selectSql = @"SELECT Balance
                                           FROM dbo.AppUser WITH (UPDLOCK, HOLDLOCK)
                                           WHERE UserId = @UserId";
                using (var selectCmd = new SqlCommand(selectSql, conn, trans))
                {
                    selectCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    using var reader = selectCmd.ExecuteReader();
                    if (!reader.Read())
                        return false;

                    balanceBefore = reader.IsDBNull(0) ? 0m : reader.GetDecimal(0);
                }

                if (balanceBefore < amount)
                    return false;

                decimal balanceAfter = balanceBefore - amount;
                const string updateSql = @"UPDATE dbo.AppUser
                                           SET Balance = Balance - @Amount
                                           WHERE UserId = @UserId AND Balance >= @Amount";
                using (var updateCmd = new SqlCommand(updateSql, conn, trans))
                {
                    updateCmd.Parameters.Add(CreateDecimalParameter("@Amount", amount));
                    updateCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    if (updateCmd.ExecuteNonQuery() <= 0)
                        return false;
                }

                InsertWalletTransactionIfTableExists(
                    conn,
                    trans,
                    userId,
                    sessionId: null,
                    transactionType: "Adjustment",
                    amount: amount,
                    balanceBefore: balanceBefore,
                    balanceAfter: balanceAfter,
                    paymentMethod: "Ví hội viên",
                    description: $"Trừ số dư ví (-{amount:N0} VNĐ)",
                    createdByUserId: CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null);

                trans.Commit();
                DBAuditLog.RecordSafe(
                    AuditActionType.WalletDeduct,
                    $"Trừ / điều chỉnh ví UserId #{userId}: -{amount:N0}đ (số dư sau: {balanceAfter:N0}đ)",
                    targetEntity: "AppUser",
                    targetId: userId.ToString(CultureInfo.InvariantCulture),
                    severity: "Warning",
                    connectionFactory: _connectionFactory);
                return true;
            }
            catch when (!opened)
            {
                decimal fallbackBalanceAfter;
                lock (_fallbackLock)
                {
                    var user = _fallbackUsers.Find(u => u.UserId == userId);
                    if (user == null || user.Balance < amount)
                        return false;

                    decimal balanceBefore = user.Balance;
                    decimal balanceAfter = balanceBefore - amount;
                    fallbackBalanceAfter = balanceAfter;
                    user.Balance = balanceAfter;
                    _fallbackWalletTransactions.Add(new WalletTransaction
                    {
                        TransactionId = _fallbackWalletTransactions.Count > 0
                            ? _fallbackWalletTransactions.Max(t => t.TransactionId) + 1 : 1,
                        UserId = userId,
                        TransactionType = "Adjustment",
                        Amount = amount,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = balanceAfter,
                        PaymentMethod = "Ví hội viên",
                        Description = $"Trừ số dư ví (-{amount:N0} VNĐ)",
                        CreatedByUserId = CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null,
                        CreatedAt = DateTime.Now
                    });
                }
                DBAuditLog.RecordSafe(
                    AuditActionType.WalletDeduct,
                    $"Trừ / điều chỉnh ví UserId #{userId} [Offline]: -{amount:N0}đ (còn {fallbackBalanceAfter:N0}đ)",
                    targetEntity: "AppUser",
                    targetId: userId.ToString(CultureInfo.InvariantCulture),
                    severity: "Warning",
                    connectionFactory: _connectionFactory);
                return true;
            }
        }

        private static void InsertWalletTransactionIfTableExists(
            SqlConnection conn,
            SqlTransaction trans,
            int userId,
            int? sessionId,
            string transactionType,
            decimal amount,
            decimal balanceBefore,
            decimal balanceAfter,
            string? paymentMethod,
            string? description,
            int? createdByUserId)
        {
            const string sql = @"IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                                 BEGIN
                                     DECLARE @SafeCreatedBy INT = CASE
                                         WHEN @CreatedByUserId IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.AppUser WHERE UserId = @CreatedByUserId)
                                         THEN @CreatedByUserId
                                         ELSE NULL
                                     END;
                                     INSERT INTO dbo.WalletTransaction
                                         (UserId, SessionId, TransactionType, Amount, BalanceBefore, BalanceAfter, PaymentMethod, Description, CreatedByUserId)
                                     VALUES
                                         (@UserId, @SessionId, @TransactionType, @Amount, @BalanceBefore, @BalanceAfter, @PaymentMethod, @Description, @SafeCreatedBy);
                                 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = (object?)sessionId ?? DBNull.Value;
            cmd.Parameters.Add("@TransactionType", SqlDbType.NVarChar, 30).Value = transactionType;
            cmd.Parameters.Add(CreateDecimalParameter("@Amount", amount));
            cmd.Parameters.Add(CreateDecimalParameter("@BalanceBefore", balanceBefore));
            cmd.Parameters.Add(CreateDecimalParameter("@BalanceAfter", balanceAfter));
            cmd.Parameters.Add("@PaymentMethod", SqlDbType.NVarChar, 50).Value = (object?)paymentMethod ?? DBNull.Value;
            cmd.Parameters.Add("@Description", SqlDbType.NVarChar, 255).Value = (object?)description ?? DBNull.Value;
            cmd.Parameters.Add("@CreatedByUserId", SqlDbType.Int).Value = (object?)createdByUserId ?? DBNull.Value;
            cmd.ExecuteNonQuery();
        }

        private static async Task InsertWalletTransactionIfTableExistsAsync(
            SqlConnection conn,
            SqlTransaction trans,
            int userId,
            int? sessionId,
            string transactionType,
            decimal amount,
            decimal balanceBefore,
            decimal balanceAfter,
            string? paymentMethod,
            string? description,
            int? createdByUserId)
        {
            const string sql = @"IF OBJECT_ID('dbo.WalletTransaction', 'U') IS NOT NULL
                                 BEGIN
                                     DECLARE @SafeCreatedBy INT = CASE
                                         WHEN @CreatedByUserId IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.AppUser WHERE UserId = @CreatedByUserId)
                                         THEN @CreatedByUserId
                                         ELSE NULL
                                     END;
                                     INSERT INTO dbo.WalletTransaction
                                         (UserId, SessionId, TransactionType, Amount, BalanceBefore, BalanceAfter, PaymentMethod, Description, CreatedByUserId)
                                     VALUES
                                         (@UserId, @SessionId, @TransactionType, @Amount, @BalanceBefore, @BalanceAfter, @PaymentMethod, @Description, @SafeCreatedBy);
                                 END";
            using var cmd = new SqlCommand(sql, conn, trans);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = (object?)sessionId ?? DBNull.Value;
            cmd.Parameters.Add("@TransactionType", SqlDbType.NVarChar, 30).Value = transactionType;
            cmd.Parameters.Add(CreateDecimalParameter("@Amount", amount));
            cmd.Parameters.Add(CreateDecimalParameter("@BalanceBefore", balanceBefore));
            cmd.Parameters.Add(CreateDecimalParameter("@BalanceAfter", balanceAfter));
            cmd.Parameters.Add("@PaymentMethod", SqlDbType.NVarChar, 50).Value = (object?)paymentMethod ?? DBNull.Value;
            cmd.Parameters.Add("@Description", SqlDbType.NVarChar, 255).Value = (object?)description ?? DBNull.Value;
            cmd.Parameters.Add("@CreatedByUserId", SqlDbType.Int).Value = (object?)createdByUserId ?? DBNull.Value;
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        public void DeductBalanceOrThrow(int userId, decimal amount)
        {
            if (amount <= 0 || decimal.Round(amount, 2) != amount)
                throw new ArgumentException("Số tiền thanh toán phải lớn hơn 0 và tối đa 2 chữ số thập phân.", nameof(amount));

            var user = GetById(userId) ?? throw new InvalidOperationException("Không tìm thấy tài khoản hội viên.");
            if (!user.HasSufficientBalance(amount))
                throw new InsufficientBalanceException(user.Balance, amount);

            if (!DeductBalance(userId, amount))
            {
                var refreshed = GetById(userId);
                throw new InsufficientBalanceException(refreshed?.Balance ?? 0m, amount);
            }
        }

        private static List<AppUser> CloneFallbackUsers()
        {
            lock (_fallbackLock)
            {
                return _fallbackUsers.Select(CloneUser).ToList();
            }
        }

        private static AppUser CloneUser(AppUser source)
        {
            return new AppUser
            {
                UserId = source.UserId,
                Username = source.Username,
                PasswordHash = source.PasswordHash,
                FullName = source.FullName,
                Role = source.Role,
                Balance = source.Balance,
                MemberTier = source.MemberTier,
                PhoneNumber = source.PhoneNumber,
                CitizenId = source.CitizenId,
                LoyaltyPoints = source.LoyaltyPoints,
                CreatedAt = source.CreatedAt,
                IsActive = source.IsActive
            };
        }
    }
}