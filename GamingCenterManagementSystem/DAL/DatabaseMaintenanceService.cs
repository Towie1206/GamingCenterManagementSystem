using System;
using System.Data;
using System.IO;
using System.Text.RegularExpressions;
using GamingCenterManagementSystem.Models;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem.DAL
{
    /// <summary>
    /// In-app SQL Server Database Backup (.bak) and Restore (.bak) service.
    /// Restricted to Administrators (Admin) with automatic Audit Log recording.
    /// </summary>
    public sealed class DatabaseMaintenanceService
    {
        private static readonly Regex SafeDatabaseNameRegex = new(@"^[A-Za-z0-9_\-\.]{1,128}$", RegexOptions.Compiled);
        private readonly Func<string> _connectionStringProvider;

        public DatabaseMaintenanceService() : this(Database.GetConnectionString)
        {
        }

        public DatabaseMaintenanceService(Func<string> connectionStringProvider)
        {
            ArgumentNullException.ThrowIfNull(connectionStringProvider);
            _connectionStringProvider = connectionStringProvider;
        }

        public static bool EnsureAdminPermission(out string errorMessage)
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                errorMessage = "Only Administrators (Admin) are permitted to back up or restore the database.";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        public static bool ValidateBackupPath(string? filePath, bool mustExist, out string normalizedPath, out string errorMessage)
        {
            normalizedPath = string.Empty;
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(filePath))
            {
                errorMessage = "Please select a backup file path (.bak).";
                return false;
            }

            string trimmed = filePath.Trim();
            if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                errorMessage = "Backup file path contains invalid characters.";
                return false;
            }

            if (!trimmed.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = "Backup / restore file must have a .bak extension.";
                return false;
            }

            try
            {
                normalizedPath = Path.GetFullPath(trimmed);
            }
            catch (Exception ex)
            {
                errorMessage = $"Invalid backup file path: {ex.Message}";
                return false;
            }

            if (mustExist && !File.Exists(normalizedPath))
            {
                errorMessage = $"Backup file not found at: {normalizedPath}";
                return false;
            }

            return true;
        }

        public static string QuoteDatabaseIdentifier(string dbName)
        {
            string trimmed = (dbName ?? string.Empty).Trim();
            if (!SafeDatabaseNameRegex.IsMatch(trimmed))
                throw new ArgumentException("Invalid database name for backup / restore.", nameof(dbName));

            return "[" + trimmed.Replace("]", "]]") + "]";
        }

        /// <summary>
        /// Queries SQL Server's default writable backup directory (InstanceDefaultBackupPath).
        /// </summary>
        public string? TryGetServerDefaultBackupDirectory()
        {
            try
            {
                string connStr = _connectionStringProvider();
                var builder = new SqlConnectionStringBuilder(connStr)
                {
                    Pooling = false,
                    ConnectTimeout = 3
                };

                using var conn = new SqlConnection(builder.ConnectionString);
                conn.Open();
                using var cmd = new SqlCommand("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(400))", conn)
                {
                    CommandTimeout = 5
                };
                object? val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value)
                {
                    string path = Convert.ToString(val)?.Trim() ?? string.Empty;
                    if (!string.IsNullOrEmpty(path))
                        return path;
                }
            }
            catch
            {
                // Ignore if SQL Server is offline or property unavailable
            }

            return null;
        }

        public bool BackupDatabase(string backupFilePath, out string message)
        {
            if (!EnsureAdminPermission(out message))
                return false;

            if (!ValidateBackupPath(backupFilePath, mustExist: false, out string fullPath, out message))
                return false;

            string connStr = _connectionStringProvider();
            SqlConnectionStringBuilder builder;
            try
            {
                builder = new SqlConnectionStringBuilder(connStr);
            }
            catch (Exception ex)
            {
                message = $"Invalid SQL connection string: {ex.Message}";
                return false;
            }

            string dbName = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? Database.DefaultDatabase : builder.InitialCatalog.Trim();
            string quotedDb;
            try
            {
                quotedDb = QuoteDatabaseIdentifier(dbName);
            }
            catch (ArgumentException ex)
            {
                message = ex.Message;
                return false;
            }

            try
            {
                string? dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    try
                    {
                        if (!Directory.Exists(dir))
                            Directory.CreateDirectory(dir);
                    }
                    catch (UnauthorizedAccessException)
                    {
                        // SQL Server's own InstanceDefaultBackupPath often denies non-elevated Windows users
                        // while granting full access to the SQL Server service account; let SQL Server perform the write.
                    }
                }

                builder.ConnectTimeout = Math.Max(builder.ConnectTimeout, 5);
                using var conn = new SqlConnection(builder.ConnectionString);
                conn.Open();

                string sql = $@"BACKUP DATABASE {quotedDb}
                                TO DISK = @BackupPath
                                WITH FORMAT, INIT, COPY_ONLY, NAME = @BackupName;";

                using var cmd = new SqlCommand(sql, conn)
                {
                    CommandTimeout = 180
                };
                cmd.Parameters.Add("@BackupPath", SqlDbType.NVarChar, 500).Value = fullPath;
                cmd.Parameters.Add("@BackupName", SqlDbType.NVarChar, 128).Value = $"{dbName}_FullBackup_{DateTime.Now:yyyyMMdd_HHmmss}";
                cmd.ExecuteNonQuery();

                DBAuditLog.RecordSafe(
                    AuditActionType.DatabaseBackup,
                    $"Backed up database '{dbName}' successfully to: {fullPath}",
                    targetEntity: "Database",
                    targetId: dbName,
                    severity: "Info");

                message = $"Database '{dbName}' backed up successfully to:\n{fullPath}";
                return true;
            }
            catch (SqlException ex) when (ex.Number == 3201)
            {
                string? defaultDir = TryGetServerDefaultBackupDirectory();
                string hint = !string.IsNullOrWhiteSpace(defaultDir)
                    ? $"\nTip: Save to SQL Server's default backup directory:\n{defaultDir}"
                    : "\nTip: Choose a folder writable by the SQL Server service account (MSSQL$SQLEXPRESS).";
                message = $"SQL Server lacks write permission for the selected path ({ex.Message}).{hint}";
                return false;
            }
            catch (Exception ex)
            {
                message = $"Database backup failed: {ex.Message}";
                return false;
            }
        }

        /// <summary>
        /// Checks whether a .bak file exists from SQL Server's perspective (useful when SQL Server's
        /// default backup directory restricts read access for non-elevated Windows users).
        /// </summary>
        public bool FileExistsOnSqlServer(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return false;

            try
            {
                string fullPath = Path.GetFullPath(filePath.Trim());
                string masterConnStr = BuildMasterConnectionString(_connectionStringProvider());
                using var conn = new SqlConnection(masterConnStr);
                conn.Open();
                return CheckFileExistsOnSqlServer(conn, fullPath);
            }
            catch
            {
                return false;
            }
        }

        private static bool CheckFileExistsOnSqlServer(SqlConnection masterConn, string fullPath)
        {
            using var cmd = new SqlCommand("EXEC master.dbo.xp_fileexist @FilePath;", masterConn)
            {
                CommandTimeout = 10
            };
            cmd.Parameters.Add("@FilePath", SqlDbType.NVarChar, 500).Value = fullPath;
            using var reader = cmd.ExecuteReader();
            if (reader.Read() && !reader.IsDBNull(0))
            {
                return Convert.ToInt32(reader.GetValue(0)) == 1;
            }
            return false;
        }

        public bool VerifyBackupFile(string backupFilePath, out string message)
        {
            if (!EnsureAdminPermission(out message))
                return false;

            if (!ValidateBackupPath(backupFilePath, mustExist: false, out string fullPath, out message))
                return false;

            try
            {
                string masterConnStr = BuildMasterConnectionString(_connectionStringProvider());
                using var conn = new SqlConnection(masterConnStr);
                conn.Open();

                if (!File.Exists(fullPath) && !CheckFileExistsOnSqlServer(conn, fullPath))
                {
                    message = $"Backup file not found at: {fullPath}";
                    return false;
                }

                using var cmd = new SqlCommand("RESTORE VERIFYONLY FROM DISK = @BackupPath;", conn)
                {
                    CommandTimeout = 120
                };
                cmd.Parameters.Add("@BackupPath", SqlDbType.NVarChar, 500).Value = fullPath;
                cmd.ExecuteNonQuery();

                message = $"Backup file verified and intact: {Path.GetFileName(fullPath)}";
                return true;
            }
            catch (Exception ex)
            {
                message = $"Backup file is invalid or unreadable: {ex.Message}";
                return false;
            }
        }

        public bool RestoreDatabase(string backupFilePath, out string message)
        {
            if (!EnsureAdminPermission(out message))
                return false;

            if (!ValidateBackupPath(backupFilePath, mustExist: false, out string fullPath, out message))
                return false;

            string connStr = _connectionStringProvider();
            SqlConnectionStringBuilder builder;
            try
            {
                builder = new SqlConnectionStringBuilder(connStr);
            }
            catch (Exception ex)
            {
                message = $"Invalid SQL connection string: {ex.Message}";
                return false;
            }

            string dbName = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? Database.DefaultDatabase : builder.InitialCatalog.Trim();
            string quotedDb;
            try
            {
                quotedDb = QuoteDatabaseIdentifier(dbName);
            }
            catch (ArgumentException ex)
            {
                message = ex.Message;
                return false;
            }

            string masterConnStr = BuildMasterConnectionString(connStr);

            try
            {
                SqlConnection.ClearAllPools();
                using var conn = new SqlConnection(masterConnStr);
                conn.Open();

                if (!File.Exists(fullPath) && !CheckFileExistsOnSqlServer(conn, fullPath))
                {
                    message = $"Backup file not found at: {fullPath}";
                    return false;
                }

                // 1. Verify .bak integrity before disconnecting active database sessions
                using (var verifyCmd = new SqlCommand("RESTORE VERIFYONLY FROM DISK = @BackupPath;", conn) { CommandTimeout = 120 })
                {
                    verifyCmd.Parameters.Add("@BackupPath", SqlDbType.NVarChar, 500).Value = fullPath;
                    verifyCmd.ExecuteNonQuery();
                }

                // 2. Switch to SINGLE_USER, restore WITH REPLACE, then return to MULTI_USER
                try
                {
                    using (var singleCmd = new SqlCommand($"ALTER DATABASE {quotedDb} SET SINGLE_USER WITH ROLLBACK IMMEDIATE;", conn) { CommandTimeout = 60 })
                    {
                        singleCmd.ExecuteNonQuery();
                    }

                    using (var restoreCmd = new SqlCommand($"RESTORE DATABASE {quotedDb} FROM DISK = @BackupPath WITH REPLACE;", conn) { CommandTimeout = 300 })
                    {
                        restoreCmd.Parameters.Add("@BackupPath", SqlDbType.NVarChar, 500).Value = fullPath;
                        restoreCmd.ExecuteNonQuery();
                    }
                }
                finally
                {
                    try
                    {
                        using var multiCmd = new SqlCommand($"ALTER DATABASE {quotedDb} SET MULTI_USER;", conn) { CommandTimeout = 60 };
                        multiCmd.ExecuteNonQuery();
                    }
                    catch
                    {
                        // Best-effort restore to MULTI_USER
                    }
                }

                SqlConnection.ClearAllPools();
                CenterProfileService.Load(forceReload: true);

                DBAuditLog.RecordSafe(
                    AuditActionType.DatabaseRestore,
                    $"Restored database '{dbName}' successfully from: {fullPath}",
                    targetEntity: "Database",
                    targetId: dbName,
                    severity: "Critical");

                message = $"Database '{dbName}' restored successfully from:\n{fullPath}";
                return true;
            }
            catch (Exception ex)
            {
                message = $"Database restore failed: {ex.Message}";
                return false;
            }
        }

        private static string BuildMasterConnectionString(string originalConnStr)
        {
            var builder = new SqlConnectionStringBuilder(originalConnStr)
            {
                InitialCatalog = "master",
                Pooling = false,
                ConnectTimeout = Math.Max(5, new SqlConnectionStringBuilder(originalConnStr).ConnectTimeout)
            };
            return builder.ConnectionString;
        }
    }
}
