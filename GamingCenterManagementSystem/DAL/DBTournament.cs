using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using GamingCenterManagementSystem.Models;
using GamingCenterManagementSystem.OOP;

namespace GamingCenterManagementSystem.DAL
{
    public sealed class AdvanceRoundResult
    {
        public int TournamentId { get; init; }
        public int CompletedRound { get; init; }
        public int NextRound { get; init; }
        public bool IsTournamentFinished { get; init; }
        public string? ChampionTeamName { get; init; }
        public string? ByeTeamName { get; init; }
        public List<TournamentMatch> CreatedMatches { get; init; } = new();
    }

    public class DBTournament : IRepository<Tournament>
    {
        public const decimal MaximumPrizePool = 9999999999999999.99m;

        private readonly Func<SqlConnection> _connectionFactory;

        private static readonly List<Tournament> _fallbackTournaments = new()
        {
            new Tournament { TournamentId = 1, Title = "Master Game Valorant Community Cup 2026", GameTitle = "Valorant", FormatType = "SingleElimination", PrizePool = 10000000, Status = "Ongoing", StartDate = DateTime.Now.AddDays(-1) },
            new Tournament { TournamentId = 2, Title = "Master Game League of Legends Cup", GameTitle = "League of Legends", FormatType = "DoubleElimination", PrizePool = 15000000, Status = "Upcoming", StartDate = DateTime.Now.AddDays(3) }
        };

        private static readonly List<TournamentMatch> _fallbackMatches = new()
        {
            new TournamentMatch { MatchId = 1, TournamentId = 1, RoundNumber = 1, Team1Name = "Dragon Slayer", Team2Name = "Cyber Hunters", WinnerTeamName = "Dragon Slayer", Score = "2 - 1", AssignedStationIds = "PC-06,PC-07,PC-08,PC-09,PC-10", Status = "Finished" },
            new TournamentMatch { MatchId = 2, TournamentId = 1, RoundNumber = 2, Team1Name = "Dragon Slayer", Team2Name = "Phoenix Gaming", WinnerTeamName = null, Score = "0 - 0", AssignedStationIds = "PC-06,PC-07,PC-08,PC-09,PC-10", Status = "Playing" }
        };

        public DBTournament() : this(Database.GetConnection)
        {
        }

        public DBTournament(Func<SqlConnection> connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(connectionFactory);
            _connectionFactory = connectionFactory;
        }

        public DataTable GetTournaments() => ReadTable("""
            SELECT TournamentId, Title, GameTitle, FormatType, PrizePool, Status, StartDate
            FROM dbo.Tournament ORDER BY StartDate DESC, TournamentId DESC;
            """);

        public DataTable GetMatches(int tournamentId) => ReadTable("""
            SELECT MatchId, TournamentId, RoundNumber, Team1Name, Team2Name,
                   WinnerTeamName, Score, AssignedStationIds, Status
            FROM dbo.TournamentMatch WHERE TournamentId = @TournamentId
            ORDER BY RoundNumber, MatchId;
            """, new SqlParameter("@TournamentId", SqlDbType.Int) { Value = tournamentId });

        public DataTable GetStations() => ReadTable("""
            SELECT s.StationId, s.StationName, s.ZoneId, s.Status,
                   CAST(CASE WHEN s.Status = N'InUse' OR EXISTS (
                       SELECT 1 FROM dbo.GamingSession AS gs
                       WHERE gs.StationId = s.StationId
                         AND (gs.Status = N'Active' OR gs.EndTime IS NULL)
                   ) THEN 1 ELSE 0 END AS bit) AS IsOccupied
            FROM dbo.ComputerStation AS s ORDER BY s.StationId;
            """);

