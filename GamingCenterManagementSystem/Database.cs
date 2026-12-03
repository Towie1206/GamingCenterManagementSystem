using System;
using System.IO;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem
{
    public class Database
    {
        public const string EnvVarName = "GCMS_SQL_CONNECTION_STRING";
        public const int DefaultTimeoutSeconds = 3;
        public const string DefaultServer = @".\SQLEXPRESS";
        public const string DefaultDatabase = "GamingCenterDB";

        public const string DefaultConnectionString =
            @"Server=.\SQLEXPRESS;Database=GamingCenterDB;Integrated Security=True;TrustServerCertificate=True;Connection Timeout=3;";

        // Preserved for legacy reflection-based offline tests (e.g., TournamentPhase2Tests).
        private static string connectionString = DefaultConnectionString;

        private static readonly object SyncRoot = new();
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        private static string? _cachedDefaultPathConnStr;
        private static bool _hasCachedDefaultPath;

        private sealed class DbConfigPayload
        {
            public string? ConnectionString { get; set; }
            public DateTime UpdatedAtUtc { get; set; }
        }

        public static string GetDefaultConfigFilePath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "MasterGame", "db_config.json");
        }

        public static SqlConnection GetConnection()
        {
            return new SqlConnection(GetConnectionString());
        }

        public static string GetConnectionString()
        {
            return GetConnectionString(null);
        }

        public static string GetConnectionString(string? customConfigPath)
        {
            if (customConfigPath == null
                && !string.Equals(connectionString, DefaultConnectionString, StringComparison.Ordinal))
            {
                return connectionString ?? string.Empty;
            }

            string? envConn = Environment.GetEnvironmentVariable(EnvVarName);
            if (!string.IsNullOrWhiteSpace(envConn))
            {
                return envConn.Trim();
            }

            string? savedConn = LoadSavedConnectionString(customConfigPath);
            if (!string.IsNullOrWhiteSpace(savedConn))
            {
                return savedConn;
            }

            return DefaultConnectionString;
        }

        public static string? LoadSavedConnectionString(string? customConfigPath = null)
        {
            bool isDefaultPath = string.IsNullOrWhiteSpace(customConfigPath);
            string targetPath = isDefaultPath ? GetDefaultConfigFilePath() : customConfigPath!;

            if (isDefaultPath)
            {
                lock (SyncRoot)
                {
                    if (_hasCachedDefaultPath)
                    {
                        return _cachedDefaultPathConnStr;
                    }
                }
            }

            string? loaded = ReadConnectionStringFromFile(targetPath);

            if (isDefaultPath)
            {
                lock (SyncRoot)
                {
                    _cachedDefaultPathConnStr = loaded;
                    _hasCachedDefaultPath = true;
                }
            }

            return loaded;
        }

        public static void SaveConnectionString(string connStr, string? customConfigPath = null)
        {
            if (string.IsNullOrWhiteSpace(connStr))
            {
                throw new ArgumentException("Chuỗi kết nối SQL không được để trống.", nameof(connStr));
            }

            string normalized = connStr.Trim();
            // Validate syntax before persisting.
            _ = new SqlConnectionStringBuilder(normalized);

            bool isDefaultPath = string.IsNullOrWhiteSpace(customConfigPath);
            string targetPath = isDefaultPath ? GetDefaultConfigFilePath() : customConfigPath!;
            string? directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var payload = new DbConfigPayload
            {
                ConnectionString = normalized,
                UpdatedAtUtc = DateTime.UtcNow
            };

            string json = JsonSerializer.Serialize(payload, JsonOptions);
            File.WriteAllText(targetPath, json);

            if (isDefaultPath)
            {
                lock (SyncRoot)
                {
                    _cachedDefaultPathConnStr = normalized;
                    _hasCachedDefaultPath = true;
                }
            }
        }

        public static void ResetToDefaultConnectionString(string? customConfigPath = null)
        {
            bool isDefaultPath = string.IsNullOrWhiteSpace(customConfigPath);
            string targetPath = isDefaultPath ? GetDefaultConfigFilePath() : customConfigPath!;

            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }

            if (isDefaultPath)
            {
                lock (SyncRoot)
                {
                    _cachedDefaultPathConnStr = null;
                    _hasCachedDefaultPath = false;
                }
            }
        }

        public static string BuildConnectionString(
            string server,
            string database,
            bool integratedSecurity,
            string? userId = null,
            string? password = null,
            int timeoutSeconds = 3)
        {
            if (string.IsNullOrWhiteSpace(server))
            {
                throw new ArgumentException("Tên máy chủ SQL (Server) không được để trống.", nameof(server));
            }

            if (string.IsNullOrWhiteSpace(database))
            {
                throw new ArgumentException("Tên cơ sở dữ liệu (Database) không được để trống.", nameof(database));
            }

            if (!integratedSecurity && string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("Vui lòng nhập tài khoản SQL (User ID) khi tắt Windows Authentication.", nameof(userId));
            }

            int safeTimeout = timeoutSeconds <= 0 ? DefaultTimeoutSeconds : Math.Min(timeoutSeconds, 60);

            var builder = new SqlConnectionStringBuilder
            {
                DataSource = server.Trim(),
                InitialCatalog = database.Trim(),
                IntegratedSecurity = integratedSecurity,
                TrustServerCertificate = true,
                ConnectTimeout = safeTimeout
            };

            if (!integratedSecurity)
            {
                builder.UserID = userId!.Trim();
                builder.Password = password ?? string.Empty;
            }

            return builder.ConnectionString;
        }

        public static bool TestConnection(string connStr, out string message)
        {
            if (string.IsNullOrWhiteSpace(connStr))
            {
                message = "Chuỗi kết nối không được để trống.";
                return false;
            }

            try
            {
                var builder = new SqlConnectionStringBuilder(connStr.Trim())
                {
                    Pooling = false
                };

                if (builder.ConnectTimeout <= 0 || builder.ConnectTimeout > 5)
                {
                    builder.ConnectTimeout = DefaultTimeoutSeconds;
                }

                using var conn = new SqlConnection(builder.ConnectionString);
                conn.Open();

                using var cmd = new SqlCommand("SELECT DB_NAME(), @@SERVERNAME", conn)
                {
                    CommandTimeout = DefaultTimeoutSeconds
                };
                using var reader = cmd.ExecuteReader();
                string dbName = builder.InitialCatalog;
                string serverName = builder.DataSource;
                if (reader.Read())
                {
                    if (!reader.IsDBNull(0)) dbName = reader.GetString(0);
                    if (!reader.IsDBNull(1)) serverName = reader.GetString(1);
                }

                message = $"Kết nối thành công tới {serverName} / {dbName}.";
                return true;
            }
            catch (SqlException ex)
            {
                message = $"Không thể kết nối SQL Server (Mã lỗi {ex.Number}): {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                message = $"Lỗi kết nối SQL: {ex.Message}";
                return false;
            }
        }

        public static bool CheckCurrentStatus(out string detail)
        {
            string current = GetConnectionString();
            try
            {
                var builder = new SqlConnectionStringBuilder(current)
                {
                    Pooling = false
                };
                builder.ConnectTimeout = Math.Clamp(builder.ConnectTimeout, 1, 2);

                using var conn = new SqlConnection(builder.ConnectionString);
                conn.Open();

                string ds = string.IsNullOrWhiteSpace(conn.DataSource) ? builder.DataSource : conn.DataSource;
                string db = string.IsNullOrWhiteSpace(conn.Database) ? builder.InitialCatalog : conn.Database;
                detail = $"SQL: Sẵn sàng ({ds} / {db})";
                return true;
            }
            catch (Exception ex)
            {
                detail = $"Chế độ Demo Offline ({ex.Message})";
                return false;
            }
        }

        private static string? ReadConnectionStringFromFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return null;
                }

                var payload = JsonSerializer.Deserialize<DbConfigPayload>(json);
                if (payload == null || string.IsNullOrWhiteSpace(payload.ConnectionString))
                {
                    return null;
                }

                return payload.ConnectionString.Trim();
            }
            catch
            {
                return null;
            }
        }
    }
}
