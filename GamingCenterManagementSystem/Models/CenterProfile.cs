using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem.Models
{
    /// <summary>
    /// Cấu hình thương hiệu, địa chỉ, tài khoản VietQR, liên kết cộng đồng và chính sách vận hành
    /// cho từng phòng máy / quán net triển khai phần mềm.
    /// </summary>
    public sealed class CenterProfile
    {
        public string CenterName { get; set; } = "Cyber Gaming Center";
        public string BranchName { get; set; } = "Cơ sở chính";
        public string Address { get; set; } = "Chưa cấu hình địa chỉ";
        public string Hotline { get; set; } = "1900 0000";

        public string BankBin { get; set; } = "970422";
        public string BankName { get; set; } = "MBBank";
        public string BankAccountNumber { get; set; } = "0868888888";
        public string BankAccountName { get; set; } = "CYBER GAMING CENTER";

        public string ZaloGroupUrl { get; set; } = "https://zalo.me/cyber-gaming-center";
        public string FanpageUrl { get; set; } = "https://fb.com/cyber-gaming-center";

        public decimal DefaultVatPercent { get; set; } = 8m;
        public bool HappyHourEnabled { get; set; } = true;
        public int HappyHourStartHour { get; set; } = 23;
        public int HappyHourEndHour { get; set; } = 11;
        public decimal HappyHourDiscountPercent { get; set; } = 40m;

        public string DisplayCenterName =>
            string.IsNullOrWhiteSpace(CenterName) ? "Cyber Gaming Center" : CenterName.Trim();

        public string DisplayBranchName =>
            string.IsNullOrWhiteSpace(BranchName) ? "Cơ sở chính" : BranchName.Trim();

        public string DisplayAddress =>
            string.IsNullOrWhiteSpace(Address) ? "Chưa cấu hình địa chỉ" : Address.Trim();

        public string ReceiptHeader =>
            string.IsNullOrWhiteSpace(BranchName)
                ? DisplayCenterName.ToUpperInvariant()
                : $"{DisplayCenterName.ToUpperInvariant()} — {DisplayBranchName.ToUpperInvariant()}";

        public string FullVenueLabel
        {
            get
            {
                bool hasBranch = !string.IsNullOrWhiteSpace(BranchName);
                bool hasAddr = !string.IsNullOrWhiteSpace(Address);
                if (hasBranch && hasAddr)
                    return $"{DisplayCenterName} — {DisplayBranchName} ({DisplayAddress})";
                if (hasBranch)
                    return $"{DisplayCenterName} — {DisplayBranchName}";
                if (hasAddr)
                    return $"{DisplayCenterName} ({DisplayAddress})";
                return DisplayCenterName;
            }
        }

        public string HappyHourSummary =>
            HappyHourEnabled && HappyHourDiscountPercent > 0m
                ? $"Happy Hours {HappyHourStartHour:D2}:00 - {HappyHourEndHour:D2}:00 (-{HappyHourDiscountPercent:0.##}%)"
                : "Áp dụng bảng giá tiêu chuẩn";

        public string HeaderSubtitle
        {
            get
            {
                string loc = string.IsNullOrWhiteSpace(Address)
                    ? DisplayBranchName
                    : $"{DisplayBranchName} — {DisplayAddress}";
                return $"{loc}  |  {HappyHourSummary}";
            }
        }

        public static CenterProfile CreateDefault() => new();

        public CenterProfile Clone() => new()
        {
            CenterName = CenterName,
            BranchName = BranchName,
            Address = Address,
            Hotline = Hotline,
            BankBin = BankBin,
            BankName = BankName,
            BankAccountNumber = BankAccountNumber,
            BankAccountName = BankAccountName,
            ZaloGroupUrl = ZaloGroupUrl,
            FanpageUrl = FanpageUrl,
            DefaultVatPercent = DefaultVatPercent,
            HappyHourEnabled = HappyHourEnabled,
            HappyHourStartHour = HappyHourStartHour,
            HappyHourEndHour = HappyHourEndHour,
            HappyHourDiscountPercent = HappyHourDiscountPercent
        };
    }

    public sealed record VietnamBankOption(string Bin, string ShortName)
    {
        public override string ToString() => $"{ShortName} ({Bin})";
    }

    /// <summary>
    /// Quản lý lưu trữ và đồng bộ cấu hình phòng máy (SQL Server bảng dbo.CenterSettings + bộ đệm JSON cục bộ).
    /// Cho phép mỗi chủ quán net tự cài đặt thương hiệu, ngân hàng VietQR, cộng đồng và chính sách riêng.
    /// </summary>
    public static class CenterProfileService
    {
        private static readonly object SyncRoot = new();
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        private static CenterProfile? _current;
        private static bool _loadedFromStore;

        public static event Action<CenterProfile>? OnProfileChanged;

        public static IReadOnlyList<VietnamBankOption> VietnamBanks { get; } = new List<VietnamBankOption>
        {
            new("970422", "MBBank"),
            new("970436", "Vietcombank"),
            new("970407", "Techcombank"),
            new("970418", "BIDV"),
            new("970415", "VietinBank"),
            new("970416", "ACB"),
            new("970423", "TPBank"),
            new("970432", "VPBank"),
            new("970403", "Sacombank"),
            new("970441", "VIB"),
            new("970437", "HDBank"),
            new("970448", "OCB"),
            new("970426", "MSB"),
            new("970443", "SHB"),
            new("970431", "Eximbank")
        };

        public static string GetDefaultProfileFilePath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "GamingCenterManagementSystem", "center_profile.json");
        }

        public static CenterProfile Current
        {
            get
            {
                lock (SyncRoot)
                {
                    if (_current != null)
                        return _current.Clone();
                }

                return Load();
            }
        }

        public static void SetCurrentInMemory(CenterProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            var copy = Normalize(profile);
            lock (SyncRoot)
            {
                _current = copy;
                _loadedFromStore = true;
            }
            RaiseProfileChanged(copy);
        }

        public static void ResetToDefault(bool clearDiskCache = false, string? customJsonPath = null)
        {
            if (clearDiskCache)
            {
                string path = string.IsNullOrWhiteSpace(customJsonPath) ? GetDefaultProfileFilePath() : customJsonPath;
                try
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch
                {
                    // Non-fatal
                }
            }

            var def = CenterProfile.CreateDefault();
            lock (SyncRoot)
            {
                _current = def;
                _loadedFromStore = false;
            }
            RaiseProfileChanged(def);
        }

        public static CenterProfile Load(
            Func<SqlConnection>? connectionFactory = null,
            string? customJsonPath = null,
            bool forceReload = false)
        {
            lock (SyncRoot)
            {
                if (!forceReload && _loadedFromStore && _current != null && connectionFactory == null && customJsonPath == null)
                    return _current.Clone();
            }

            CenterProfile? loaded = TryLoadFromSql(connectionFactory ?? Database.GetConnection);
            loaded ??= TryLoadFromJson(string.IsNullOrWhiteSpace(customJsonPath) ? GetDefaultProfileFilePath() : customJsonPath);
            loaded ??= CenterProfile.CreateDefault();

            var normalized = Normalize(loaded);
            if (connectionFactory == null && customJsonPath == null)
            {
                lock (SyncRoot)
                {
                    _current = normalized;
                    _loadedFromStore = true;
                }
            }

            return normalized.Clone();
        }

        public static bool Validate(CenterProfile profile, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (profile == null)
            {
                errorMessage = "Dữ liệu cấu hình quán không hợp lệ.";
                return false;
            }

            string name = (profile.CenterName ?? string.Empty).Trim();
            if (name.Length == 0 || name.Length > 100)
            {
                errorMessage = "Tên phòng máy không được để trống và tối đa 100 ký tự.";
                return false;
            }

            if ((profile.BranchName ?? string.Empty).Trim().Length > 100)
            {
                errorMessage = "Tên chi nhánh / cơ sở tối đa 100 ký tự.";
                return false;
            }

            if ((profile.Address ?? string.Empty).Trim().Length > 200)
            {
                errorMessage = "Địa chỉ phòng máy tối đa 200 ký tự.";
                return false;
            }

            if ((profile.Hotline ?? string.Empty).Trim().Length > 30)
            {
                errorMessage = "Số hotline tối đa 30 ký tự.";
                return false;
            }

            string bin = (profile.BankBin ?? string.Empty).Trim();
            if (bin.Length > 0 && (bin.Length != 6 || !bin.All(char.IsDigit)))
            {
                errorMessage = "Mã BIN ngân hàng VietQR phải gồm đúng 6 chữ số (ví dụ: 970422).";
                return false;
            }

            string acct = (profile.BankAccountNumber ?? string.Empty).Trim();
            if (acct.Length > 30 || (acct.Length > 0 && !acct.All(c => char.IsLetterOrDigit(c))))
            {
                errorMessage = "Số tài khoản ngân hàng chỉ chứa chữ/số và tối đa 30 ký tự.";
                return false;
            }

            if (!IsValidOptionalHttpUrl(profile.ZaloGroupUrl))
            {
                errorMessage = "Liên kết nhóm Zalo phải bắt đầu bằng http:// hoặc https:// (hoặc để trống).";
                return false;
            }

            if (!IsValidOptionalHttpUrl(profile.FanpageUrl))
            {
                errorMessage = "Liên kết Fanpage phải bắt đầu bằng http:// hoặc https:// (hoặc để trống).";
                return false;
            }

            if (profile.DefaultVatPercent < 0m || profile.DefaultVatPercent > 20m)
            {
                errorMessage = "Thuế GTGT (VAT) mặc định phải nằm trong khoảng 0% đến 20%.";
                return false;
            }

            if (profile.HappyHourStartHour < 0 || profile.HappyHourStartHour > 23 ||
                profile.HappyHourEndHour < 0 || profile.HappyHourEndHour > 23)
            {
                errorMessage = "Khung giờ Happy Hours phải nằm trong khoảng từ 0 đến 23 giờ.";
                return false;
            }

            if (profile.HappyHourDiscountPercent < 0m || profile.HappyHourDiscountPercent > 90m)
            {
                errorMessage = "Tỷ lệ giảm giá Happy Hours phải nằm trong khoảng 0% đến 90%.";
                return false;
            }

            return true;
        }

        public static bool Save(
            CenterProfile profile,
            out string errorMessage,
            Func<SqlConnection>? connectionFactory = null,
            string? customJsonPath = null)
        {
            if (!Validate(profile, out errorMessage))
                return false;

            var normalized = Normalize(profile);
            bool savedSql = TrySaveToSql(normalized, connectionFactory ?? Database.GetConnection);
            bool savedJson = TrySaveToJson(normalized, string.IsNullOrWhiteSpace(customJsonPath) ? GetDefaultProfileFilePath() : customJsonPath);

            if (!savedSql && !savedJson)
            {
                errorMessage = "Không thể lưu cấu hình phòng máy vào SQL Server hoặc tệp cục bộ.";
                return false;
            }

            if (connectionFactory == null && customJsonPath == null)
            {
                lock (SyncRoot)
                {
                    _current = normalized;
                    _loadedFromStore = true;
                }
                RaiseProfileChanged(normalized);
            }

            GamingCenterManagementSystem.DAL.DBAuditLog.RecordSafe(
                AuditActionType.SettingsChanged,
                $"Cập nhật cài đặt quán '{normalized.DisplayCenterName}' | VAT: {normalized.DefaultVatPercent:0.##}% | {normalized.HappyHourSummary} | Ngân hàng: {normalized.BankName}",
                targetEntity: "CenterSettings",
                targetId: "1",
                severity: "Warning",
                connectionFactory: connectionFactory ?? Database.GetConnection);

            errorMessage = savedSql
                ? string.Empty
                : "Đã lưu cấu hình cục bộ (SQL Server hiện ngoại tuyến; sẽ tự đồng bộ khi kết nối lại).";
            return true;
        }

        public static bool IsValidOptionalHttpUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return true;

            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri))
                return false;

            return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
        }

        private static CenterProfile Normalize(CenterProfile p) => new()
        {
            CenterName = string.IsNullOrWhiteSpace(p.CenterName) ? "Cyber Gaming Center" : p.CenterName.Trim(),
            BranchName = (p.BranchName ?? string.Empty).Trim(),
            Address = (p.Address ?? string.Empty).Trim(),
            Hotline = (p.Hotline ?? string.Empty).Trim(),
            BankBin = string.IsNullOrWhiteSpace(p.BankBin) ? "970422" : p.BankBin.Trim(),
            BankName = string.IsNullOrWhiteSpace(p.BankName) ? "MBBank" : p.BankName.Trim(),
            BankAccountNumber = (p.BankAccountNumber ?? string.Empty).Trim(),
            BankAccountName = string.IsNullOrWhiteSpace(p.BankAccountName)
                ? (string.IsNullOrWhiteSpace(p.CenterName) ? "CYBER GAMING CENTER" : p.CenterName.Trim().ToUpperInvariant())
                : p.BankAccountName.Trim().ToUpperInvariant(),
            ZaloGroupUrl = (p.ZaloGroupUrl ?? string.Empty).Trim(),
            FanpageUrl = (p.FanpageUrl ?? string.Empty).Trim(),
            DefaultVatPercent = Math.Clamp(decimal.Round(p.DefaultVatPercent, 2), 0m, 20m),
            HappyHourEnabled = p.HappyHourEnabled,
            HappyHourStartHour = Math.Clamp(p.HappyHourStartHour, 0, 23),
            HappyHourEndHour = Math.Clamp(p.HappyHourEndHour, 0, 23),
            HappyHourDiscountPercent = Math.Clamp(decimal.Round(p.HappyHourDiscountPercent, 2), 0m, 90m)
        };

        private static void EnsureCenterSettingsTable(SqlConnection conn)
        {
            const string ddl = """
                IF OBJECT_ID('dbo.CenterSettings', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.CenterSettings (
                        SettingId INT PRIMARY KEY CHECK (SettingId = 1),
                        CenterName NVARCHAR(100) NOT NULL,
                        BranchName NVARCHAR(100) NULL,
                        Address NVARCHAR(200) NULL,
                        Hotline NVARCHAR(30) NULL,
                        BankBin VARCHAR(10) NOT NULL DEFAULT '970422',
                        BankName NVARCHAR(50) NOT NULL DEFAULT N'MBBank',
                        BankAccountNumber VARCHAR(30) NULL,
                        BankAccountName NVARCHAR(100) NULL,
                        ZaloGroupUrl NVARCHAR(255) NULL,
                        FanpageUrl NVARCHAR(255) NULL,
                        DefaultVatPercent DECIMAL(5,2) NOT NULL DEFAULT 8.00 CHECK (DefaultVatPercent >= 0 AND DefaultVatPercent <= 20),
                        HappyHourEnabled BIT NOT NULL DEFAULT 1,
                        HappyHourStartHour INT NOT NULL DEFAULT 23 CHECK (HappyHourStartHour >= 0 AND HappyHourStartHour <= 23),
                        HappyHourEndHour INT NOT NULL DEFAULT 11 CHECK (HappyHourEndHour >= 0 AND HappyHourEndHour <= 23),
                        HappyHourDiscountPercent DECIMAL(5,2) NOT NULL DEFAULT 40.00 CHECK (HappyHourDiscountPercent >= 0 AND HappyHourDiscountPercent <= 90),
                        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
                    );
                END
                """;
            using var cmd = new SqlCommand(ddl, conn);
            cmd.ExecuteNonQuery();
        }

        private static CenterProfile? TryLoadFromSql(Func<SqlConnection> connectionFactory)
        {
            try
            {
                using var conn = connectionFactory();
                conn.Open();

                const string existsSql = "SELECT CASE WHEN OBJECT_ID('dbo.CenterSettings', 'U') IS NOT NULL THEN 1 ELSE 0 END";
                using (var checkCmd = new SqlCommand(existsSql, conn))
                {
                    object? exists = checkCmd.ExecuteScalar();
                    if (exists == null || exists == DBNull.Value || Convert.ToInt32(exists, CultureInfo.InvariantCulture) != 1)
                        return null;
                }

                const string sql = """
                    SELECT TOP 1 CenterName, BranchName, Address, Hotline,
                           BankBin, BankName, BankAccountNumber, BankAccountName,
                           ZaloGroupUrl, FanpageUrl, DefaultVatPercent,
                           HappyHourEnabled, HappyHourStartHour, HappyHourEndHour, HappyHourDiscountPercent
                    FROM dbo.CenterSettings
                    WHERE SettingId = 1;
                    """;
                using var cmd = new SqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                if (!reader.Read())
                    return null;

                return new CenterProfile
                {
                    CenterName = reader.IsDBNull(0) ? "Cyber Gaming Center" : reader.GetString(0),
                    BranchName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    Address = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    Hotline = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                    BankBin = reader.IsDBNull(4) ? "970422" : reader.GetString(4),
                    BankName = reader.IsDBNull(5) ? "MBBank" : reader.GetString(5),
                    BankAccountNumber = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                    BankAccountName = reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                    ZaloGroupUrl = reader.IsDBNull(8) ? string.Empty : reader.GetString(8),
                    FanpageUrl = reader.IsDBNull(9) ? string.Empty : reader.GetString(9),
                    DefaultVatPercent = reader.IsDBNull(10) ? 8m : reader.GetDecimal(10),
                    HappyHourEnabled = reader.IsDBNull(11) || reader.GetBoolean(11),
                    HappyHourStartHour = reader.IsDBNull(12) ? 23 : reader.GetInt32(12),
                    HappyHourEndHour = reader.IsDBNull(13) ? 11 : reader.GetInt32(13),
                    HappyHourDiscountPercent = reader.IsDBNull(14) ? 40m : reader.GetDecimal(14)
                };
            }
            catch
            {
                return null;
            }
        }

        private static bool TrySaveToSql(CenterProfile profile, Func<SqlConnection> connectionFactory)
        {
            try
            {
                using var conn = connectionFactory();
                conn.Open();
                EnsureCenterSettingsTable(conn);

                const string sql = """
                    IF EXISTS (SELECT 1 FROM dbo.CenterSettings WHERE SettingId = 1)
                        UPDATE dbo.CenterSettings
                        SET CenterName = @CenterName,
                            BranchName = @BranchName,
                            Address = @Address,
                            Hotline = @Hotline,
                            BankBin = @BankBin,
                            BankName = @BankName,
                            BankAccountNumber = @BankAccountNumber,
                            BankAccountName = @BankAccountName,
                            ZaloGroupUrl = @ZaloGroupUrl,
                            FanpageUrl = @FanpageUrl,
                            DefaultVatPercent = @DefaultVatPercent,
                            HappyHourEnabled = @HappyHourEnabled,
                            HappyHourStartHour = @HappyHourStartHour,
                            HappyHourEndHour = @HappyHourEndHour,
                            HappyHourDiscountPercent = @HappyHourDiscountPercent,
                            UpdatedAt = GETDATE()
                        WHERE SettingId = 1;
                    ELSE
                        INSERT INTO dbo.CenterSettings (
                            SettingId, CenterName, BranchName, Address, Hotline,
                            BankBin, BankName, BankAccountNumber, BankAccountName,
                            ZaloGroupUrl, FanpageUrl, DefaultVatPercent,
                            HappyHourEnabled, HappyHourStartHour, HappyHourEndHour, HappyHourDiscountPercent, UpdatedAt
                        )
                        VALUES (
                            1, @CenterName, @BranchName, @Address, @Hotline,
                            @BankBin, @BankName, @BankAccountNumber, @BankAccountName,
                            @ZaloGroupUrl, @FanpageUrl, @DefaultVatPercent,
                            @HappyHourEnabled, @HappyHourStartHour, @HappyHourEndHour, @HappyHourDiscountPercent, GETDATE()
                        );
                    """;

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@CenterName", SqlDbType.NVarChar, 100).Value = profile.CenterName;
                cmd.Parameters.Add("@BranchName", SqlDbType.NVarChar, 100).Value = string.IsNullOrEmpty(profile.BranchName) ? DBNull.Value : profile.BranchName;
                cmd.Parameters.Add("@Address", SqlDbType.NVarChar, 200).Value = string.IsNullOrEmpty(profile.Address) ? DBNull.Value : profile.Address;
                cmd.Parameters.Add("@Hotline", SqlDbType.NVarChar, 30).Value = string.IsNullOrEmpty(profile.Hotline) ? DBNull.Value : profile.Hotline;
                cmd.Parameters.Add("@BankBin", SqlDbType.VarChar, 10).Value = profile.BankBin;
                cmd.Parameters.Add("@BankName", SqlDbType.NVarChar, 50).Value = profile.BankName;
                cmd.Parameters.Add("@BankAccountNumber", SqlDbType.VarChar, 30).Value = string.IsNullOrEmpty(profile.BankAccountNumber) ? DBNull.Value : profile.BankAccountNumber;
                cmd.Parameters.Add("@BankAccountName", SqlDbType.NVarChar, 100).Value = string.IsNullOrEmpty(profile.BankAccountName) ? DBNull.Value : profile.BankAccountName;
                cmd.Parameters.Add("@ZaloGroupUrl", SqlDbType.NVarChar, 255).Value = string.IsNullOrEmpty(profile.ZaloGroupUrl) ? DBNull.Value : profile.ZaloGroupUrl;
                cmd.Parameters.Add("@FanpageUrl", SqlDbType.NVarChar, 255).Value = string.IsNullOrEmpty(profile.FanpageUrl) ? DBNull.Value : profile.FanpageUrl;

                var vatParam = cmd.Parameters.Add("@DefaultVatPercent", SqlDbType.Decimal);
                vatParam.Precision = 5;
                vatParam.Scale = 2;
                vatParam.Value = profile.DefaultVatPercent;

                cmd.Parameters.Add("@HappyHourEnabled", SqlDbType.Bit).Value = profile.HappyHourEnabled;
                cmd.Parameters.Add("@HappyHourStartHour", SqlDbType.Int).Value = profile.HappyHourStartHour;
                cmd.Parameters.Add("@HappyHourEndHour", SqlDbType.Int).Value = profile.HappyHourEndHour;

                var discParam = cmd.Parameters.Add("@HappyHourDiscountPercent", SqlDbType.Decimal);
                discParam.Precision = 5;
                discParam.Scale = 2;
                discParam.Value = profile.HappyHourDiscountPercent;

                cmd.ExecuteNonQuery();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static CenterProfile? TryLoadFromJson(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                    return null;

                return JsonSerializer.Deserialize<CenterProfile>(json);
            }
            catch
            {
                return null;
            }
        }

        private static bool TrySaveToJson(CenterProfile profile, string path)
        {
            try
            {
                string? dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonSerializer.Serialize(profile, JsonOptions);
                File.WriteAllText(path, json);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void RaiseProfileChanged(CenterProfile profile)
        {
            try
            {
                OnProfileChanged?.Invoke(profile.Clone());
            }
            catch
            {
                // Ignore subscriber UI errors
            }
        }
    }
}