        public List<Tournament> GetAll()
        {
            List<Tournament> list = new List<Tournament>();
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    string sql = "SELECT TournamentId, Title, GameTitle, FormatType, PrizePool, Status, StartDate FROM Tournament ORDER BY TournamentId";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(new Tournament
                            {
                                TournamentId = Convert.ToInt32(reader["TournamentId"]),
                                Title = reader["Title"].ToString() ?? "",
                                GameTitle = reader["GameTitle"].ToString() ?? "",
                                FormatType = reader["FormatType"].ToString() ?? "SingleElimination",
                                PrizePool = Convert.ToDecimal(reader["PrizePool"]),
                                Status = reader["Status"].ToString() ?? "Upcoming",
                                StartDate = Convert.ToDateTime(reader["StartDate"])
                            });
                        }
                    }
                }
                return list;
            }
            catch
            {
                return new List<Tournament>(_fallbackTournaments);
            }
        }

        public Tournament? GetById(int id)
        {
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    string sql = "SELECT TournamentId, Title, GameTitle, FormatType, PrizePool, Status, StartDate FROM Tournament WHERE TournamentId = @TournamentId";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@TournamentId", id);
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                return new Tournament
                                {
                                    TournamentId = Convert.ToInt32(reader["TournamentId"]),
                                    Title = reader["Title"].ToString() ?? "",
                                    GameTitle = reader["GameTitle"].ToString() ?? "",
                                    FormatType = reader["FormatType"].ToString() ?? "SingleElimination",
                                    PrizePool = Convert.ToDecimal(reader["PrizePool"]),
                                    Status = reader["Status"].ToString() ?? "Upcoming",
                                    StartDate = Convert.ToDateTime(reader["StartDate"])
                                };
                            }
                        }
                    }
                }
            }
            catch
            {
                return _fallbackTournaments.Find(t => t.TournamentId == id);
            }
            return null;
        }

        public bool Add(Tournament entity)
        {
            ArgumentNullException.ThrowIfNull(entity);
            ValidateTournament(entity.Title, entity.PrizePool, entity.StartDate);
            ValidateText(entity.GameTitle, 100, "Tên trò chơi");
            if (!string.IsNullOrWhiteSpace(entity.FormatType))
                ValidateText(entity.FormatType, 50, "Thể thức");

            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    string sql = @"INSERT INTO Tournament (Title, GameTitle, FormatType, PrizePool, Status, StartDate)
                                   OUTPUT INSERTED.TournamentId
                                   VALUES (@Title, @GameTitle, @FormatType, @PrizePool, @Status, @StartDate)";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Title", entity.Title.Trim());
                        cmd.Parameters.AddWithValue("@GameTitle", entity.GameTitle.Trim());
                        cmd.Parameters.AddWithValue("@FormatType", (entity.FormatType ?? "SingleElimination").Trim());
                        var prizeParam = cmd.Parameters.Add("@PrizePool", SqlDbType.Decimal);
                        prizeParam.Precision = 18;
                        prizeParam.Scale = 2;
                        prizeParam.Value = entity.PrizePool;
                        cmd.Parameters.AddWithValue("@Status", (entity.Status ?? "Upcoming").Trim());
                        cmd.Parameters.AddWithValue("@StartDate", entity.StartDate.Date);

                        object? result = cmd.ExecuteScalar();
                        if (result != null && result != DBNull.Value)
                        {
                            entity.TournamentId = Convert.ToInt32(result, CultureInfo.InvariantCulture);
                            return true;
                        }
                        return false;
                    }
                }
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                entity.TournamentId = _fallbackTournaments.Count > 0 ? _fallbackTournaments.Max(t => t.TournamentId) + 1 : 1;
                _fallbackTournaments.Add(entity);
                return true;
            }
        }

        public bool Update(Tournament entity)
        {
            ArgumentNullException.ThrowIfNull(entity);
            if (entity.StartDate.Date < DateTime.Today && (entity.Status == "Ongoing" || entity.Status == "Finished"))
            {
                ValidateText(entity.Title, 150, "Tên giải đấu");
                if (entity.PrizePool <= 0 || entity.PrizePool > MaximumPrizePool)
                    throw new ArgumentException("Tổng giải thưởng phải lớn hơn 0 và không vượt quá 9.999.999.999.999.999,99.", nameof(entity.PrizePool));
                if (decimal.Round(entity.PrizePool, 2) != entity.PrizePool)
                    throw new ArgumentException("Tổng giải thưởng chỉ được có tối đa 2 chữ số thập phân.", nameof(entity.PrizePool));
            }
            else
            {
                ValidateTournament(entity.Title, entity.PrizePool, entity.StartDate);
            }
            ValidateText(entity.GameTitle, 100, "Tên trò chơi");
            if (!string.IsNullOrWhiteSpace(entity.FormatType))
                ValidateText(entity.FormatType, 50, "Thể thức");

            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    string sql = @"UPDATE Tournament 
                                   SET Title = @Title, GameTitle = @GameTitle, FormatType = @FormatType, 
                                       PrizePool = @PrizePool, Status = @Status, StartDate = @StartDate
                                   WHERE TournamentId = @TournamentId";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Title", entity.Title.Trim());
                        cmd.Parameters.AddWithValue("@GameTitle", entity.GameTitle.Trim());
                        cmd.Parameters.AddWithValue("@FormatType", (entity.FormatType ?? "SingleElimination").Trim());
                        var prizeParam = cmd.Parameters.Add("@PrizePool", SqlDbType.Decimal);
                        prizeParam.Precision = 18;
                        prizeParam.Scale = 2;
                        prizeParam.Value = entity.PrizePool;
                        cmd.Parameters.AddWithValue("@Status", (entity.Status ?? "Upcoming").Trim());
                        cmd.Parameters.AddWithValue("@StartDate", entity.StartDate.Date);
                        cmd.Parameters.AddWithValue("@TournamentId", entity.TournamentId);

                        return cmd.ExecuteNonQuery() > 0;
                    }
                }
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                var idx = _fallbackTournaments.FindIndex(t => t.TournamentId == entity.TournamentId);
                if (idx >= 0)
                {
                    _fallbackTournaments[idx].Title = entity.Title.Trim();
                    _fallbackTournaments[idx].GameTitle = entity.GameTitle.Trim();
                    _fallbackTournaments[idx].FormatType = (entity.FormatType ?? "SingleElimination").Trim();
                    _fallbackTournaments[idx].PrizePool = entity.PrizePool;
                    _fallbackTournaments[idx].Status = (entity.Status ?? "Upcoming").Trim();
                    _fallbackTournaments[idx].StartDate = entity.StartDate;
                    return true;
                }
                return false;
            }
        }

        public bool Delete(int id)
        {
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    string sql = "DELETE FROM TournamentMatch WHERE TournamentId = @TournamentId; DELETE FROM Tournament WHERE TournamentId = @TournamentId";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@TournamentId", id);
                        return cmd.ExecuteNonQuery() > 0;
                    }
                }
            }
            catch
            {
                _fallbackMatches.RemoveAll(m => m.TournamentId == id);
                return _fallbackTournaments.RemoveAll(t => t.TournamentId == id) > 0;
            }
        }

        public List<TournamentMatch> GetMatchesByTournament(int tournamentId)
        {
            List<TournamentMatch> list = new List<TournamentMatch>();
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    string sql = "SELECT MatchId, TournamentId, RoundNumber, Team1Name, Team2Name, WinnerTeamName, Score, AssignedStationIds, Status FROM TournamentMatch WHERE TournamentId = @TournamentId ORDER BY RoundNumber, MatchId";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@TournamentId", tournamentId);
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new TournamentMatch
                                {
                                    MatchId = Convert.ToInt32(reader["MatchId"]),
                                    TournamentId = Convert.ToInt32(reader["TournamentId"]),
                                    RoundNumber = Convert.ToInt32(reader["RoundNumber"]),
                                    Team1Name = reader["Team1Name"].ToString() ?? "",
                                    Team2Name = reader["Team2Name"].ToString() ?? "",
                                    WinnerTeamName = reader["WinnerTeamName"]?.ToString(),
                                    Score = reader["Score"]?.ToString(),
                                    AssignedStationIds = reader["AssignedStationIds"]?.ToString(),
                                    Status = reader["Status"].ToString() ?? "Pending"
                                });
                            }
                        }
                    }
                }
                return list;
            }
            catch
            {
                return _fallbackMatches.FindAll(m => m.TournamentId == tournamentId);
            }
        }

        public bool AddMatch(TournamentMatch match)
        {
            ArgumentNullException.ThrowIfNull(match);
            ValidateMatch(match.Team1Name, match.Team2Name, match.RoundNumber);

            if (match.Status == "Finished" || !string.IsNullOrWhiteSpace(match.WinnerTeamName))
            {
                if (!TryParseScore(match.Score, out int s1, out int s2))
                    throw new ArgumentException("Tỉ số không hợp lệ. Vui lòng nhập theo định dạng 'Đội1 - Đội2' (ví dụ: 2-1).");
                ValidateMatchScore(match.Team1Name, match.Team2Name, s1, s2, match.WinnerTeamName ?? "");
                match.Score = FormatScore(s1, s2);
                match.WinnerTeamName = (s1 > s2 ? match.Team1Name : match.Team2Name).Trim();
                match.Status = "Finished";
            }

            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    using var trans = conn.BeginTransaction();
                    RequireTournament(conn, trans, match.TournamentId);

                    string sql = @"INSERT INTO TournamentMatch (TournamentId, RoundNumber, Team1Name, Team2Name, WinnerTeamName, Score, AssignedStationIds, Status)
                                   OUTPUT INSERTED.MatchId
                                   VALUES (@TournamentId, @RoundNumber, @Team1Name, @Team2Name, @WinnerTeamName, @Score, @AssignedStationIds, @Status)";
                    using (SqlCommand cmd = new SqlCommand(sql, conn, trans))
                    {
                        cmd.Parameters.AddWithValue("@TournamentId", match.TournamentId);
                        cmd.Parameters.AddWithValue("@RoundNumber", match.RoundNumber);
                        cmd.Parameters.AddWithValue("@Team1Name", match.Team1Name.Trim());
                        cmd.Parameters.AddWithValue("@Team2Name", match.Team2Name.Trim());
                        cmd.Parameters.AddWithValue("@WinnerTeamName", (object?)match.WinnerTeamName ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Score", (object?)match.Score ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@AssignedStationIds", (object?)match.AssignedStationIds ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Status", match.Status);

                        object? result = cmd.ExecuteScalar();
                        trans.Commit();
                        if (result != null && result != DBNull.Value)
                        {
                            match.MatchId = Convert.ToInt32(result, CultureInfo.InvariantCulture);
                            return true;
                        }
                        return false;
                    }
                }
            }
            catch (Exception ex) when (ex is not (ArgumentException or InvalidOperationException))
            {
                var tourney = _fallbackTournaments.Find(t => t.TournamentId == match.TournamentId);
                if (tourney != null && tourney.Status == "Finished")
                    throw new InvalidOperationException("Giải đấu đã kết thúc, không thể thay đổi trận đấu hoặc khóa máy.");

                match.MatchId = _fallbackMatches.Count > 0 ? _fallbackMatches.Max(m => m.MatchId) + 1 : 1;
                _fallbackMatches.Add(match);
                return true;
            }
        }

        public bool UpdateMatch(TournamentMatch match)
        {
            ArgumentNullException.ThrowIfNull(match);
            ValidateMatch(match.Team1Name, match.Team2Name, match.RoundNumber);

            if (match.Status == "Finished" || !string.IsNullOrWhiteSpace(match.WinnerTeamName))
            {
                if (!TryParseScore(match.Score, out int s1, out int s2))
                    throw new ArgumentException("Tỉ số không hợp lệ. Vui lòng nhập theo định dạng 'Đội1 - Đội2' (ví dụ: 2-1).");
                ValidateMatchScore(match.Team1Name, match.Team2Name, s1, s2, match.WinnerTeamName ?? "");
                match.Score = FormatScore(s1, s2);
                match.WinnerTeamName = (s1 > s2 ? match.Team1Name : match.Team2Name).Trim();
                match.Status = "Finished";
            }
            else if (!string.IsNullOrWhiteSpace(match.Score))
            {
                if (TryParseScore(match.Score, out int s1, out int s2))
                {
                    if (s1 < 0 || s2 < 0)
                        throw new ArgumentException("Tỉ số không được âm.");
                    if (FormatScore(s1, s2).Length > 20)
                        throw new ArgumentException("Tỉ số vượt quá độ dài lưu trữ cho phép (20 ký tự).");
                    match.Score = FormatScore(s1, s2);
                }
            }

            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    using var trans = conn.BeginTransaction();
                    RequireTournament(conn, trans, match.TournamentId);

                    string sql = @"UPDATE TournamentMatch 
                                   SET RoundNumber = @RoundNumber, Team1Name = @Team1Name, Team2Name = @Team2Name,
                                       WinnerTeamName = @WinnerTeamName, Score = @Score, AssignedStationIds = @AssignedStationIds, Status = @Status
                                   WHERE MatchId = @MatchId";
                    using (SqlCommand cmd = new SqlCommand(sql, conn, trans))
                    {
                        cmd.Parameters.AddWithValue("@RoundNumber", match.RoundNumber);
                        cmd.Parameters.AddWithValue("@Team1Name", match.Team1Name.Trim());
                        cmd.Parameters.AddWithValue("@Team2Name", match.Team2Name.Trim());
                        cmd.Parameters.AddWithValue("@WinnerTeamName", (object?)match.WinnerTeamName ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Score", (object?)match.Score ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@AssignedStationIds", (object?)match.AssignedStationIds ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Status", match.Status);
                        cmd.Parameters.AddWithValue("@MatchId", match.MatchId);

                        int rows = cmd.ExecuteNonQuery();
                        trans.Commit();
                        return rows > 0;
                    }
                }
            }
            catch (Exception ex) when (ex is not (ArgumentException or InvalidOperationException))
            {
                var tourney = _fallbackTournaments.Find(t => t.TournamentId == match.TournamentId);
                if (tourney != null && tourney.Status == "Finished")
                    throw new InvalidOperationException("Giải đấu đã kết thúc, không thể thay đổi trận đấu hoặc khóa máy.");

                var idx = _fallbackMatches.FindIndex(m => m.MatchId == match.MatchId);
                if (idx >= 0)
                {
                    _fallbackMatches[idx].RoundNumber = match.RoundNumber;
                    _fallbackMatches[idx].Team1Name = match.Team1Name.Trim();
                    _fallbackMatches[idx].Team2Name = match.Team2Name.Trim();
                    _fallbackMatches[idx].WinnerTeamName = match.WinnerTeamName;
                    _fallbackMatches[idx].Score = match.Score;
                    _fallbackMatches[idx].AssignedStationIds = match.AssignedStationIds;
                    _fallbackMatches[idx].Status = match.Status;
                    return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Khóa đồng loạt cụm máy trạm sang trạng thái TournamentLocked phục vụ trận thi đấu giải.
        /// </summary>
        public bool LockTournamentStations(int[] stationIds)
        {
            if (stationIds == null || stationIds.Length == 0) return false;
            int[] distinctIds = stationIds.Where(id => id > 0).Distinct().ToArray();
            if (distinctIds.Length == 0) return false;

            bool opened = false;
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    opened = true;
                    string paramNames = string.Join(", ", Enumerable.Range(0, distinctIds.Length).Select(i => $"@Id{i}"));
                    string sql = $"UPDATE dbo.ComputerStation SET Status = N'TournamentLocked' WHERE StationId IN ({paramNames}) AND Status = N'Available'";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        for (int i = 0; i < distinctIds.Length; i++)
                            cmd.Parameters.Add($"@Id{i}", SqlDbType.Int).Value = distinctIds[i];

                        return cmd.ExecuteNonQuery() > 0;
                    }
                }
            }
            catch when (!opened)
            {
                var availableIds = DBStation.GetFallbackStationsSnapshot()
                    .Where(s => distinctIds.Contains(s.StationId) &&
                                string.Equals(s.Status, "Available", StringComparison.OrdinalIgnoreCase))
                    .Select(s => s.StationId)
                    .ToArray();
                if (availableIds.Length == 0) return false;
                DBStation.UpdateMultipleStatusesFallback(availableIds, "TournamentLocked");
                return true;
            }
        }

        /// <summary>
        /// Giải phóng cụm máy thi đấu (chỉ các máy đang ở trạng thái TournamentLocked) đưa về Available cho khách hàng thường sử dụng.
        /// </summary>
        public bool UnlockTournamentStations(int[] stationIds)
        {
            if (stationIds == null || stationIds.Length == 0) return false;
            int[] distinctIds = stationIds.Where(id => id > 0).Distinct().ToArray();
            if (distinctIds.Length == 0) return false;

            bool opened = false;
            try
            {
                using (SqlConnection conn = _connectionFactory())
                {
                    conn.Open();
                    opened = true;
                    string paramNames = string.Join(", ", Enumerable.Range(0, distinctIds.Length).Select(i => $"@Id{i}"));
                    string sql = $"UPDATE dbo.ComputerStation SET Status = N'Available' WHERE StationId IN ({paramNames}) AND Status = N'TournamentLocked'";
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        for (int i = 0; i < distinctIds.Length; i++)
                            cmd.Parameters.Add($"@Id{i}", SqlDbType.Int).Value = distinctIds[i];

                        return cmd.ExecuteNonQuery() > 0;
                    }
                }
            }
            catch when (!opened)
            {
                var lockedIds = DBStation.GetFallbackStationsSnapshot()
                    .Where(s => distinctIds.Contains(s.StationId) &&
                                string.Equals(s.Status, "TournamentLocked", StringComparison.OrdinalIgnoreCase))
                    .Select(s => s.StationId)
                    .ToArray();
                if (lockedIds.Length == 0) return false;
                DBStation.UpdateMultipleStatusesFallback(lockedIds, "Available");
                return true;
            }
        }

        /// <summary>Checks the required tournament fields before creating or updating a tournament.</summary>
        public static void ValidateTournament(string title, decimal prizePool, DateTime startDate)
        {
            ValidateText(title, 150, "Tên giải đấu");
            if (prizePool <= 0 || prizePool > MaximumPrizePool)
                throw new ArgumentException("Tổng giải thưởng phải lớn hơn 0 và không vượt quá 9.999.999.999.999.999,99.", nameof(prizePool));
            if (decimal.Round(prizePool, 2) != prizePool)
                throw new ArgumentException("Tổng giải thưởng chỉ được có tối đa 2 chữ số thập phân.", nameof(prizePool));
            if (startDate.Date < DateTime.Today)
                throw new ArgumentException("Ngày bắt đầu phải từ ngày hiện tại trở đi.", nameof(startDate));
        }

        /// <summary>Rejects invalid scores, ties, and winners inconsistent with the participating teams or score.</summary>
        public static void ValidateMatchScore(string team1Name, string team2Name,
            int team1Score, int team2Score, string winnerTeamName)
        {
            ValidateText(team1Name, 100, "Tên đội 1");
            ValidateText(team2Name, 100, "Tên đội 2");
            ValidateText(winnerTeamName, 100, "Đội thắng");
            if (string.Equals(team1Name.Trim(), team2Name.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Hai đội thi đấu phải có tên khác nhau.");
            if (team1Score < 0 || team2Score < 0)
                throw new ArgumentException("Tỉ số không được âm.");
            if (team1Score == team2Score)
                throw new ArgumentException("Trận đấu phải có đội thắng; tỉ số không được hòa.");
            if (FormatScore(team1Score, team2Score).Length > 20)
                throw new ArgumentException("Tỉ số vượt quá độ dài lưu trữ cho phép (20 ký tự).");

            string expectedWinner = team1Score > team2Score ? team1Name : team2Name;
            if (!string.Equals(winnerTeamName.Trim(), expectedWinner.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Đội thắng phải là đội tham gia trận đấu và có tỉ số cao hơn.", nameof(winnerTeamName));
        }

        /// <summary>Validates team names and round number for a match.</summary>
        public static void ValidateMatch(string team1Name, string team2Name, int roundNumber)
        {
            ValidateText(team1Name, 100, "Tên đội 1");
            ValidateText(team2Name, 100, "Tên đội 2");
            if (string.Equals(team1Name.Trim(), team2Name.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Hai đội thi đấu phải có tên khác nhau.");
            if (roundNumber <= 0)
                throw new ArgumentException("Vòng đấu phải lớn hơn 0.", nameof(roundNumber));
        }

        /// <summary>Validates that text is not null, whitespace, or exceeding maximum length.</summary>
        public static void ValidateText(string value, int maximumLength, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException($"{fieldName} không được để trống.");
            if (value.Trim().Length > maximumLength)
                throw new ArgumentException($"{fieldName} không được dài quá {maximumLength} ký tự.");
        }

        /// <summary>Formats match score as team1Score-team2Score.</summary>
        public static string FormatScore(int team1Score, int team2Score) =>
            $"{team1Score}-{team2Score}";

        /// <summary>Tries to parse score text in formats like '2-1', '2 - 1', '2:1'. Accurately preserves negative values.</summary>
        public static bool TryParseScore(string? scoreText, out int score1, out int score2)
        {
            score1 = 0;
            score2 = 0;
            if (string.IsNullOrWhiteSpace(scoreText)) return false;

            var match = Regex.Match(
                scoreText.Trim(),
                @"^\s*([+-]?\d+)\s*[-:]\s*([+-]?\d+)\s*$"
            );

            if (match.Success &&
                int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out score1) &&
                int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out score2))
            {
                return true;
            }
            return false;
        }

        /// <summary>Creates a tournament after validating the fields.</summary>
        public int CreateTournament(string title, string gameTitle, decimal prizePool,
            DateTime startDate, string formatType = "SingleElimination")
        {
            var t = new Tournament
            {
                Title = title,
                GameTitle = gameTitle,
                FormatType = formatType,
                PrizePool = prizePool,
                StartDate = startDate,
                Status = "Upcoming"
            };
            Add(t);
            return t.TournamentId;
        }

        /// <summary>Creates a match after validating the teams and round.</summary>
        public int CreateMatch(int tournamentId, string team1Name, string team2Name, int roundNumber)
        {
            var m = new TournamentMatch
            {
                TournamentId = tournamentId,
                RoundNumber = roundNumber,
                Team1Name = team1Name,
                Team2Name = team2Name,
                Status = "Pending",
                Score = "0 - 0"
            };
            AddMatch(m);
            return m.MatchId;
        }

        /// <summary>Saves a validated score and winner, and marks the selected match Finished atomically.</summary>
        public void UpdateMatchScore(int matchId, int team1Score, int team2Score, string winnerTeamName)
        {
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                using var trans = conn.BeginTransaction();

                using var ownerCmd = new SqlCommand("SELECT TournamentId FROM dbo.TournamentMatch WHERE MatchId = @MatchId;", conn, trans);
                ownerCmd.Parameters.Add("@MatchId", SqlDbType.Int).Value = matchId;
                object? tournamentIdObj = ownerCmd.ExecuteScalar();
                if (tournamentIdObj is null)
                    throw new InvalidOperationException("Không tìm thấy trận đấu đã chọn. Vui lòng tải lại danh sách.");
                int tournamentId = Convert.ToInt32(tournamentIdObj, CultureInfo.InvariantCulture);
                RequireTournament(conn, trans, tournamentId);

                string team1Name;
                string team2Name;
                using (var matchCmd = new SqlCommand("""
                    SELECT Team1Name, Team2Name, Status FROM dbo.TournamentMatch WITH (UPDLOCK, HOLDLOCK)
                    WHERE MatchId = @MatchId;
                    """, conn, trans))
                {
                    matchCmd.Parameters.Add("@MatchId", SqlDbType.Int).Value = matchId;
                    using var reader = matchCmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Không tìm thấy trận đấu đã chọn. Vui lòng tải lại danh sách.");
                    team1Name = reader.GetString(0);
                    team2Name = reader.GetString(1);
                    if (reader.GetString(2) == "Finished")
                        throw new InvalidOperationException("Trận đấu đã kết thúc và đã có kết quả. Vui lòng tải lại danh sách.");
                }

                ValidateMatchScore(team1Name, team2Name, team1Score, team2Score, winnerTeamName);
                string winner = team1Score > team2Score ? team1Name : team2Name;
                using var updateCmd = new SqlCommand("""
                    UPDATE dbo.TournamentMatch
                    SET Score = @Score, WinnerTeamName = @WinnerTeamName, Status = N'Finished'
                    WHERE MatchId = @MatchId;
                    """, conn, trans);
                updateCmd.Parameters.Add("@Score", SqlDbType.NVarChar, 20).Value = FormatScore(team1Score, team2Score);
                updateCmd.Parameters.Add("@WinnerTeamName", SqlDbType.NVarChar, 100).Value = winner.Trim();
                updateCmd.Parameters.Add("@MatchId", SqlDbType.Int).Value = matchId;
                updateCmd.ExecuteNonQuery();
                trans.Commit();
            }
            catch (Exception ex) when (ex is not (ArgumentException or InvalidOperationException))
            {
                var existing = _fallbackMatches.Find(m => m.MatchId == matchId);
                if (existing == null)
                    throw new InvalidOperationException("Không tìm thấy trận đấu đã chọn. Vui lòng tải lại danh sách.");

                var tourney = _fallbackTournaments.Find(t => t.TournamentId == existing.TournamentId);
                if (tourney != null && tourney.Status == "Finished")
                    throw new InvalidOperationException("Giải đấu đã kết thúc, không thể thay đổi trận đấu hoặc khóa máy.");

                if (existing.Status == "Finished")
                    throw new InvalidOperationException("Trận đấu đã kết thúc và đã có kết quả. Vui lòng tải lại danh sách.");

                ValidateMatchScore(existing.Team1Name, existing.Team2Name, team1Score, team2Score, winnerTeamName);
                existing.Score = FormatScore(team1Score, team2Score);
                string winner = team1Score > team2Score ? existing.Team1Name : existing.Team2Name;
                existing.WinnerTeamName = winner.Trim();
                existing.Status = "Finished";
            }
        }

        /// <summary>
        /// Kiểm tra và khóa đồng loạt cụm máy thi đấu (5 máy, 10 máy hoặc nguyên dàn) cho trận đấu trong một giao dịch nguyên tử.
        /// </summary>
        public void LockTournament(int tournamentId, int matchId, IReadOnlyCollection<int> stationIds)
        {
            ArgumentNullException.ThrowIfNull(stationIds);
            int[] ids = stationIds.OrderBy(id => id).ToArray();
            if (ids.Length == 0 || ids.Distinct().Count() != ids.Length || ids.Any(id => id <= 0))
                throw new ArgumentException("Vui lòng chọn ít nhất 1 máy thi đấu hợp lệ và không trùng lặp.", nameof(stationIds));

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();
                RequireTournament(conn, trans, tournamentId);

                using (var matchCmd = new SqlCommand("""
                    SELECT Status, AssignedStationIds FROM dbo.TournamentMatch WITH (UPDLOCK, HOLDLOCK)
                    WHERE MatchId = @MatchId AND TournamentId = @TournamentId;
                    """, conn, trans))
                {
                    matchCmd.Parameters.Add("@MatchId", SqlDbType.Int).Value = matchId;
                    matchCmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                    using var reader = matchCmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Trận đấu không thuộc giải đấu đã chọn hoặc không còn tồn tại.");
                    if (reader.GetString(0) == "Finished")
                        throw new InvalidOperationException("Trận đấu đã kết thúc, không thể gán máy.");
                    if (!reader.IsDBNull(1) && !string.IsNullOrWhiteSpace(reader.GetString(1)))
                        throw new InvalidOperationException("Trận đấu đã được xếp cụm máy thi đấu từ trước.");
                }

                string parameterNames = string.Join(", ", Enumerable.Range(0, ids.Length).Select(i => $"@Station{i}"));
                var resolvedNames = new List<string>(ids.Length);
                using (var stationCmd = new SqlCommand($"""
                    SELECT s.StationId, s.StationName, s.Status,
                           CAST(CASE WHEN s.Status = N'InUse' OR EXISTS (
                               SELECT 1 FROM dbo.GamingSession AS gs
                               WHERE gs.StationId = s.StationId
                                 AND (gs.Status = N'Active' OR gs.EndTime IS NULL)
                           ) THEN 1 ELSE 0 END AS bit) AS IsOccupied
                    FROM dbo.ComputerStation AS s WITH (UPDLOCK, HOLDLOCK)
                    WHERE s.StationId IN ({parameterNames}) ORDER BY s.StationId;
                    """, conn, trans))
                {
                    for (int i = 0; i < ids.Length; i++)
                        stationCmd.Parameters.Add($"@Station{i}", SqlDbType.Int).Value = ids[i];

                    var occupied = new List<string>();
                    var unavailable = new List<string>();
                    int count = 0;
                    using var reader = stationCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        count++;
                        string stationName = reader.GetString(1);
                        resolvedNames.Add(stationName);
                        if (reader.GetBoolean(3))
                            occupied.Add(stationName);
                        else if (reader.GetString(2) != "Available")
                            unavailable.Add(stationName);
                    }
                    if (occupied.Count > 0)
                        throw new InvalidOperationException($"Máy {string.Join(", ", occupied)} đang có khách. Vui lòng chuyển khách sang máy khác trước khi khóa giải đấu.");
                    if (count != ids.Length)
                        throw new InvalidOperationException($"Có máy thi đấu không còn tồn tại. Vui lòng tải lại danh sách và chọn đủ {ids.Length} máy.");
                    if (unavailable.Count > 0)
                        throw new InvalidOperationException($"Máy {string.Join(", ", unavailable)} không sẵn sàng (đang bảo trì hoặc đã khóa). Vui lòng chọn máy khác.");
                }

                using (var lockCmd = new SqlCommand($"""
                    UPDATE dbo.ComputerStation SET Status = N'TournamentLocked'
                    WHERE StationId IN ({parameterNames}) AND Status = N'Available';
                    """, conn, trans))
                {
                    for (int i = 0; i < ids.Length; i++)
                        lockCmd.Parameters.Add($"@Station{i}", SqlDbType.Int).Value = ids[i];

                    if (lockCmd.ExecuteNonQuery() != ids.Length)
                        throw new InvalidOperationException($"Không thể khóa đủ {ids.Length} máy. Chưa có thay đổi nào được lưu.");
                }

                string assignedLabel = FormatStationAssignmentForStorage(resolvedNames);
                using (var assignCmd = new SqlCommand("""
                    UPDATE dbo.TournamentMatch SET AssignedStationIds = @StationIds WHERE MatchId = @MatchId;
                    UPDATE dbo.Tournament SET Status = N'Ongoing' WHERE TournamentId = @TournamentId;
                    """, conn, trans))
                {
                    assignCmd.Parameters.Add("@StationIds", SqlDbType.NVarChar, 100).Value = assignedLabel;
                    assignCmd.Parameters.Add("@MatchId", SqlDbType.Int).Value = matchId;
                    assignCmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                    assignCmd.ExecuteNonQuery();
                }
                trans.Commit();
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                var tourney = _fallbackTournaments.Find(t => t.TournamentId == tournamentId);
                if (tourney is null)
                    throw new InvalidOperationException("Không tìm thấy giải đấu đã chọn. Vui lòng tải lại danh sách.");
                if (tourney.Status == "Finished")
                    throw new InvalidOperationException("Giải đấu đã kết thúc, không thể thay đổi trận đấu hoặc khóa máy.");

                var match = _fallbackMatches.Find(m => m.MatchId == matchId && m.TournamentId == tournamentId);
                if (match is null)
                    throw new InvalidOperationException("Trận đấu không thuộc giải đấu đã chọn hoặc không còn tồn tại.");
                if (match.Status == "Finished")
                    throw new InvalidOperationException("Trận đấu đã kết thúc, không thể gán máy.");
                if (!string.IsNullOrWhiteSpace(match.AssignedStationIds))
                    throw new InvalidOperationException("Trận đấu đã được xếp cụm máy thi đấu từ trước.");

                var stationMap = DBStation.GetFallbackStationsSnapshot().ToDictionary(s => s.StationId, s => s);
                var names = new List<string>(ids.Length);
                foreach (int id in ids)
                {
                    if (stationMap.TryGetValue(id, out var st))
                    {
                        if (string.Equals(st.Status, "InUse", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException($"Máy {st.StationName} đang có khách. Vui lòng chuyển khách sang máy khác trước khi khóa giải đấu.");
                        if (!string.Equals(st.Status, "Available", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException($"Máy {st.StationName} không sẵn sàng ({st.Status}). Vui lòng chọn máy khác.");
                        names.Add(st.StationName);
                    }
                    else
                    {
                        names.Add($"PC-{id:D2}");
                    }
                }

                DBStation.UpdateMultipleStatusesFallback(ids, "TournamentLocked");
                match.AssignedStationIds = FormatStationAssignmentForStorage(names);
                tourney.Status = "Ongoing";
            }
        }

        public static string FormatStationAssignmentForStorage(IReadOnlyList<string> stationNames)
        {
            if (stationNames == null || stationNames.Count == 0)
                return string.Empty;

            string pretty = string.Join(", ", stationNames);
            if (pretty.Length <= 100)
                return pretty;

            string compact = string.Join(",", stationNames);
            if (compact.Length <= 100)
                return compact;

            return $"{stationNames[0]}..{stationNames[^1]} ({stationNames.Count} máy)";
        }

        /// <summary>
        /// Chuyển chuỗi AssignedStationIds (dạng ID '1,2,3' hoặc tên 'PC-01,PC-02') sang định dạng tên máy thân thiện 'PC-01, PC-02...'.
        /// </summary>
        public static string FormatAssignedStationsForDisplay(string? rawAssignedStations, IReadOnlyDictionary<int, string>? stationNameById = null)
        {
            if (string.IsNullOrWhiteSpace(rawAssignedStations))
                return "Chưa gán";

            var tokens = rawAssignedStations
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (tokens.Length == 0)
                return "Chưa gán";

            var formatted = new List<string>(tokens.Length);
            foreach (string token in tokens)
            {
                if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    if (stationNameById != null && stationNameById.TryGetValue(id, out string? name) && !string.IsNullOrWhiteSpace(name))
                        formatted.Add(name);
                    else
                        formatted.Add($"PC-{id:D2}");
                }
                else
                {
                    formatted.Add(token);
                }
            }

            return string.Join(", ", formatted);
        }

        /// <summary>
        /// Thuật toán tự động ghép cặp vòng sau (Single Elimination), xử lý số đội lẻ bằng vé BYE và vinh danh Nhà Vô Địch.
        /// </summary>
        public AdvanceRoundResult AutoAdvanceRound(int tournamentId)
        {
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                using var trans = conn.BeginTransaction();

                string status;
                string formatType;
                using (var tournamentCmd = new SqlCommand("""
                    SELECT Status, FormatType FROM dbo.Tournament WITH (UPDLOCK, HOLDLOCK)
                    WHERE TournamentId = @TournamentId;
                    """, conn, trans))
                {
                    tournamentCmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                    using var reader = tournamentCmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Không tìm thấy giải đấu đã chọn. Vui lòng tải lại danh sách.");
                    status = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                    formatType = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                }
                ValidateAdvanceRoundTournament(status, formatType);

                var allMatches = new List<TournamentMatch>();
                using (var matchesCmd = new SqlCommand("""
                    SELECT MatchId, TournamentId, RoundNumber, Team1Name, Team2Name,
                           WinnerTeamName, Score, AssignedStationIds, Status
                    FROM dbo.TournamentMatch WITH (UPDLOCK, HOLDLOCK)
                    WHERE TournamentId = @TournamentId ORDER BY RoundNumber, MatchId;
                    """, conn, trans))
                {
                    matchesCmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                    using var reader = matchesCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        allMatches.Add(new TournamentMatch
                        {
                            MatchId = reader.GetInt32(0),
                            TournamentId = reader.GetInt32(1),
                            RoundNumber = reader.GetInt32(2),
                            Team1Name = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                            Team2Name = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                            WinnerTeamName = reader.IsDBNull(5) ? null : reader.GetString(5),
                            Score = reader.IsDBNull(6) ? null : reader.GetString(6),
                            AssignedStationIds = reader.IsDBNull(7) ? null : reader.GetString(7),
                            Status = reader.IsDBNull(8) ? string.Empty : reader.GetString(8)
                        });
                    }
                }

                var result = BuildAdvanceRoundResult(tournamentId, allMatches);
                foreach (var match in result.CreatedMatches)
                {
                    using var insertCmd = new SqlCommand("""
                        INSERT INTO dbo.TournamentMatch
                            (TournamentId, RoundNumber, Team1Name, Team2Name,
                             WinnerTeamName, Score, AssignedStationIds, Status)
                        OUTPUT INSERTED.MatchId
                        VALUES (@TournamentId, @RoundNumber, @Team1Name, @Team2Name,
                                @WinnerTeamName, @Score, @AssignedStationIds, @Status);
                        """, conn, trans);
                    insertCmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                    insertCmd.Parameters.Add("@RoundNumber", SqlDbType.Int).Value = match.RoundNumber;
                    insertCmd.Parameters.Add("@Team1Name", SqlDbType.NVarChar, 100).Value = match.Team1Name;
                    insertCmd.Parameters.Add("@Team2Name", SqlDbType.NVarChar, 100).Value = match.Team2Name;
                    insertCmd.Parameters.Add("@WinnerTeamName", SqlDbType.NVarChar, 100).Value =
                        (object?)match.WinnerTeamName ?? DBNull.Value;
                    insertCmd.Parameters.Add("@Score", SqlDbType.NVarChar, 20).Value = match.Score!;
                    insertCmd.Parameters.Add("@AssignedStationIds", SqlDbType.NVarChar, 100).Value = DBNull.Value;
                    insertCmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = match.Status;
                    match.MatchId = Convert.ToInt32(insertCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                }

                using (var updateCmd = new SqlCommand(result.IsTournamentFinished
                    ? "UPDATE dbo.Tournament SET Status = N'Finished' WHERE TournamentId = @TournamentId;"
                    : "UPDATE dbo.Tournament SET Status = N'Ongoing' WHERE TournamentId = @TournamentId AND Status = N'Upcoming';",
                    conn, trans))
                {
                    updateCmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                    updateCmd.ExecuteNonQuery();
                }
                trans.Commit();
                return result;
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                // Validate and build the entire round before changing any offline state.
                lock (_fallbackTournaments)
                {
                    var tournament = _fallbackTournaments.Find(t => t.TournamentId == tournamentId)
                        ?? throw new InvalidOperationException("Không tìm thấy giải đấu đã chọn. Vui lòng tải lại danh sách.");
                    ValidateAdvanceRoundTournament(tournament.Status, tournament.FormatType);
                    var result = BuildAdvanceRoundResult(tournamentId,
                        _fallbackMatches.Where(m => m.TournamentId == tournamentId).ToList());
                    int lastMatchId = _fallbackMatches.Count == 0 ? 0 : _fallbackMatches.Max(m => m.MatchId);
                    if ((long)lastMatchId + result.CreatedMatches.Count > int.MaxValue)
                        throw new InvalidOperationException("Không thể tạo thêm mã trận đấu. Vui lòng kiểm tra dữ liệu.");
                    foreach (var match in result.CreatedMatches)
                        match.MatchId = ++lastMatchId;
                    _fallbackMatches.AddRange(result.CreatedMatches);
                    if (result.IsTournamentFinished)
                        tournament.Status = "Finished";
                    else if (tournament.Status == "Upcoming")
                        tournament.Status = "Ongoing";
                    return result;
                }
            }
        }

        private static void ValidateAdvanceRoundTournament(string status, string formatType)
        {
            if (string.Equals(status, "Finished", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Giải đấu đã kết thúc, không thể tạo thêm vòng đấu mới.");
            if (string.Equals(formatType, "RoundRobin", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Tính năng tự động tạo vòng sau chỉ áp dụng cho thể thức đấu loại (SingleElimination / DoubleElimination).");
        }

        private static AdvanceRoundResult BuildAdvanceRoundResult(int tournamentId, List<TournamentMatch> allMatches)
        {
            const string byeOpponent = "BYE (Miễn đấu)";
            if (allMatches.Count == 0)
                throw new InvalidOperationException("Giải đấu chưa có trận đấu nào. Vui lòng xếp cặp Vòng 1 trước.");

            int currentRound = allMatches.Max(m => m.RoundNumber);
            var currentRoundMatches = allMatches.Where(m => m.RoundNumber == currentRound)
                .OrderBy(m => m.MatchId).ToList();
            int unfinishedCount = currentRoundMatches.Count(m => !string.Equals(m.Status, "Finished", StringComparison.OrdinalIgnoreCase));
            if (unfinishedCount > 0)
                throw new InvalidOperationException($"Vòng {currentRound} vẫn còn {unfinishedCount} trận chưa kết thúc. Vui lòng cập nhật đủ kết quả trước khi tạo Vòng {(long)currentRound + 1}.");
            foreach (var match in currentRoundMatches)
            {
                if (string.IsNullOrWhiteSpace(match.WinnerTeamName))
                    throw new InvalidOperationException($"Trận #{match.MatchId} ở Vòng {currentRound} chưa có đội thắng.");
            }

            var winners = currentRoundMatches.Select(m => m.WinnerTeamName!.Trim()).ToList();
            if (winners.Distinct(StringComparer.OrdinalIgnoreCase).Count() != winners.Count)
                throw new InvalidOperationException($"Vòng {currentRound} có đội thắng bị trùng. Vui lòng kiểm tra lại kết quả trước khi tạo vòng sau.");
            if (winners.Count == 1)
            {
                return new AdvanceRoundResult
                {
                    TournamentId = tournamentId,
                    CompletedRound = currentRound,
                    NextRound = currentRound,
                    IsTournamentFinished = true,
                    ChampionTeamName = winners[0]
                };
            }
            if (currentRound == int.MaxValue)
                throw new InvalidOperationException("Số vòng đấu đã đạt giới hạn, không thể tạo thêm vòng mới.");

            int nextRound = currentRound + 1;
            string? byeTeam = null;
            if (winners.Count % 2 != 0)
            {
                var previousByeTeams = allMatches
                    .Where(m => string.Equals(m.Team2Name.Trim(), byeOpponent, StringComparison.OrdinalIgnoreCase))
                    .Select(m => m.Team1Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
                byeTeam = winners.LastOrDefault(w => !previousByeTeams.Contains(w)) ?? winners[^1];
                winners.Remove(byeTeam);
            }

            var createdMatches = new List<TournamentMatch>();
            for (int i = 0; i < winners.Count; i += 2)
            {
                createdMatches.Add(new TournamentMatch
                {
                    TournamentId = tournamentId,
                    RoundNumber = nextRound,
                    Team1Name = winners[i],
                    Team2Name = winners[i + 1],
                    WinnerTeamName = null,
                    Score = "0 - 0",
                    AssignedStationIds = null,
                    Status = "Pending"
                });
            }
            if (byeTeam != null)
            {
                createdMatches.Add(new TournamentMatch
                {
                    TournamentId = tournamentId,
                    RoundNumber = nextRound,
                    Team1Name = byeTeam,
                    Team2Name = byeOpponent,
                    WinnerTeamName = byeTeam,
                    Score = "1-0",
                    AssignedStationIds = null,
                    Status = "Finished"
                });
            }
            return new AdvanceRoundResult
            {
                TournamentId = tournamentId,
                CompletedRound = currentRound,
                NextRound = nextRound,
                ByeTeamName = byeTeam,
                CreatedMatches = createdMatches
            };
        }

        private static void RequireTournament(SqlConnection connection, SqlTransaction transaction, int tournamentId)
        {
            using var command = new SqlCommand("""
                SELECT Status FROM dbo.Tournament WITH (UPDLOCK, HOLDLOCK) WHERE TournamentId = @TournamentId;
                """, connection, transaction);
            command.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
            object? status = command.ExecuteScalar();
            if (status is null)
                throw new InvalidOperationException("Không tìm thấy giải đấu đã chọn. Vui lòng tải lại danh sách.");
            if (string.Equals(Convert.ToString(status, CultureInfo.InvariantCulture), "Finished", StringComparison.Ordinal))
                throw new InvalidOperationException("Giải đấu đã kết thúc, không thể thay đổi trận đấu hoặc khóa máy.");
        }

        private DataTable ReadTable(string sql, params SqlParameter[] parameters)
        {
            try
            {
                using var conn = _connectionFactory();
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddRange(parameters);
                using var adapter = new SqlDataAdapter(cmd);
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
            catch
            {
                var table = new DataTable();
                return table;
            }
        }

        /// <summary>
        /// Tạo nội dung văn bản biên bản cơ cấu giải thưởng Master Game, kéo tên giải đấu và đội vô địch thực tế từ CSDL.
        /// </summary>
        public string GeneratePrizeReport(int tournamentId, decimal totalPrizePool)
        {
            if (tournamentId <= 0)
                throw new ArgumentException("Mã giải đấu phải là số nguyên dương.", nameof(tournamentId));

            var allocations = TournamentPrizeService.CalculatePrizeDistribution(totalPrizePool);
            var (tournament, matches) = LoadTournamentAndMatchesForReport(tournamentId);
            var (championTeam, runnerUpTeam) = ResolveTopTeams(tournament, matches);

            var viCulture = CultureInfo.GetCultureInfo("vi-VN");
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== BIÊN BẢN CƠ CẤU GIẢI THƯỞNG — MASTER GAME ===");
            sb.AppendLine("Địa điểm: MASTER GAME — CƠ SỞ HÀ NỘI (KHU CÔNG NGHỆ CAO, HÀ NỘI)");
            sb.AppendLine($"Mã giải đấu: #{tournamentId} | Quỹ thưởng: {totalPrizePool.ToString("N0", viCulture)} VNĐ");
            if (tournament != null)
            {
                sb.AppendLine($"Tên giải đấu: {tournament.Title}");
                sb.AppendLine($"Bộ môn: {tournament.GameTitle} | Thể thức: {tournament.FormatType} | Trạng thái: {tournament.Status}");
                sb.AppendLine($"Ngày khởi tranh: {tournament.StartDate:dd/MM/yyyy}");
            }
            sb.AppendLine($"Đội vô địch: {(string.IsNullOrWhiteSpace(championTeam) ? "Đang thi đấu / Chưa xác định" : championTeam)}");
            if (!string.IsNullOrWhiteSpace(runnerUpTeam))
            {
                sb.AppendLine($"Đội á quân : {runnerUpTeam}");
            }
            sb.AppendLine("-------------------------------------------------");
            foreach (var item in allocations)
            {
                string recipient = item.Placement switch
                {
                    1 when !string.IsNullOrWhiteSpace(championTeam) => $" [{championTeam}]",
                    2 when !string.IsNullOrWhiteSpace(runnerUpTeam) => $" [{runnerUpTeam}]",
                    _ => string.Empty
                };
                sb.AppendLine($"{item.Title}{recipient}: {item.Percentage}% => {item.Amount.ToString("N0", viCulture)} VNĐ");
            }
            sb.AppendLine("-------------------------------------------------");
            return sb.ToString();
        }

        private (Tournament? Tournament, List<TournamentMatch> Matches) LoadTournamentAndMatchesForReport(int tournamentId)
        {
            bool opened = false;
            try
            {
                using var templateConn = _connectionFactory();
                SqlConnection conn = templateConn;
                bool ownsFastConn = false;
                if (!string.IsNullOrWhiteSpace(templateConn.ConnectionString))
                {
                    var builder = new SqlConnectionStringBuilder(templateConn.ConnectionString);
                    if (builder.ConnectTimeout > 3)
                    {
                        builder.ConnectTimeout = 3;
                        conn = new SqlConnection(builder.ConnectionString);
                        ownsFastConn = true;
                    }
                }

                try
                {
                    conn.Open();
                    opened = true;

                    Tournament? tournament = null;
                    using (var tCmd = new SqlCommand(
                        "SELECT TournamentId, Title, GameTitle, FormatType, PrizePool, Status, StartDate FROM dbo.Tournament WHERE TournamentId = @TournamentId;",
                        conn))
                    {
                        tCmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                        using var reader = tCmd.ExecuteReader();
                        if (reader.Read())
                        {
                            tournament = new Tournament
                            {
                                TournamentId = Convert.ToInt32(reader["TournamentId"], CultureInfo.InvariantCulture),
                                Title = reader["Title"].ToString() ?? string.Empty,
                                GameTitle = reader["GameTitle"].ToString() ?? string.Empty,
                                FormatType = reader["FormatType"].ToString() ?? "SingleElimination",
                                PrizePool = Convert.ToDecimal(reader["PrizePool"], CultureInfo.InvariantCulture),
                                Status = reader["Status"].ToString() ?? "Upcoming",
                                StartDate = Convert.ToDateTime(reader["StartDate"], CultureInfo.InvariantCulture)
                            };
                        }
                    }

                    var matches = new List<TournamentMatch>();
                    using (var mCmd = new SqlCommand(
                        "SELECT MatchId, TournamentId, RoundNumber, Team1Name, Team2Name, WinnerTeamName, Score, AssignedStationIds, Status FROM dbo.TournamentMatch WHERE TournamentId = @TournamentId ORDER BY RoundNumber, MatchId;",
                        conn))
                    {
                        mCmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                        using var reader = mCmd.ExecuteReader();
                        while (reader.Read())
                        {
                            matches.Add(new TournamentMatch
                            {
                                MatchId = Convert.ToInt32(reader["MatchId"], CultureInfo.InvariantCulture),
                                TournamentId = Convert.ToInt32(reader["TournamentId"], CultureInfo.InvariantCulture),
                                RoundNumber = Convert.ToInt32(reader["RoundNumber"], CultureInfo.InvariantCulture),
                                Team1Name = reader["Team1Name"].ToString() ?? string.Empty,
                                Team2Name = reader["Team2Name"].ToString() ?? string.Empty,
                                WinnerTeamName = reader["WinnerTeamName"] == DBNull.Value ? null : reader["WinnerTeamName"].ToString(),
                                Score = reader["Score"] == DBNull.Value ? null : reader["Score"].ToString(),
                                AssignedStationIds = reader["AssignedStationIds"] == DBNull.Value ? null : reader["AssignedStationIds"].ToString(),
                                Status = reader["Status"].ToString() ?? "Pending"
                            });
                        }
                    }

                    return (tournament, matches);
                }
                finally
                {
                    if (ownsFastConn)
                        conn.Dispose();
                }
            }
            catch when (!opened)
            {
                var tournament = _fallbackTournaments.Find(t => t.TournamentId == tournamentId);
                var matches = _fallbackMatches.FindAll(m => m.TournamentId == tournamentId);
                return (tournament, matches);
            }
        }

        private static (string? Champion, string? RunnerUp) ResolveTopTeams(Tournament? tournament, List<TournamentMatch> matches)
        {
            if (matches == null || matches.Count == 0)
                return (null, null);

            int highestRound = matches.Max(m => m.RoundNumber);
            var topRoundMatches = matches
                .Where(m => m.RoundNumber == highestRound)
                .OrderByDescending(m => m.MatchId)
                .ToList();

            var finalMatch = topRoundMatches.FirstOrDefault(m =>
                string.Equals(m.Status, "Finished", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(m.WinnerTeamName));

            if (finalMatch == null)
            {
                if (tournament != null && string.Equals(tournament.Status, "Finished", StringComparison.OrdinalIgnoreCase))
                {
                    finalMatch = matches
                        .Where(m => string.Equals(m.Status, "Finished", StringComparison.OrdinalIgnoreCase) &&
                                    !string.IsNullOrWhiteSpace(m.WinnerTeamName))
                        .OrderByDescending(m => m.RoundNumber)
                        .ThenByDescending(m => m.MatchId)
                        .FirstOrDefault();
                }
                if (finalMatch == null)
                    return (null, null);
            }

            bool isDefinitiveChampion =
                (tournament != null && string.Equals(tournament.Status, "Finished", StringComparison.OrdinalIgnoreCase)) ||
                topRoundMatches.Count == 1;

            if (!isDefinitiveChampion)
                return (null, null);

            string champion = finalMatch.WinnerTeamName!.Trim();
            string? opponent = string.Equals(finalMatch.Team1Name.Trim(), champion, StringComparison.OrdinalIgnoreCase)
                ? finalMatch.Team2Name.Trim()
                : finalMatch.Team1Name.Trim();

            if (string.IsNullOrWhiteSpace(opponent) ||
                opponent.Contains("BYE", StringComparison.OrdinalIgnoreCase))
            {
                opponent = null;
            }

            return (champion, opponent);
        }

        // =========================================================================
        // ĐỢT 5: LƯU SQL THẬT CHO BẢNG VINH DANH MVP (TournamentMvp)
        // =========================================================================
        private static readonly object _fallbackMvpLock = new();
        private static List<TournamentMvpEntry>? _fallbackMvps;
        private static int _fallbackNextMvpId = 1;

        private static List<TournamentMvpEntry> GetOrInitFallbackMvps()
        {
            if (_fallbackMvps == null)
            {
                _fallbackMvps = new List<TournamentMvpEntry>();
                foreach (var seed in CreateDefaultMvpSeed())
                {
                    seed.EntryId = _fallbackNextMvpId++;
                    _fallbackMvps.Add(seed);
                }
            }
            return _fallbackMvps;
        }

        internal static List<TournamentMvpEntry> CreateDefaultMvpSeed() => new()
        {
            new TournamentMvpEntry
            {
                PlayerName = "Nguyễn Minh Quân (QuanV)",
                TeamName = "Master Dragon",
                TournamentTitle = "Master Game Valorant Community Cup Mùa 1",
                GameTitle = "Valorant",
                Venue = TournamentLeaderboardService.DefaultVenue,
                MvpScore = 985,
                PrizeAmount = 5000000m,
                AchievementNote = "MVP Chung kết — ACS 312 | KDA 26/7/8",
                AwardedDate = new DateTime(2026, 10, 18)
            },
            new TournamentMvpEntry
            {
                PlayerName = "Trần Đức Anh (DuckA)",
                TeamName = "Alpha Cyber Gaming",
                TournamentTitle = "Master Game LoL Championship 2026",
                GameTitle = "League of Legends",
                Venue = TournamentLeaderboardService.DefaultVenue,
                MvpScore = 940,
                PrizeAmount = 3000000m,
                AchievementNote = "MVP Vòng Playoffs — 2 Pentakill tại dàn Maximum",
                AwardedDate = new DateTime(2026, 10, 25)
            },
            new TournamentMvpEntry
            {
                PlayerName = "Lê Quang Huy (HuyCS)",
                TeamName = "Nova Esports",
                TournamentTitle = "Master Game CS2 Arena Open",
                GameTitle = "CS2",
                Venue = TournamentLeaderboardService.DefaultVenue,
                MvpScore = 910,
                PrizeAmount = 2000000m,
                AchievementNote = "MVP Giải đấu — Rating 1.48 | 4 Clutch 1v3",
                AwardedDate = new DateTime(2026, 11, 2)
            },
            new TournamentMvpEntry
            {
                PlayerName = "Phạm Tuấn Kiệt (KietFC)",
                TeamName = "HaNoi Stars FC",
                TournamentTitle = "Master Game FC Online Weekend Cup",
                GameTitle = "FC Online",
                Venue = TournamentLeaderboardService.DefaultVenue,
                MvpScore = 865,
                PrizeAmount = 1500000m,
                AchievementNote = "Bất bại 6 trận liên tiếp tại dàn Master",
                AwardedDate = new DateTime(2026, 11, 10)
            },
            new TournamentMvpEntry
            {
                PlayerName = "Vũ Hoàng Long (LongSniper)",
                TeamName = "Phoenix Cyber",
                TournamentTitle = "Master Game Valorant Community Cup Mùa 1",
                GameTitle = "Valorant",
                Venue = TournamentLeaderboardService.DefaultVenue,
                MvpScore = 840,
                PrizeAmount = 1000000m,
                AchievementNote = "Top Frag Tứ kết & Bán kết",
                AwardedDate = new DateTime(2026, 10, 18)
            }
        };

        private static void EnsureTournamentMvpTable(SqlConnection conn)
        {
            const string sql = """
                IF OBJECT_ID('dbo.TournamentMvp', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.TournamentMvp (
                        EntryId INT IDENTITY(1,1) PRIMARY KEY,
                        TournamentId INT NULL,
                        PlayerName NVARCHAR(100) NOT NULL,
                        TeamName NVARCHAR(100) NOT NULL,
                        TournamentTitle NVARCHAR(150) NOT NULL,
                        GameTitle NVARCHAR(100) NOT NULL,
                        Venue NVARCHAR(200) NOT NULL DEFAULT N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)',
                        MvpScore INT NOT NULL CHECK (MvpScore > 0),
                        PrizeAmount DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (PrizeAmount >= 0),
                        AchievementNote NVARCHAR(255) NULL,
                        AwardedDate DATE NOT NULL,
                        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
                    );

                    INSERT INTO dbo.TournamentMvp (TournamentId, PlayerName, TeamName, TournamentTitle, GameTitle, Venue, MvpScore, PrizeAmount, AchievementNote, AwardedDate)
                    VALUES
                        (1, N'Nguyễn Minh Quân (QuanV)', N'Master Dragon', N'Master Game Valorant Community Cup Mùa 1', N'Valorant', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 985, 5000000, N'MVP Chung kết — ACS 312 | KDA 26/7/8', '2026-10-18'),
                        (2, N'Trần Đức Anh (DuckA)', N'Alpha Cyber Gaming', N'Master Game LoL Championship 2026', N'League of Legends', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 940, 3000000, N'MVP Vòng Playoffs — 2 Pentakill tại dàn Maximum', '2026-10-25'),
                        (NULL, N'Lê Quang Huy (HuyCS)', N'Nova Esports', N'Master Game CS2 Arena Open', N'CS2', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 910, 2000000, N'MVP Giải đấu — Rating 1.48 | 4 Clutch 1v3', '2026-11-02'),
                        (NULL, N'Phạm Tuấn Kiệt (KietFC)', N'HaNoi Stars FC', N'Master Game FC Online Weekend Cup', N'FC Online', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 865, 1500000, N'Bất bại 6 trận liên tiếp tại dàn Master', '2026-11-10'),
                        (1, N'Vũ Hoàng Long (LongSniper)', N'Phoenix Cyber', N'Master Game Valorant Community Cup Mùa 1', N'Valorant', N'Master Game - Cơ sở Hà Nội (Khu Công nghệ Cao, Hà Nội)', 840, 1000000, N'Top Frag Tứ kết & Bán kết', '2026-10-18');
                END
                """;
            using var cmd = new SqlCommand(sql, conn);
            cmd.ExecuteNonQuery();
        }

        public List<TournamentMvpEntry> GetAllMvps()
        {
            var list = new List<TournamentMvpEntry>();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureTournamentMvpTable(conn);

                const string sql = """
                    SELECT EntryId, TournamentId, PlayerName, TeamName, TournamentTitle, GameTitle,
                           Venue, MvpScore, PrizeAmount, AchievementNote, AwardedDate
                    FROM dbo.TournamentMvp
                    ORDER BY MvpScore DESC, PrizeAmount DESC, AwardedDate DESC, PlayerName ASC;
                    """;
                using var cmd = new SqlCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(new TournamentMvpEntry
                    {
                        EntryId = reader.GetInt32(0),
                        TournamentId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                        PlayerName = reader.GetString(2),
                        TeamName = reader.GetString(3),
                        TournamentTitle = reader.GetString(4),
                        GameTitle = reader.GetString(5),
                        Venue = reader.IsDBNull(6) ? TournamentLeaderboardService.DefaultVenue : reader.GetString(6),
                        MvpScore = reader.GetInt32(7),
                        PrizeAmount = reader.GetDecimal(8),
                        AchievementNote = reader.IsDBNull(9) ? string.Empty : reader.GetString(9),
                        AwardedDate = reader.GetDateTime(10)
                    });
                }
                return list;
            }
            catch when (!opened)
            {
                lock (_fallbackMvpLock)
                {
                    return GetOrInitFallbackMvps()
                        .OrderByDescending(e => e.MvpScore)
                        .ThenByDescending(e => e.PrizeAmount)
                        .ThenByDescending(e => e.AwardedDate)
                        .ThenBy(e => e.PlayerName, StringComparer.OrdinalIgnoreCase)
                        .Select(e => e.Clone())
                        .ToList();
                }
            }
        }

        public TournamentMvpEntry AddMvp(TournamentMvpEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            TournamentLeaderboardService.ValidateEntry(entry);

            var clean = new TournamentMvpEntry
            {
                TournamentId = entry.TournamentId,
                PlayerName = entry.PlayerName.Trim(),
                TeamName = entry.TeamName.Trim(),
                TournamentTitle = entry.TournamentTitle.Trim(),
                GameTitle = entry.GameTitle.Trim(),
                Venue = string.IsNullOrWhiteSpace(entry.Venue) ? TournamentLeaderboardService.DefaultVenue : entry.Venue.Trim(),
                MvpScore = entry.MvpScore,
                PrizeAmount = decimal.Round(entry.PrizeAmount, 0),
                AchievementNote = entry.AchievementNote?.Trim() ?? string.Empty,
                AwardedDate = entry.AwardedDate == default ? DateTime.Today : entry.AwardedDate.Date
            };

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureTournamentMvpTable(conn);

                const string sql = """
                    INSERT INTO dbo.TournamentMvp
                        (TournamentId, PlayerName, TeamName, TournamentTitle, GameTitle, Venue, MvpScore, PrizeAmount, AchievementNote, AwardedDate)
                    OUTPUT INSERTED.EntryId
                    VALUES
                        (@TournamentId, @PlayerName, @TeamName, @TournamentTitle, @GameTitle, @Venue, @MvpScore, @PrizeAmount, @AchievementNote, @AwardedDate);
                    """;
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = (object?)clean.TournamentId ?? DBNull.Value;
                cmd.Parameters.Add("@PlayerName", SqlDbType.NVarChar, 100).Value = clean.PlayerName;
                cmd.Parameters.Add("@TeamName", SqlDbType.NVarChar, 100).Value = clean.TeamName;
                cmd.Parameters.Add("@TournamentTitle", SqlDbType.NVarChar, 150).Value = clean.TournamentTitle;
                cmd.Parameters.Add("@GameTitle", SqlDbType.NVarChar, 100).Value = clean.GameTitle;
                cmd.Parameters.Add("@Venue", SqlDbType.NVarChar, 200).Value = clean.Venue;
                cmd.Parameters.Add("@MvpScore", SqlDbType.Int).Value = clean.MvpScore;
                var prizeParam = cmd.Parameters.Add("@PrizeAmount", SqlDbType.Decimal);
                prizeParam.Precision = 18;
                prizeParam.Scale = 2;
                prizeParam.Value = clean.PrizeAmount;
                cmd.Parameters.Add("@AchievementNote", SqlDbType.NVarChar, 255).Value = string.IsNullOrWhiteSpace(clean.AchievementNote) ? DBNull.Value : clean.AchievementNote;
                cmd.Parameters.Add("@AwardedDate", SqlDbType.Date).Value = clean.AwardedDate.Date;

                clean.EntryId = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                entry.EntryId = clean.EntryId;
                return clean.Clone();
            }
            catch when (!opened)
            {
                lock (_fallbackMvpLock)
                {
                    var store = GetOrInitFallbackMvps();
                    clean.EntryId = _fallbackNextMvpId++;
                    store.Add(clean);
                    entry.EntryId = clean.EntryId;
                    return clean.Clone();
                }
            }
        }

        public bool UpdateMvp(TournamentMvpEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (entry.EntryId <= 0)
                throw new ArgumentException("Mã bản ghi MVP không hợp lệ.", nameof(entry));
            TournamentLeaderboardService.ValidateEntry(entry);

            string cleanPlayer = entry.PlayerName.Trim();
            string cleanTeam = entry.TeamName.Trim();
            string cleanTitle = entry.TournamentTitle.Trim();
            string cleanGame = entry.GameTitle.Trim();
            string cleanVenue = string.IsNullOrWhiteSpace(entry.Venue) ? TournamentLeaderboardService.DefaultVenue : entry.Venue.Trim();
            decimal cleanPrize = decimal.Round(entry.PrizeAmount, 0);
            string cleanNote = entry.AchievementNote?.Trim() ?? string.Empty;
            DateTime cleanDate = entry.AwardedDate == default ? DateTime.Today : entry.AwardedDate.Date;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureTournamentMvpTable(conn);

                const string sql = """
                    UPDATE dbo.TournamentMvp
                    SET TournamentId = @TournamentId,
                        PlayerName = @PlayerName,
                        TeamName = @TeamName,
                        TournamentTitle = @TournamentTitle,
                        GameTitle = @GameTitle,
                        Venue = @Venue,
                        MvpScore = @MvpScore,
                        PrizeAmount = @PrizeAmount,
                        AchievementNote = @AchievementNote,
                        AwardedDate = @AwardedDate
                    WHERE EntryId = @EntryId;
                    """;
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = (object?)entry.TournamentId ?? DBNull.Value;
                cmd.Parameters.Add("@PlayerName", SqlDbType.NVarChar, 100).Value = cleanPlayer;
                cmd.Parameters.Add("@TeamName", SqlDbType.NVarChar, 100).Value = cleanTeam;
                cmd.Parameters.Add("@TournamentTitle", SqlDbType.NVarChar, 150).Value = cleanTitle;
                cmd.Parameters.Add("@GameTitle", SqlDbType.NVarChar, 100).Value = cleanGame;
                cmd.Parameters.Add("@Venue", SqlDbType.NVarChar, 200).Value = cleanVenue;
                cmd.Parameters.Add("@MvpScore", SqlDbType.Int).Value = entry.MvpScore;
                var prizeParam = cmd.Parameters.Add("@PrizeAmount", SqlDbType.Decimal);
                prizeParam.Precision = 18;
                prizeParam.Scale = 2;
                prizeParam.Value = cleanPrize;
                cmd.Parameters.Add("@AchievementNote", SqlDbType.NVarChar, 255).Value = string.IsNullOrWhiteSpace(cleanNote) ? DBNull.Value : cleanNote;
                cmd.Parameters.Add("@AwardedDate", SqlDbType.Date).Value = cleanDate;
                cmd.Parameters.Add("@EntryId", SqlDbType.Int).Value = entry.EntryId;

                return cmd.ExecuteNonQuery() > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackMvpLock)
                {
                    var store = GetOrInitFallbackMvps();
                    var existing = store.Find(e => e.EntryId == entry.EntryId);
                    if (existing == null) return false;

                    existing.TournamentId = entry.TournamentId;
                    existing.PlayerName = cleanPlayer;
                    existing.TeamName = cleanTeam;
                    existing.TournamentTitle = cleanTitle;
                    existing.GameTitle = cleanGame;
                    existing.Venue = cleanVenue;
                    existing.MvpScore = entry.MvpScore;
                    existing.PrizeAmount = cleanPrize;
                    existing.AchievementNote = cleanNote;
                    existing.AwardedDate = cleanDate;
                    return true;
                }
            }
        }

        public bool DeleteMvp(int entryId)
        {
            if (entryId <= 0) return false;

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureTournamentMvpTable(conn);

                const string sql = "DELETE FROM dbo.TournamentMvp WHERE EntryId = @EntryId;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@EntryId", SqlDbType.Int).Value = entryId;
                return cmd.ExecuteNonQuery() > 0;
            }
            catch when (!opened)
            {
                lock (_fallbackMvpLock)
                {
                    return GetOrInitFallbackMvps().RemoveAll(e => e.EntryId == entryId) > 0;
                }
            }
        }

        // =========================================================================
        // ĐĂNG KÝ GIẢI ĐẤU CỘNG ĐỒNG (TournamentRegistration) & XẾP CẶP TỰ ĐỘNG
        // =========================================================================
        private static readonly object _fallbackRegLock = new();
        private static List<TournamentRegistration>? _fallbackRegistrations;
        private static int _fallbackNextRegId = 1;

        private static List<TournamentRegistration> GetOrInitFallbackRegistrations()
        {
            if (_fallbackRegistrations == null)
            {
                _fallbackRegistrations = new List<TournamentRegistration>
                {
                    new()
                    {
                        RegistrationId = _fallbackNextRegId++,
                        TournamentId = 1,
                        UserId = 3,
                        Username = "gamer01",
                        PlayerFullName = "Nguyễn Hoàng Nam",
                        TeamName = "Master Dragon",
                        ContactPhone = "0981000001",
                        Note = "Đủ 5 thành viên, có mặt trước 30 phút",
                        Status = "Approved",
                        RegisteredAt = DateTime.Now.AddHours(-5)
                    },
                    new()
                    {
                        RegistrationId = _fallbackNextRegId++,
                        TournamentId = 1,
                        UserId = 4,
                        Username = "gamer02",
                        PlayerFullName = "Trần Minh Đức",
                        TeamName = "Nova Esports",
                        ContactPhone = "0981000002",
                        Note = "Đăng ký thi đấu bộ môn cộng đồng",
                        Status = "Registered",
                        RegisteredAt = DateTime.Now.AddHours(-2)
                    }
                };
            }
            return _fallbackRegistrations;
        }

        private static void EnsureTournamentRegistrationTable(SqlConnection conn, SqlTransaction? trans = null)
        {
            const string sql = """
                IF OBJECT_ID('dbo.TournamentRegistration', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.TournamentRegistration (
                        RegistrationId INT IDENTITY(1,1) PRIMARY KEY,
                        TournamentId INT NOT NULL,
                        UserId INT NULL,
                        Username NVARCHAR(50) NOT NULL,
                        PlayerFullName NVARCHAR(100) NOT NULL,
                        TeamName NVARCHAR(100) NOT NULL,
                        ContactPhone NVARCHAR(20) NULL,
                        Note NVARCHAR(255) NULL,
                        Status NVARCHAR(20) NOT NULL DEFAULT N'Registered',
                        RegisteredAt DATETIME NOT NULL DEFAULT GETDATE()
                    );
                END
                """;
            using var cmd = new SqlCommand(sql, conn, trans);
            cmd.ExecuteNonQuery();
        }

        /// <summary>
        /// Lấy danh sách các giải đấu cộng đồng đang mở đăng ký (Status = Upcoming).
        /// </summary>
        public List<Tournament> GetOpenTournamentsForRegistration()
        {
            return GetAll()
                .Where(t => string.Equals(t.Status, "Upcoming", StringComparison.OrdinalIgnoreCase))
                .OrderBy(t => t.StartDate)
                .ThenBy(t => t.TournamentId)
                .ToList();
        }

        public List<TournamentRegistration> GetRegistrationsByTournament(int tournamentId)
        {
            if (tournamentId <= 0) return new List<TournamentRegistration>();

            var list = new List<TournamentRegistration>();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureTournamentRegistrationTable(conn);

                const string sql = """
                    SELECT RegistrationId, TournamentId, UserId, Username, PlayerFullName,
                           TeamName, ContactPhone, Note, Status, RegisteredAt
                    FROM dbo.TournamentRegistration
                    WHERE TournamentId = @TournamentId
                    ORDER BY RegisteredAt DESC, RegistrationId DESC;
                    """;
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@TournamentId", SqlDbType.Int).Value = tournamentId;
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(ReadRegistration(reader));
                }
                return list;
            }
            catch when (!opened)
            {
                lock (_fallbackRegLock)
                {
                    return GetOrInitFallbackRegistrations()
                        .Where(r => r.TournamentId == tournamentId)
                        .OrderByDescending(r => r.RegisteredAt)
                        .ThenByDescending(r => r.RegistrationId)
                        .Select(CloneRegistration)
                        .ToList();
                }
            }
        }

        public List<TournamentRegistration> GetRegistrationsByUsername(string username)
        {
            if (string.IsNullOrWhiteSpace(username)) return new List<TournamentRegistration>();
            string cleanUser = username.Trim();

            var list = new List<TournamentRegistration>();
            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureTournamentRegistrationTable(conn);

                const string sql = """
                    SELECT RegistrationId, TournamentId, UserId, Username, PlayerFullName,
                           TeamName, ContactPhone, Note, Status, RegisteredAt
                    FROM dbo.TournamentRegistration
                    WHERE LOWER(LTRIM(RTRIM(Username))) = LOWER(@Username)
                    ORDER BY RegisteredAt DESC, RegistrationId DESC;
                    """;
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = cleanUser;
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(ReadRegistration(reader));
                }
                return list;
            }
            catch when (!opened)
            {
                lock (_fallbackRegLock)
                {
                    return GetOrInitFallbackRegistrations()
                        .Where(r => string.Equals(r.Username.Trim(), cleanUser, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(r => r.RegisteredAt)
                        .ThenByDescending(r => r.RegistrationId)
                        .Select(CloneRegistration)
                        .ToList();
                }
            }
        }

        public TournamentRegistration RegisterForTournament(
            int tournamentId,
            int? userId,
            string username,
            string playerFullName,
            string teamName,
            string? contactPhone = null,
            string? note = null,
            string initialStatus = "Registered")
        {
            if (tournamentId <= 0)
                throw new ArgumentException("Mã giải đấu không hợp lệ.", nameof(tournamentId));
            ValidateText(username, 50, "Tên tài khoản");
            ValidateText(teamName, 100, "Tên đội / Nickname thi đấu");

            string cleanUser = username.Trim();
            string cleanFullName = string.IsNullOrWhiteSpace(playerFullName) ? cleanUser : playerFullName.Trim();
            string cleanTeam = teamName.Trim();
            string cleanPhone = (contactPhone ?? string.Empty).Trim();
            string cleanNote = (note ?? string.Empty).Trim();
            string cleanStatus = initialStatus is "Approved" or "Cancelled" ? initialStatus : "Registered";

            if (cleanFullName.Length > 100) cleanFullName = cleanFullName[..100];
            if (cleanPhone.Length > 20) cleanPhone = cleanPhone[..20];
            if (cleanNote.Length > 255) cleanNote = cleanNote[..255];

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureTournamentRegistrationTable(conn);

                using (var tourneyCmd = new SqlCommand("SELECT Status FROM dbo.Tournament WHERE TournamentId = @Id;", conn))
                {
                    tourneyCmd.Parameters.Add("@Id", SqlDbType.Int).Value = tournamentId;
                    object? statusObj = tourneyCmd.ExecuteScalar();
                    if (statusObj == null || statusObj == DBNull.Value)
                        throw new InvalidOperationException("Không tìm thấy giải đấu đã chọn.");
                    string status = statusObj.ToString() ?? string.Empty;
                    if (!string.Equals(status, "Upcoming", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Giải đấu này đã đóng cổng đăng ký (chỉ nhận đăng ký khi giải ở trạng thái Upcoming).");
                }

                using (var dupCmd = new SqlCommand("""
                    SELECT COUNT(1) FROM dbo.TournamentRegistration
                    WHERE TournamentId = @Tid AND Status <> N'Cancelled'
                      AND (LOWER(LTRIM(RTRIM(TeamName))) = LOWER(@Team)
                           OR (@CheckUser = 1 AND LOWER(LTRIM(RTRIM(Username))) = LOWER(@User)));
                    """, conn))
                {
                    dupCmd.Parameters.Add("@Tid", SqlDbType.Int).Value = tournamentId;
                    dupCmd.Parameters.Add("@Team", SqlDbType.NVarChar, 100).Value = cleanTeam;
                    bool checkUser = !string.Equals(cleanUser, "walkin", StringComparison.OrdinalIgnoreCase);
                    dupCmd.Parameters.Add("@CheckUser", SqlDbType.Bit).Value = checkUser;
                    dupCmd.Parameters.Add("@User", SqlDbType.NVarChar, 50).Value = cleanUser;
                    if (Convert.ToInt32(dupCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                        throw new InvalidOperationException("Tài khoản hoặc tên đội này đã đăng ký giải đấu rồi.");
                }

                const string insertSql = """
                    INSERT INTO dbo.TournamentRegistration
                        (TournamentId, UserId, Username, PlayerFullName, TeamName, ContactPhone, Note, Status, RegisteredAt)
                    OUTPUT INSERTED.RegistrationId, INSERTED.RegisteredAt
                    VALUES
                        (@Tid, @Uid, @User, @FullName, @Team, @Phone, @Note, @Status, GETDATE());
                    """;
                using var insertCmd = new SqlCommand(insertSql, conn);
                insertCmd.Parameters.Add("@Tid", SqlDbType.Int).Value = tournamentId;
                insertCmd.Parameters.Add("@Uid", SqlDbType.Int).Value = userId.HasValue ? userId.Value : DBNull.Value;
                insertCmd.Parameters.Add("@User", SqlDbType.NVarChar, 50).Value = cleanUser;
                insertCmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = cleanFullName;
                insertCmd.Parameters.Add("@Team", SqlDbType.NVarChar, 100).Value = cleanTeam;
                insertCmd.Parameters.Add("@Phone", SqlDbType.NVarChar, 20).Value = string.IsNullOrEmpty(cleanPhone) ? DBNull.Value : cleanPhone;
                insertCmd.Parameters.Add("@Note", SqlDbType.NVarChar, 255).Value = string.IsNullOrEmpty(cleanNote) ? DBNull.Value : cleanNote;
                insertCmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = cleanStatus;

                int regId;
                DateTime regAt;
                using (var reader = insertCmd.ExecuteReader())
                {
                    reader.Read();
                    regId = reader.GetInt32(0);
                    regAt = reader.GetDateTime(1);
                }

                var created = new TournamentRegistration
                {
                    RegistrationId = regId,
                    TournamentId = tournamentId,
                    UserId = userId,
                    Username = cleanUser,
                    PlayerFullName = cleanFullName,
                    TeamName = cleanTeam,
                    ContactPhone = cleanPhone,
                    Note = cleanNote,
                    Status = cleanStatus,
                    RegisteredAt = regAt
                };
                TournamentCommunityHub.NotifyRegistrationChanged(tournamentId);
                return created;
            }
            catch (Exception ex) when (!opened && ex is not (ArgumentException or InvalidOperationException))
            {
                var tourney = _fallbackTournaments.Find(t => t.TournamentId == tournamentId);
                if (tourney == null)
                    throw new InvalidOperationException("Không tìm thấy giải đấu đã chọn.");
                if (!string.Equals(tourney.Status, "Upcoming", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Giải đấu này đã đóng cổng đăng ký (chỉ nhận đăng ký khi giải ở trạng thái Upcoming).");

                lock (_fallbackRegLock)
                {
                    var store = GetOrInitFallbackRegistrations();
                    bool checkUser = !string.Equals(cleanUser, "walkin", StringComparison.OrdinalIgnoreCase);
                    bool duplicate = store.Any(r =>
                        r.TournamentId == tournamentId &&
                        !string.Equals(r.Status, "Cancelled", StringComparison.OrdinalIgnoreCase) &&
                        (string.Equals(r.TeamName.Trim(), cleanTeam, StringComparison.OrdinalIgnoreCase) ||
                         (checkUser && string.Equals(r.Username.Trim(), cleanUser, StringComparison.OrdinalIgnoreCase))));
                    if (duplicate)
                        throw new InvalidOperationException("Tài khoản hoặc tên đội này đã đăng ký giải đấu rồi.");

                    var created = new TournamentRegistration
                    {
                        RegistrationId = _fallbackNextRegId++,
                        TournamentId = tournamentId,
                        UserId = userId,
                        Username = cleanUser,
                        PlayerFullName = cleanFullName,
                        TeamName = cleanTeam,
                        ContactPhone = cleanPhone,
                        Note = cleanNote,
                        Status = cleanStatus,
                        RegisteredAt = DateTime.Now
                    };
                    store.Add(created);
                    TournamentCommunityHub.NotifyRegistrationChanged(tournamentId);
                    return CloneRegistration(created);
                }
            }
        }

        public bool UpdateRegistrationStatus(int registrationId, string newStatus)
        {
            if (registrationId <= 0) return false;
            if (newStatus is not ("Registered" or "Approved" or "Cancelled"))
                throw new ArgumentException("Trạng thái đăng ký không hợp lệ.", nameof(newStatus));

            bool opened = false;
            try
            {
                using var conn = _connectionFactory();
                conn.Open();
                opened = true;
                EnsureTournamentRegistrationTable(conn);

                int tournamentId = 0;
                using (var tidCmd = new SqlCommand("SELECT TournamentId FROM dbo.TournamentRegistration WHERE RegistrationId = @Id;", conn))
                {
                    tidCmd.Parameters.Add("@Id", SqlDbType.Int).Value = registrationId;
                    object? tidObj = tidCmd.ExecuteScalar();
                    if (tidObj == null || tidObj == DBNull.Value) return false;
                    tournamentId = Convert.ToInt32(tidObj, CultureInfo.InvariantCulture);
                }

                using var cmd = new SqlCommand("UPDATE dbo.TournamentRegistration SET Status = @Status WHERE RegistrationId = @Id;", conn);
                cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = newStatus;
                cmd.Parameters.Add("@Id", SqlDbType.Int).Value = registrationId;
                bool ok = cmd.ExecuteNonQuery() > 0;
                if (ok) TournamentCommunityHub.NotifyRegistrationChanged(tournamentId);
                return ok;
            }
            catch when (!opened)
            {
                lock (_fallbackRegLock)
                {
                    var item = GetOrInitFallbackRegistrations().Find(r => r.RegistrationId == registrationId);
                    if (item == null) return false;
                    item.Status = newStatus;
                    TournamentCommunityHub.NotifyRegistrationChanged(item.TournamentId);
                    return true;
                }
            }
        }

        public bool CancelRegistrationByMember(int registrationId, string username)
        {
            if (registrationId <= 0 || string.IsNullOrWhiteSpace(username)) return false;
            string cleanUser = username.Trim();

            var mine = GetRegistrationsByUsername(cleanUser)
                .FirstOrDefault(r => r.RegistrationId == registrationId &&
                                     !string.Equals(r.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
            if (mine == null) return false;
            return UpdateRegistrationStatus(registrationId, "Cancelled");
        }

        /// <summary>
        /// Tự động xếp cặp Vòng 1 từ danh sách đội đã duyệt (hoặc đã đăng ký) của giải đấu.
        /// </summary>
        public List<TournamentMatch> CreateRound1MatchesFromRegistrations(int tournamentId)
        {
            if (tournamentId <= 0)
                throw new ArgumentException("Mã giải đấu không hợp lệ.", nameof(tournamentId));

            var existingMatches = GetMatchesByTournament(tournamentId);
            if (existingMatches.Any(m => m.RoundNumber == 1))
                throw new InvalidOperationException("Giải đấu đã có cặp đấu Vòng 1 rồi.");

            var regs = GetRegistrationsByTournament(tournamentId)
                .Where(r => !string.Equals(r.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var approved = regs
                .Where(r => string.Equals(r.Status, "Approved", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var pool = approved.Count >= 2 ? approved : regs;
            var teams = pool
                .Select(r => r.TeamName.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (teams.Count < 2)
                throw new InvalidOperationException("Cần ít nhất 2 đội đã đăng ký/duyệt để xếp cặp đấu Vòng 1.");

            var created = new List<TournamentMatch>();
            for (int i = 0; i < teams.Count; i += 2)
            {
                if (i + 1 < teams.Count)
                {
                    int matchId = CreateMatch(tournamentId, teams[i], teams[i + 1], 1);
                    created.Add(new TournamentMatch
                    {
                        MatchId = matchId,
                        TournamentId = tournamentId,
                        RoundNumber = 1,
                        Team1Name = teams[i],
                        Team2Name = teams[i + 1],
                        Score = "0 - 0",
                        Status = "Pending"
                    });
                }
                else
                {
                    int matchId = CreateMatch(tournamentId, teams[i], "BYE (Miễn đấu)", 1);
                    UpdateMatchScore(matchId, 1, 0, teams[i]);
                    created.Add(new TournamentMatch
                    {
                        MatchId = matchId,
                        TournamentId = tournamentId,
                        RoundNumber = 1,
                        Team1Name = teams[i],
                        Team2Name = "BYE (Miễn đấu)",
                        WinnerTeamName = teams[i],
                        Score = "1-0",
                        Status = "Finished"
                    });
                }
            }

            return created;
        }

        private static TournamentRegistration ReadRegistration(SqlDataReader reader) => new()
        {
            RegistrationId = reader.GetInt32(0),
            TournamentId = reader.GetInt32(1),
            UserId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
            Username = reader.GetString(3),
            PlayerFullName = reader.GetString(4),
            TeamName = reader.GetString(5),
            ContactPhone = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
            Note = reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
            Status = reader.GetString(8),
            RegisteredAt = reader.GetDateTime(9)
        };

        private static TournamentRegistration CloneRegistration(TournamentRegistration r) => new()
        {
            RegistrationId = r.RegistrationId,
            TournamentId = r.TournamentId,
            UserId = r.UserId,
            Username = r.Username,
            PlayerFullName = r.PlayerFullName,
            TeamName = r.TeamName,
            ContactPhone = r.ContactPhone,
            Note = r.Note,
            Status = r.Status,
            RegisteredAt = r.RegisteredAt
        };
    }
}
