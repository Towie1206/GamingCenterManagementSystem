using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using GamingCenterManagementSystem.Models;
using GamingCenterManagementSystem.OOP;

namespace GamingCenterManagementSystem.DAL
{
    public class DBStation : IRepository<ComputerStation>
    {
        private const decimal MaxZonePrice = 9999999999999999.99m;

        private static readonly List<StationZone> _fallbackZones = new()
        {
            new StationZone { ZoneId = 1, ZoneName = "Standard Zone", BasePricePerHour = 10000, Description = "CPU i5-14400 | ASUS TUF B760 | 32GB DDR5-6400 | ASUS Dual RTX 4060Ti 8GB | Acer 27\" IPS 2K 240Hz | XM1R | FL GP 108 | Somic G936 Pro | Pulsar" },
            new StationZone { ZoneId = 2, ZoneName = "Master Zone", BasePricePerHour = 13000, Description = "CPU i7-14700 | ASUS TUF B760 | 64GB DDR5-6400 | ASUS TUF 4070Ti Super 16GB | AOC 27\" IPS 2K 400Hz | OP1 | DareU EK108RT | HyperX Cloud 2 | FBB Japan" },
            new StationZone { ZoneId = 3, ZoneName = "Maximum Zone", BasePricePerHour = 15000, Description = "CPU AMD 9800X3D | ASUS TUF B850 | 64GB DDR5-6400 CL30 | ASUS TUF 4070Ti Super 16GB | Acer 24\" 0.1ms 540Hz | Razer DA V3 8K | DrunkDeer A75 Pro | Cloud 2" }
        };

        private static readonly List<ComputerStation> _fallbackStations = new()
        {
            // Dàn Standard (Zone 1 - 10K/h)
            new ComputerStation { StationId = 1, StationName = "PC-01", ZoneId = 1, IpAddress = "192.168.1.101", Status = "Available" },
            new ComputerStation { StationId = 2, StationName = "PC-02", ZoneId = 1, IpAddress = "192.168.1.102", Status = "Available" },
            new ComputerStation { StationId = 3, StationName = "PC-03", ZoneId = 1, IpAddress = "192.168.1.103", Status = "Available" },
            new ComputerStation { StationId = 4, StationName = "PC-04", ZoneId = 1, IpAddress = "192.168.1.104", Status = "Available" },
            new ComputerStation { StationId = 5, StationName = "PC-05", ZoneId = 1, IpAddress = "192.168.1.105", Status = "Available" },
            new ComputerStation { StationId = 6, StationName = "PC-06", ZoneId = 1, IpAddress = "192.168.1.106", Status = "Available" },
            new ComputerStation { StationId = 7, StationName = "PC-07", ZoneId = 1, IpAddress = "192.168.1.107", Status = "Available" },
            new ComputerStation { StationId = 8, StationName = "PC-08", ZoneId = 1, IpAddress = "192.168.1.108", Status = "Available" },
            new ComputerStation { StationId = 9, StationName = "PC-09", ZoneId = 1, IpAddress = "192.168.1.109", Status = "Available" },
            new ComputerStation { StationId = 10, StationName = "PC-10", ZoneId = 1, IpAddress = "192.168.1.110", Status = "Available" },
            // Dàn Master (Zone 2 - 13K/h)
            new ComputerStation { StationId = 11, StationName = "PC-11", ZoneId = 2, IpAddress = "192.168.1.111", Status = "Available" },
            new ComputerStation { StationId = 12, StationName = "PC-12", ZoneId = 2, IpAddress = "192.168.1.112", Status = "Available" },
            new ComputerStation { StationId = 13, StationName = "PC-13", ZoneId = 2, IpAddress = "192.168.1.113", Status = "Available" },
            new ComputerStation { StationId = 14, StationName = "PC-14", ZoneId = 2, IpAddress = "192.168.1.114", Status = "Available" },
            new ComputerStation { StationId = 15, StationName = "PC-15", ZoneId = 2, IpAddress = "192.168.1.115", Status = "Available" },
            new ComputerStation { StationId = 16, StationName = "PC-16", ZoneId = 2, IpAddress = "192.168.1.116", Status = "Available" },
            new ComputerStation { StationId = 17, StationName = "PC-17", ZoneId = 2, IpAddress = "192.168.1.117", Status = "Available" },
            new ComputerStation { StationId = 18, StationName = "PC-18", ZoneId = 2, IpAddress = "192.168.1.118", Status = "Available" },
            new ComputerStation { StationId = 19, StationName = "PC-19", ZoneId = 2, IpAddress = "192.168.1.119", Status = "Available" },
            new ComputerStation { StationId = 20, StationName = "PC-20", ZoneId = 2, IpAddress = "192.168.1.120", Status = "Available" },
            // Dàn Maximum (Zone 3 - 15K/h)
            new ComputerStation { StationId = 21, StationName = "PC-21", ZoneId = 3, IpAddress = "192.168.1.121", Status = "Available" },
            new ComputerStation { StationId = 22, StationName = "PC-22", ZoneId = 3, IpAddress = "192.168.1.122", Status = "Available" },
            new ComputerStation { StationId = 23, StationName = "PC-23", ZoneId = 3, IpAddress = "192.168.1.123", Status = "Available" },
            new ComputerStation { StationId = 24, StationName = "PC-24", ZoneId = 3, IpAddress = "192.168.1.124", Status = "Available" },
            new ComputerStation { StationId = 25, StationName = "PC-25", ZoneId = 3, IpAddress = "192.168.1.125", Status = "Available" },
            new ComputerStation { StationId = 26, StationName = "PC-26", ZoneId = 3, IpAddress = "192.168.1.126", Status = "Available" },
            new ComputerStation { StationId = 27, StationName = "PC-27", ZoneId = 3, IpAddress = "192.168.1.127", Status = "Available" },
            new ComputerStation { StationId = 28, StationName = "PC-28", ZoneId = 3, IpAddress = "192.168.1.128", Status = "Available" },
            new ComputerStation { StationId = 29, StationName = "PC-29", ZoneId = 3, IpAddress = "192.168.1.129", Status = "Available" },
            new ComputerStation { StationId = 30, StationName = "PC-30", ZoneId = 3, IpAddress = "192.168.1.130", Status = "Available" }
        };

        /// <summary>
        /// Lấy toàn bộ danh sách máy trạm trong phòng máy, có hỗ trợ cơ chế Fallback Offline.
        /// </summary>
        public List<ComputerStation> GetAll()
        {
            List<ComputerStation> list = new List<ComputerStation>();
            bool opened = false;

            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string sql = "SELECT StationId, StationName, ZoneId, IpAddress, Status FROM dbo.ComputerStation ORDER BY StationId";
                using SqlCommand cmd = new SqlCommand(sql, conn);
                using SqlDataReader reader = cmd.ExecuteReader();

                while (reader.Read())
                {
                    list.Add(new ComputerStation
                    {
                        StationId = reader.GetInt32(0),
                        StationName = reader.GetString(1),
                        ZoneId = reader.GetInt32(2),
                        IpAddress = reader.GetString(3),
                        Status = reader.GetString(4)
                    });
                }
                return list;
            }
            catch when (!opened)
            {
                return new List<ComputerStation>(_fallbackStations);
            }
        }

        /// <summary>
        /// Lấy danh mục các khu vực phòng máy (Thường, VIP, Thi Đấu) kèm bảng giá giờ chơi.
        /// </summary>
        public List<StationZone> GetAllZones()
        {
            List<StationZone> list = new List<StationZone>();
            bool opened = false;

            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string sql = "SELECT ZoneId, ZoneName, BasePricePerHour, Description FROM dbo.StationZone ORDER BY ZoneId";
                using SqlCommand cmd = new SqlCommand(sql, conn);
                using SqlDataReader reader = cmd.ExecuteReader();

                while (reader.Read())
                {
                    list.Add(new StationZone
                    {
                        ZoneId = reader.GetInt32(0),
                        ZoneName = reader.GetString(1),
                        BasePricePerHour = reader.GetDecimal(2),
                        Description = reader.IsDBNull(3) ? null : reader.GetString(3)
                    });
                }
                return list;
            }
            catch when (!opened)
            {
                return new List<StationZone>(_fallbackZones);
            }
        }

        public ComputerStation? GetById(int id)
        {
            bool opened = false;

            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string sql = "SELECT StationId, StationName, ZoneId, IpAddress, Status FROM dbo.ComputerStation WHERE StationId = @StationId";
                using SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@StationId", SqlDbType.Int).Value = id;

                using SqlDataReader reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return new ComputerStation
                    {
                        StationId = reader.GetInt32(0),
                        StationName = reader.GetString(1),
                        ZoneId = reader.GetInt32(2),
                        IpAddress = reader.GetString(3),
                        Status = reader.GetString(4)
                    };
                }
                return null;
            }
            catch when (!opened)
            {
                return _fallbackStations.Find(s => s.StationId == id);
            }
        }

        public bool IsStationNameExists(string stationName, int excludeStationId = 0)
        {
            string trimmedName = stationName.Trim();
            bool opened = false;

            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string sql = @"SELECT COUNT(1)
                               FROM dbo.ComputerStation
                               WHERE LOWER(LTRIM(RTRIM(StationName))) = LOWER(LTRIM(RTRIM(@StationName)))
                                 AND StationId <> @ExcludeId";

                using SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@StationName", SqlDbType.NVarChar, 50).Value = trimmedName;
                cmd.Parameters.Add("@ExcludeId", SqlDbType.Int).Value = excludeStationId;

                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
            catch when (!opened)
            {
                return _fallbackStations.Any(s =>
                    s.StationId != excludeStationId &&
                    s.StationName.Trim().Equals(trimmedName, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Thêm mới một máy trạm vào CSDL với trạng thái mặc định Available.
        /// </summary>
        public bool Add(ComputerStation entity)
        {
            bool opened = false;

            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string sql = @"INSERT INTO dbo.ComputerStation (StationName, ZoneId, IpAddress, Status)
                               VALUES (@Name, @ZoneId, @Ip, @Status)";

                using SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 50).Value = entity.StationName.Trim();
                cmd.Parameters.Add("@ZoneId", SqlDbType.Int).Value = entity.ZoneId;
                cmd.Parameters.Add("@Ip", SqlDbType.VarChar, 45).Value = entity.IpAddress.Trim();
                cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 30).Value = entity.Status;

                return cmd.ExecuteNonQuery() > 0;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException("A station with this name already exists in the database.", ex);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("The selected zone is invalid or does not exist.", ex);
            }
            catch when (!opened)
            {
                entity.StationId = _fallbackStations.Count > 0 ? _fallbackStations[^1].StationId + 1 : 1;
                _fallbackStations.Add(entity);
                return true;
            }
        }

        public bool Update(ComputerStation entity)
        {
            bool opened = false;

            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string sql = @"UPDATE dbo.ComputerStation
                               SET StationName = @Name, ZoneId = @ZoneId, IpAddress = @Ip, Status = @Status
                               WHERE StationId = @Id";

                using SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 50).Value = entity.StationName.Trim();
                cmd.Parameters.Add("@ZoneId", SqlDbType.Int).Value = entity.ZoneId;
                cmd.Parameters.Add("@Ip", SqlDbType.VarChar, 45).Value = entity.IpAddress.Trim();
                cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 30).Value = entity.Status;
                cmd.Parameters.Add("@Id", SqlDbType.Int).Value = entity.StationId;

                return cmd.ExecuteNonQuery() > 0;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException("This station name is already used by another station in the database.", ex);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("Invalid zone or status value.", ex);
            }
            catch when (!opened)
            {
                var idx = _fallbackStations.FindIndex(s => s.StationId == entity.StationId);
                if (idx >= 0)
                {
                    _fallbackStations[idx].StationName = entity.StationName;
                    _fallbackStations[idx].ZoneId = entity.ZoneId;
                    _fallbackStations[idx].IpAddress = entity.IpAddress;
                    _fallbackStations[idx].Status = entity.Status;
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
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string sql = "DELETE FROM dbo.ComputerStation WHERE StationId = @Id";
                using SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;

                return cmd.ExecuteNonQuery() > 0;
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("Cannot delete this station because it is referenced by existing gaming sessions or tournament records.", ex);
            }
            catch when (!opened)
            {
                return _fallbackStations.RemoveAll(s => s.StationId == id) > 0;
            }
        }

        public bool UpdateStatus(int stationId, string status)
        {
            bool opened = false;

            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string sql = "UPDATE dbo.ComputerStation SET Status = @Status WHERE StationId = @Id";
                using SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 30).Value = status;
                cmd.Parameters.Add("@Id", SqlDbType.Int).Value = stationId;

                return cmd.ExecuteNonQuery() > 0;
            }
            catch when (!opened)
            {
                var station = _fallbackStations.Find(s => s.StationId == stationId);
                if (station != null)
                {
                    station.Status = status;
                    return true;
                }
                return false;
            }
        }

        public static List<ComputerStation> GetFallbackStationsSnapshot()
        {
            return new List<ComputerStation>(_fallbackStations);
        }

        public static void UpdateMultipleStatusesFallback(IEnumerable<int> stationIds, string status)
        {
            var idSet = new HashSet<int>(stationIds);
            foreach (var s in _fallbackStations)
            {
                if (idSet.Contains(s.StationId))
                {
                    s.Status = status;
                }
            }
        }

        // =========================================================================
        // NHIỆM VỤ 1: CRUD QUẢN LÝ KHU VỰC (StationZone)
        // =========================================================================
        private static bool ValidateZoneData(StationZone zone, out string cleanName, out string? cleanDescription, out string errorMessage)
        {
            cleanName = zone.ZoneName?.Trim() ?? string.Empty;
            cleanDescription = string.IsNullOrWhiteSpace(zone.Description) ? null : zone.Description.Trim();
            errorMessage = string.Empty;

            if (string.IsNullOrEmpty(cleanName) || cleanName.Length > 50)
            {
                errorMessage = "Zone name is required and must be 50 characters or fewer.";
                return false;
            }

            if (zone.BasePricePerHour <= 0m || zone.BasePricePerHour > MaxZonePrice || decimal.Round(zone.BasePricePerHour, 2) != zone.BasePricePerHour)
            {
                errorMessage = "Hourly rate must be greater than 0, within system limits, and have at most 2 decimal places.";
                return false;
            }

            if (cleanDescription != null && cleanDescription.Length > 255)
            {
                errorMessage = "Zone description must not exceed 255 characters.";
                return false;
            }

            return true;
        }

        public bool AddZone(StationZone zone, out string errorMessage)
        {
            if (!ValidateZoneData(zone, out string cleanName, out string? cleanDescription, out errorMessage))
            {
                return false;
            }

            bool opened = false;
            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string checkSql = @"SELECT COUNT(1)
                                    FROM dbo.StationZone
                                    WHERE LOWER(LTRIM(RTRIM(ZoneName))) = LOWER(LTRIM(RTRIM(@ZoneName)))";

                using (SqlCommand checkCmd = new SqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.Add("@ZoneName", SqlDbType.NVarChar, 50).Value = cleanName;
                    if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                    {
                        errorMessage = "Zone name already exists.";
                        return false;
                    }
                }

                string insertSql = @"INSERT INTO dbo.StationZone (ZoneName, BasePricePerHour, Description)
                                     OUTPUT INSERTED.ZoneId
                                     VALUES (@ZoneName, @BasePricePerHour, @Description)";

                using SqlCommand insertCmd = new SqlCommand(insertSql, conn);
                insertCmd.Parameters.Add("@ZoneName", SqlDbType.NVarChar, 50).Value = cleanName;

                var pPrice = insertCmd.Parameters.Add("@BasePricePerHour", SqlDbType.Decimal);
                pPrice.Precision = 18;
                pPrice.Scale = 2;
                pPrice.Value = zone.BasePricePerHour;

                insertCmd.Parameters.Add("@Description", SqlDbType.NVarChar, 255).Value = (object?)cleanDescription ?? DBNull.Value;

                object? newId = insertCmd.ExecuteScalar();
                if (newId != null && newId != DBNull.Value)
                {
                    zone.ZoneId = Convert.ToInt32(newId);
                    zone.ZoneName = cleanName;
                    zone.Description = cleanDescription;
                    DBAuditLog.RecordSafe(
                        AuditActionType.PricingChanged,
                        $"Added station zone '{cleanName}' — rate {zone.BasePricePerHour:N0} VND/h",
                        targetEntity: "StationZone",
                        targetId: zone.ZoneId.ToString(),
                        severity: "Warning");
                    return true;
                }

                errorMessage = "Unable to add the new zone to the database.";
                return false;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                errorMessage = "Zone name already exists.";
                return false;
            }
            catch (Exception ex) when (opened)
            {
                errorMessage = $"Database error while adding zone: {ex.Message}";
                return false;
            }
            catch when (!opened)
            {
                if (_fallbackZones.Any(z => z.ZoneName.Trim().Equals(cleanName, StringComparison.OrdinalIgnoreCase)))
                {
                    errorMessage = "Zone name already exists.";
                    return false;
                }

                zone.ZoneId = _fallbackZones.Count > 0 ? _fallbackZones.Max(z => z.ZoneId) + 1 : 1;
                zone.ZoneName = cleanName;
                zone.Description = cleanDescription;
                _fallbackZones.Add(zone);
                return true;
            }
        }

        public bool UpdateZone(StationZone zone, out string errorMessage)
        {
            if (zone.ZoneId <= 0)
            {
                errorMessage = "Invalid zone ID.";
                return false;
            }

            if (!ValidateZoneData(zone, out string cleanName, out string? cleanDescription, out errorMessage))
            {
                return false;
            }

            bool opened = false;
            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string checkSql = @"SELECT COUNT(1)
                                    FROM dbo.StationZone
                                    WHERE LOWER(LTRIM(RTRIM(ZoneName))) = LOWER(LTRIM(RTRIM(@ZoneName)))
                                      AND ZoneId <> @ZoneId";

                using (SqlCommand checkCmd = new SqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.Add("@ZoneName", SqlDbType.NVarChar, 50).Value = cleanName;
                    checkCmd.Parameters.Add("@ZoneId", SqlDbType.Int).Value = zone.ZoneId;
                    if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                    {
                        errorMessage = "This zone name is already used by another zone.";
                        return false;
                    }
                }

                string updateSql = @"UPDATE dbo.StationZone
                                     SET ZoneName = @ZoneName,
                                         BasePricePerHour = @BasePricePerHour,
                                         Description = @Description
                                     WHERE ZoneId = @ZoneId";

                using SqlCommand updateCmd = new SqlCommand(updateSql, conn);
                updateCmd.Parameters.Add("@ZoneName", SqlDbType.NVarChar, 50).Value = cleanName;

                var pPrice = updateCmd.Parameters.Add("@BasePricePerHour", SqlDbType.Decimal);
                pPrice.Precision = 18;
                pPrice.Scale = 2;
                pPrice.Value = zone.BasePricePerHour;

                updateCmd.Parameters.Add("@Description", SqlDbType.NVarChar, 255).Value = (object?)cleanDescription ?? DBNull.Value;
                updateCmd.Parameters.Add("@ZoneId", SqlDbType.Int).Value = zone.ZoneId;

                if (updateCmd.ExecuteNonQuery() > 0)
                {
                    zone.ZoneName = cleanName;
                    zone.Description = cleanDescription;
                    DBAuditLog.RecordSafe(
                        AuditActionType.PricingChanged,
                        $"Updated zone #{zone.ZoneId} '{cleanName}' — new rate {zone.BasePricePerHour:N0} VND/h",
                        targetEntity: "StationZone",
                        targetId: zone.ZoneId.ToString(),
                        severity: "Warning");
                    return true;
                }

                errorMessage = "The zone to update was not found.";
                return false;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                errorMessage = "This zone name is already used by another zone.";
                return false;
            }
            catch (Exception ex) when (opened)
            {
                errorMessage = $"Database error while updating zone: {ex.Message}";
                return false;
            }
            catch when (!opened)
            {
                if (_fallbackZones.Any(z => z.ZoneId != zone.ZoneId && z.ZoneName.Trim().Equals(cleanName, StringComparison.OrdinalIgnoreCase)))
                {
                    errorMessage = "This zone name is already used by another zone.";
                    return false;
                }

                var existing = _fallbackZones.FirstOrDefault(z => z.ZoneId == zone.ZoneId);
                if (existing == null)
                {
                    errorMessage = "The zone to update was not found.";
                    return false;
                }

                existing.ZoneName = cleanName;
                existing.BasePricePerHour = zone.BasePricePerHour;
                existing.Description = cleanDescription;
                return true;
            }
        }

        public bool DeleteZone(int zoneId, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (zoneId <= 0)
            {
                errorMessage = "Invalid zone ID.";
                return false;
            }

            bool opened = false;
            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                string checkSql = "SELECT COUNT(1) FROM dbo.ComputerStation WHERE ZoneId = @ZoneId";
                using (SqlCommand checkCmd = new SqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.Add("@ZoneId", SqlDbType.Int).Value = zoneId;
                    if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                    {
                        errorMessage = "Cannot delete a zone that still has stations assigned. Please move its stations to another zone first.";
                        return false;
                    }
                }

                string deleteSql = "DELETE FROM dbo.StationZone WHERE ZoneId = @ZoneId";
                using SqlCommand deleteCmd = new SqlCommand(deleteSql, conn);
                deleteCmd.Parameters.Add("@ZoneId", SqlDbType.Int).Value = zoneId;

                if (deleteCmd.ExecuteNonQuery() > 0)
                {
                    DBAuditLog.RecordSafe(
                        AuditActionType.PricingChanged,
                        $"Deleted station zone #{zoneId}",
                        targetEntity: "StationZone",
                        targetId: zoneId.ToString(),
                        severity: "Warning");
                    return true;
                }

                errorMessage = "The zone to delete was not found.";
                return false;
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                errorMessage = "Cannot delete a zone that still has stations assigned. Please move its stations to another zone first.";
                return false;
            }
            catch (Exception ex) when (opened)
            {
                errorMessage = $"Database error while deleting zone: {ex.Message}";
                return false;
            }
            catch when (!opened)
            {
                if (_fallbackStations.Any(s => s.ZoneId == zoneId))
                {
                    errorMessage = "Cannot delete a zone that still has stations assigned. Please move its stations to another zone first.";
                    return false;
                }

                if (_fallbackZones.RemoveAll(z => z.ZoneId == zoneId) > 0)
                {
                    return true;
                }

                errorMessage = "The zone to delete was not found.";
                return false;
            }
        }

        // =========================================================================
        // NHIỆM VỤ 3: CHUYỂN MÁY ĐANG CHƠI AN TOÀN VỚI SQL TRANSACTION
        // =========================================================================
        /// <summary>
        /// Thực hiện chuyển máy trạm an toàn trong SqlTransaction khi khách đang chơi.
        /// </summary>
        public bool TransferStation(int sourceStationId, int targetStationId, out string errorMessage)        
        {
            errorMessage = string.Empty;

            if (sourceStationId <= 0 || targetStationId <= 0 || sourceStationId == targetStationId)
            {
                errorMessage = "Source and target stations are invalid or identical.";
                return false;
            }

            bool opened = false;
            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;

                using SqlTransaction trans = conn.BeginTransaction();
                try
                {
                    // 1. Khóa và kiểm tra máy nguồn
                    string sourceStatus;
                    string sourceName;
                    string sqlSource = @"SELECT StationName, Status
                                         FROM dbo.ComputerStation WITH (UPDLOCK, HOLDLOCK)
                                         WHERE StationId = @SourceId";

                    using (SqlCommand cmdSource = new SqlCommand(sqlSource, conn, trans))
                    {
                        cmdSource.Parameters.Add("@SourceId", SqlDbType.Int).Value = sourceStationId;
                        using SqlDataReader reader = cmdSource.ExecuteReader();
                        if (!reader.Read())
                        {
                            throw new InvalidOperationException("Source station was not found in the system.");
                        }
                        sourceName = reader.GetString(0);
                        sourceStatus = reader.GetString(1);
                    }

                    if (!sourceStatus.Equals("InUse", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Source station [{sourceName}] is not currently in use (InUse) and cannot be transferred.");
                    }

                    // 2. Khóa và kiểm tra máy đích
                    string targetStatus;
                    string targetName;
                    string sqlTarget = @"SELECT StationName, Status
                                         FROM dbo.ComputerStation WITH (UPDLOCK, HOLDLOCK)
                                         WHERE StationId = @TargetId";

                    using (SqlCommand cmdTarget = new SqlCommand(sqlTarget, conn, trans))
                    {
                        cmdTarget.Parameters.Add("@TargetId", SqlDbType.Int).Value = targetStationId;
                        using SqlDataReader reader = cmdTarget.ExecuteReader();
                        if (!reader.Read())
                        {
                            throw new InvalidOperationException("Target station was not found in the system.");
                        }
                        targetName = reader.GetString(0);
                        targetStatus = reader.GetString(1);
                    }

                    if (!targetStatus.Equals("Available", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Target station [{targetName}] is not available (Status: {targetStatus}).");
                    }

                    // 3. Kiểm tra máy đích không có phiên đang mở hoặc chưa kết thúc
                    string sqlCheckTargetSession = @"SELECT COUNT(1)
                                                     FROM dbo.GamingSession WITH (UPDLOCK, HOLDLOCK)
                                                     WHERE StationId = @TargetId
                                                       AND (Status = N'Active' OR EndTime IS NULL)";

                    using (SqlCommand cmdCheckTarget = new SqlCommand(sqlCheckTargetSession, conn, trans))
                    {
                        cmdCheckTarget.Parameters.Add("@TargetId", SqlDbType.Int).Value = targetStationId;
                        if (Convert.ToInt32(cmdCheckTarget.ExecuteScalar()) > 0)
                        {
                            throw new InvalidOperationException($"Target station [{targetName}] still has an unclosed session in history.");
                        }
                    }

                    // 4. Tìm phiên chơi Active mới nhất của máy nguồn
                    int activeSessionId;
                    string sqlFindSession = @"SELECT TOP 1 SessionId
                                              FROM dbo.GamingSession WITH (UPDLOCK, HOLDLOCK)
                                              WHERE StationId = @SourceId
                                                AND Status = N'Active'
                                              ORDER BY SessionId DESC";

                    using (SqlCommand cmdFindSession = new SqlCommand(sqlFindSession, conn, trans))
                    {
                        cmdFindSession.Parameters.Add("@SourceId", SqlDbType.Int).Value = sourceStationId;
                        object? sessionObj = cmdFindSession.ExecuteScalar();
                        if (sessionObj == null || sessionObj == DBNull.Value)
                        {
                            throw new InvalidOperationException($"No active session found for source station [{sourceName}].");
                        }
                        activeSessionId = Convert.ToInt32(sessionObj);
                    }

                    // 5. Cập nhật phiên chơi sang máy đích
                    string sqlUpdateSession = @"UPDATE dbo.GamingSession
                                                SET StationId = @TargetId
                                                WHERE SessionId = @SessionId
                                                  AND Status = N'Active'";

                    using (SqlCommand cmdUpdateSession = new SqlCommand(sqlUpdateSession, conn, trans))
                    {
                        cmdUpdateSession.Parameters.Add("@TargetId", SqlDbType.Int).Value = targetStationId;
                        cmdUpdateSession.Parameters.Add("@SessionId", SqlDbType.Int).Value = activeSessionId;
                        if (cmdUpdateSession.ExecuteNonQuery() != 1)
                        {
                            throw new InvalidOperationException("Failed to move the active session to the target station.");
                        }
                    }

                    // 6. Trả máy nguồn về Available
                    string sqlFreeSource = @"UPDATE dbo.ComputerStation
                                             SET Status = N'Available'
                                             WHERE StationId = @SourceId
                                               AND Status = N'InUse'";

                    using (SqlCommand cmdFreeSource = new SqlCommand(sqlFreeSource, conn, trans))
                    {
                        cmdFreeSource.Parameters.Add("@SourceId", SqlDbType.Int).Value = sourceStationId;
                        if (cmdFreeSource.ExecuteNonQuery() != 1)
                        {
                            throw new InvalidOperationException("Failed to release the source station.");
                        }
                    }

                    // 7. Chuyển máy đích sang InUse
                    string sqlOccupyTarget = @"UPDATE dbo.ComputerStation
                                               SET Status = N'InUse'
                                               WHERE StationId = @TargetId
                                                 AND Status = N'Available'";

                    using (SqlCommand cmdOccupyTarget = new SqlCommand(sqlOccupyTarget, conn, trans))
                    {
                        cmdOccupyTarget.Parameters.Add("@TargetId", SqlDbType.Int).Value = targetStationId;
                        if (cmdOccupyTarget.ExecuteNonQuery() != 1)
                        {
                            throw new InvalidOperationException("Failed to mark the target station as in use.");
                        }
                    }

                    trans.Commit();
                    return true;
                }
                catch (Exception ex)
                {
                    try { trans.Rollback(); } catch { }
                    errorMessage = ex.Message;
                    return false;
                }
            }
            catch when (!opened)
            {
                errorMessage = "Cannot connect to SQL Server to sync the gaming session. Please check your database connection.";
                return false;
            }
        }


        /// <summary>
        /// Quét Ping mạng Hybrid: hỗ trợ Ping ICMP thật (127.0.0.1 / LAN) hoặc chế độ mô phỏng 30 máy có biến thiên thực tế.
        /// </summary>
        public List<StationNetworkHealth> CheckAllStationsNetworkHealth(bool simulationMode = true)
        {
            return CheckAllStationsNetworkHealthAsync(simulationMode).GetAwaiter().GetResult();
        }

        public async Task<List<StationNetworkHealth>> CheckAllStationsNetworkHealthAsync(bool simulationMode = true)
        {
            var stations = GetAll();
            var results = new List<StationNetworkHealth>();

            foreach (var st in stations)
            {
                bool isMaintenance = string.Equals(st.Status?.Trim(), "Maintenance", StringComparison.OrdinalIgnoreCase);
                if (isMaintenance)
                {
                    results.Add(new StationNetworkHealth
                    {
                        StationId = st.StationId,
                        StationName = st.StationName,
                        IpAddress = st.IpAddress,
                        LatencyMs = -1,
                        PacketLossPercent = 100.0,
                        Status = NetworkHealthStatus.Offline,
                        LastCheckedAt = DateTime.Now
                    });
                    continue;
                }

                int latency;
                double loss = 0.0;

                if (simulationMode)
                {
                    // Biến thiên ngẫu nhiên thực tế mỗi lần quét (không dùng seed cố định)
                    latency = Random.Shared.Next(6, 45);
                    if (Random.Shared.Next(0, 20) == 0) // 5% khả năng cảnh báo lag nhẹ khi demo
                    {
                        latency = Random.Shared.Next(55, 95);
                    }
                }
                else
                {
                    // Ping ICMP thật tới IP máy trạm (hoặc 127.0.0.1 nếu test nội bộ)
                    string targetIp = string.IsNullOrWhiteSpace(st.IpAddress) ? "127.0.0.1" : st.IpAddress.Trim();
                    try
                    {
                        using var pinger = new Ping();
                        var reply = await pinger.SendPingAsync(targetIp, 350);
                        if (reply.Status == IPStatus.Success)
                        {
                            latency = (int)Math.Max(1, reply.RoundtripTime);
                        }
                        else
                        {
                            latency = -1;
                            loss = 100.0;
                        }
                    }
                    catch
                    {
                        latency = -1;
                        loss = 100.0;
                    }
                }

                results.Add(new StationNetworkHealth
                {
                    StationId = st.StationId,
                    StationName = st.StationName,
                    IpAddress = st.IpAddress,
                    LatencyMs = latency,
                    PacketLossPercent = loss,
                    Status = StationNetworkHealth.EvaluateStatus(latency, loss),
                    LastCheckedAt = DateTime.Now
                });
            }

            return results;
        }


        // =========================================================================
        // ĐỢT 5: LƯU SQL THẬT CHO NHẬT KÝ BẢO TRÌ GEAR (StationMaintenanceLog)
        // =========================================================================
        public class StationMaintenanceLogRecord
        {
            public int StationId { get; set; }
            public string StationName { get; set; } = string.Empty;
            public string MouseGear { get; set; } = string.Empty;
            public string KeyboardGear { get; set; } = string.Empty;
            public string HeadsetGear { get; set; } = string.Empty;
            public string ConditionStatus { get; set; } = "Normal";
            public string Notes { get; set; } = string.Empty;
            public DateTime UpdatedAt { get; set; } = DateTime.Now;
        }

        private static readonly Dictionary<int, StationMaintenanceLogRecord> _fallbackMaintenanceLogs = new();

        private static void EnsureMaintenanceLogTable(SqlConnection conn)
        {
            string sql = @"
                IF OBJECT_ID('dbo.StationMaintenanceLog', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.StationMaintenanceLog (
                        StationId INT PRIMARY KEY,
                        StationName NVARCHAR(50) NOT NULL,
                        MouseGear NVARCHAR(100) NOT NULL,
                        KeyboardGear NVARCHAR(100) NOT NULL,
                        HeadsetGear NVARCHAR(100) NOT NULL,
                        ConditionStatus NVARCHAR(50) NOT NULL,
                        Notes NVARCHAR(255) NULL,
                        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
                    );
                END";
            using var cmd = new SqlCommand(sql, conn);
            cmd.ExecuteNonQuery();
        }

        public Dictionary<int, StationMaintenanceLogRecord> GetAllMaintenanceLogs()
        {
            var dict = new Dictionary<int, StationMaintenanceLogRecord>();
            bool opened = false;

            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;
                EnsureMaintenanceLogTable(conn);

                string sql = @"SELECT StationId, StationName, MouseGear, KeyboardGear, HeadsetGear, ConditionStatus, Notes, UpdatedAt
                               FROM dbo.StationMaintenanceLog";
                using var cmd = new SqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var rec = new StationMaintenanceLogRecord
                    {
                        StationId = reader.GetInt32(0),
                        StationName = reader.GetString(1),
                        MouseGear = reader.GetString(2),
                        KeyboardGear = reader.GetString(3),
                        HeadsetGear = reader.GetString(4),
                        ConditionStatus = reader.GetString(5),
                        Notes = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                        UpdatedAt = reader.GetDateTime(7)
                    };
                    dict[rec.StationId] = rec;
                }
                return dict;
            }
            catch when (!opened)
            {
                return new Dictionary<int, StationMaintenanceLogRecord>(_fallbackMaintenanceLogs);
            }
        }

        public bool SaveMaintenanceLog(StationMaintenanceLogRecord log)
        {
            bool opened = false;
            try
            {
                using SqlConnection conn = Database.GetConnection();
                conn.Open();
                opened = true;
                EnsureMaintenanceLogTable(conn);

                string sql = @"
                    IF EXISTS (SELECT 1 FROM dbo.StationMaintenanceLog WHERE StationId = @StationId)
                        UPDATE dbo.StationMaintenanceLog
                        SET StationName = @StationName,
                            MouseGear = @MouseGear,
                            KeyboardGear = @KeyboardGear,
                            HeadsetGear = @HeadsetGear,
                            ConditionStatus = @ConditionStatus,
                            Notes = @Notes,
                            UpdatedAt = @UpdatedAt
                        WHERE StationId = @StationId
                    ELSE
                        INSERT INTO dbo.StationMaintenanceLog (StationId, StationName, MouseGear, KeyboardGear, HeadsetGear, ConditionStatus, Notes, UpdatedAt)
                        VALUES (@StationId, @StationName, @MouseGear, @KeyboardGear, @HeadsetGear, @ConditionStatus, @Notes, @UpdatedAt)";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@StationId", SqlDbType.Int).Value = log.StationId;
                cmd.Parameters.Add("@StationName", SqlDbType.NVarChar, 50).Value = log.StationName;
                cmd.Parameters.Add("@MouseGear", SqlDbType.NVarChar, 100).Value = log.MouseGear;
                cmd.Parameters.Add("@KeyboardGear", SqlDbType.NVarChar, 100).Value = log.KeyboardGear;
                cmd.Parameters.Add("@HeadsetGear", SqlDbType.NVarChar, 100).Value = log.HeadsetGear;
                cmd.Parameters.Add("@ConditionStatus", SqlDbType.NVarChar, 50).Value = log.ConditionStatus;
                cmd.Parameters.Add("@Notes", SqlDbType.NVarChar, 255).Value = string.IsNullOrWhiteSpace(log.Notes) ? DBNull.Value : log.Notes;
                cmd.Parameters.Add("@UpdatedAt", SqlDbType.DateTime).Value = log.UpdatedAt;

                return cmd.ExecuteNonQuery() > 0;
            }
            catch when (!opened)
            {
                _fallbackMaintenanceLogs[log.StationId] = log;
                return true;
            }
        }

    }
}