using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Bản ghi thành tích tuyển thủ xuất sắc nhất (MVP) qua các giải đấu tại phòng máy Master Game.
    /// </summary>
    public sealed class TournamentMvpEntry
    {
        public int EntryId { get; set; }
        public int? TournamentId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public string TeamName { get; set; } = string.Empty;
        public string TournamentTitle { get; set; } = string.Empty;
        public string GameTitle { get; set; } = string.Empty;
        public string Venue { get; set; } = TournamentLeaderboardService.DefaultVenue;
        public int MvpScore { get; set; }
        public decimal PrizeAmount { get; set; }
        public string AchievementNote { get; set; } = string.Empty;
        public DateTime AwardedDate { get; set; } = DateTime.Today;

        public TournamentMvpEntry Clone() => new()
        {
            EntryId = EntryId,
            TournamentId = TournamentId,
            PlayerName = PlayerName,
            TeamName = TeamName,
            TournamentTitle = TournamentTitle,
            GameTitle = GameTitle,
            Venue = Venue,
            MvpScore = MvpScore,
            PrizeAmount = PrizeAmount,
            AchievementNote = AchievementNote,
            AwardedDate = AwardedDate
        };
    }

    /// <summary>
    /// Một dòng xếp hạng trên Bảng Vinh Danh Top MVP.
    /// </summary>
    public sealed class TournamentLeaderboardRankEntry
    {
        public int Rank { get; init; }
        public string MedalLabel { get; init; } = string.Empty;
        public TournamentMvpEntry Entry { get; init; } = new();
    }

    /// <summary>
    /// Dịch vụ quản lý, xếp hạng và xuất/in Bảng Vinh Danh Top MVP & Thành Tích Giải Đấu Master Game.
    /// Hỗ trợ lưu bền vững trực tiếp xuống SQL Server qua DBTournament hoặc chạy độc lập trong bộ nhớ khi test.
    /// </summary>
    public class TournamentLeaderboardService
    {
        public static string DefaultVenue => CenterProfileService.Current.FullVenueLabel;

        private readonly DBTournament? _dbTournament;
        private readonly List<TournamentMvpEntry> _entries = new();
        private int _nextEntryId = 1;

        public bool IsDatabaseBacked => _dbTournament != null;

        public TournamentLeaderboardService(bool loadSampleData = true)
        {
            if (loadSampleData)
            {
                SeedDefaultMasterGameMvps();
            }
        }

        public TournamentLeaderboardService(DBTournament dbTournament)
        {
            _dbTournament = dbTournament ?? throw new ArgumentNullException(nameof(dbTournament));
            ReloadFromDatabase();
        }

        private void SeedDefaultMasterGameMvps()
        {
            foreach (var item in DBTournament.CreateDefaultMvpSeed())
            {
                AddEntry(item);
            }
        }

        public void ReloadFromDatabase()
        {
            if (_dbTournament == null)
                return;

            var loaded = _dbTournament.GetAllMvps();
            _entries.Clear();
            _entries.AddRange(loaded.Select(e => e.Clone()));
            _nextEntryId = _entries.Count > 0 ? _entries.Max(e => e.EntryId) + 1 : 1;
        }

        public IReadOnlyList<TournamentMvpEntry> GetAllEntries()
        {
            if (_dbTournament != null)
            {
                ReloadFromDatabase();
            }
            return _entries.Select(e => e.Clone()).ToList();
        }

        public TournamentMvpEntry AddEntry(TournamentMvpEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ValidateEntry(entry);

            if (_dbTournament != null)
            {
                var persisted = _dbTournament.AddMvp(entry);
                ReloadFromDatabase();
                return persisted;
            }

            var stored = new TournamentMvpEntry
            {
                EntryId = _nextEntryId++,
                TournamentId = entry.TournamentId,
                PlayerName = entry.PlayerName.Trim(),
                TeamName = entry.TeamName.Trim(),
                TournamentTitle = entry.TournamentTitle.Trim(),
                GameTitle = entry.GameTitle.Trim(),
                Venue = string.IsNullOrWhiteSpace(entry.Venue) ? DefaultVenue : entry.Venue.Trim(),
                MvpScore = entry.MvpScore,
                PrizeAmount = decimal.Round(entry.PrizeAmount, 0),
                AchievementNote = entry.AchievementNote?.Trim() ?? string.Empty,
                AwardedDate = entry.AwardedDate == default ? DateTime.Today : entry.AwardedDate.Date
            };

            _entries.Add(stored);
            return stored.Clone();
        }

        public bool UpdateEntry(TournamentMvpEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (entry.EntryId <= 0)
                throw new ArgumentException("Invalid MVP entry ID.", nameof(entry));
            ValidateEntry(entry);

            if (_dbTournament != null)
            {
                bool updated = _dbTournament.UpdateMvp(entry);
                if (updated) ReloadFromDatabase();
                return updated;
            }

            var existing = _entries.Find(e => e.EntryId == entry.EntryId);
            if (existing == null)
                return false;

            existing.TournamentId = entry.TournamentId;
            existing.PlayerName = entry.PlayerName.Trim();
            existing.TeamName = entry.TeamName.Trim();
            existing.TournamentTitle = entry.TournamentTitle.Trim();
            existing.GameTitle = entry.GameTitle.Trim();
            existing.Venue = string.IsNullOrWhiteSpace(entry.Venue) ? DefaultVenue : entry.Venue.Trim();
            existing.MvpScore = entry.MvpScore;
            existing.PrizeAmount = decimal.Round(entry.PrizeAmount, 0);
            existing.AchievementNote = entry.AchievementNote?.Trim() ?? string.Empty;
            existing.AwardedDate = entry.AwardedDate == default ? DateTime.Today : entry.AwardedDate.Date;
            return true;
        }

        public bool RemoveEntry(int entryId)
        {
            if (_dbTournament != null)
            {
                bool deleted = _dbTournament.DeleteMvp(entryId);
                if (deleted) ReloadFromDatabase();
                return deleted;
            }

            return _entries.RemoveAll(e => e.EntryId == entryId) > 0;
        }

        public static void ValidateEntry(TournamentMvpEntry entry)
        {
            if (string.IsNullOrWhiteSpace(entry.PlayerName))
                throw new ArgumentException("MVP player name cannot be empty.", nameof(entry));
            if (entry.PlayerName.Trim().Length > 100)
                throw new ArgumentException("MVP player name cannot exceed 100 characters.", nameof(entry));

            if (string.IsNullOrWhiteSpace(entry.TeamName))
                throw new ArgumentException("Team name cannot be empty.", nameof(entry));
            if (entry.TeamName.Trim().Length > 100)
                throw new ArgumentException("Team name cannot exceed 100 characters.", nameof(entry));

            if (string.IsNullOrWhiteSpace(entry.TournamentTitle))
                throw new ArgumentException("Tournament title cannot be empty.", nameof(entry));
            if (entry.TournamentTitle.Trim().Length > 150)
                throw new ArgumentException("Tournament title cannot exceed 150 characters.", nameof(entry));

            if (string.IsNullOrWhiteSpace(entry.GameTitle))
                throw new ArgumentException("Game title cannot be empty.", nameof(entry));
            if (entry.GameTitle.Trim().Length > 100)
                throw new ArgumentException("Game title cannot exceed 100 characters.", nameof(entry));

            if (entry.MvpScore <= 0)
                throw new ArgumentException("MVP score must be greater than 0.", nameof(entry));

            if (entry.PrizeAmount < 0)
                throw new ArgumentException("Prize amount cannot be negative.", nameof(entry));
        }

        public IReadOnlyList<string> GetDistinctGames()
        {
            var source = _dbTournament != null ? GetAllEntries() : _entries;
            return source.Select(e => e.GameTitle)
                .Where(g => !string.IsNullOrWhiteSpace(g))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public IReadOnlyList<TournamentLeaderboardRankEntry> GetRankedEntries(
            string? gameFilter = null,
            string? searchKeyword = null)
        {
            IEnumerable<TournamentMvpEntry> query = _dbTournament != null ? GetAllEntries() : _entries;

            if (!string.IsNullOrWhiteSpace(gameFilter) &&
                !string.Equals(gameFilter.Trim(), "All", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(gameFilter.Trim(), "Tất cả", StringComparison.OrdinalIgnoreCase))
            {
                string filter = gameFilter.Trim();
                query = query.Where(e => string.Equals(e.GameTitle, filter, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(searchKeyword))
            {
                string keyword = searchKeyword.Trim();
                query = query.Where(e =>
                    e.PlayerName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    e.TeamName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    e.TournamentTitle.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    e.AchievementNote.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = query
                .OrderByDescending(e => e.MvpScore)
                .ThenByDescending(e => e.PrizeAmount)
                .ThenByDescending(e => e.AwardedDate)
                .ThenBy(e => e.PlayerName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var ranked = new List<TournamentLeaderboardRankEntry>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
            {
                int rank = i + 1;
                ranked.Add(new TournamentLeaderboardRankEntry
                {
                    Rank = rank,
                    MedalLabel = FormatRankLabel(rank),
                    Entry = ordered[i].Clone()
                });
            }

            return ranked;
        }

        public IReadOnlyList<TournamentLeaderboardRankEntry> GetTopPodium(int topCount = 3, string? gameFilter = null)
        {
            if (topCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(topCount), "Top count must be greater than 0.");

            return GetRankedEntries(gameFilter).Take(topCount).ToList();
        }

        public static string FormatRankLabel(int rank) => rank switch
        {
            1 => "Top 1",
            2 => "Top 2",
            3 => "Top 3",
            _ => $"#{rank}"
        };

        /// <summary>
        /// Tạo văn bản bảng vinh danh Top 1, Top 2, Top 3 kèm tiền thưởng và điểm vinh danh để in hoặc xuất file .txt.
        /// </summary>
        public string BuildHallOfFameExportText(string? gameFilter = null, int topCount = 3, DateTime? generatedAt = null)
        {
            var topEntries = GetTopPodium(topCount, gameFilter);
            DateTime timestamp = generatedAt ?? DateTime.Now;
            string scope = string.IsNullOrWhiteSpace(gameFilter) ||
                           string.Equals(gameFilter, "All", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(gameFilter, "Tất cả", StringComparison.OrdinalIgnoreCase)
                ? "All Tournament Games"
                : $"Game: {gameFilter.Trim()}";

            var sb = new StringBuilder();
            sb.AppendLine("========================================================================");
            sb.AppendLine($"        TOP MVP HALL OF FAME & ACHIEVEMENTS - {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()}");
            sb.AppendLine("========================================================================");
            sb.AppendLine($"Venue    : {DefaultVenue}");
            sb.AppendLine($"Scope    : {scope}");
            sb.AppendLine($"Exported : {timestamp:dd/MM/yyyy HH:mm}");
            sb.AppendLine("------------------------------------------------------------------------");

            if (topEntries.Count == 0)
            {
                sb.AppendLine("No MVP player records found in the Hall of Fame.");
            }
            else
            {
                foreach (var item in topEntries)
                {
                    var e = item.Entry;
                    sb.AppendLine($"{item.MedalLabel} | Player: {e.PlayerName} - Team: {e.TeamName}");
                    sb.AppendLine($"   Tournament  : {e.TournamentTitle} ({e.GameTitle})");
                    sb.AppendLine($"   MVP Score   : {e.MvpScore:N0} pts");
                    sb.AppendLine($"   Prize       : {e.PrizeAmount:N0} VND");
                    if (!string.IsNullOrWhiteSpace(e.AchievementNote))
                    {
                        sb.AppendLine($"   Achievement : {e.AchievementNote}");
                    }
                    sb.AppendLine($"   Award Date  : {e.AwardedDate:dd/MM/yyyy}");
                    sb.AppendLine("------------------------------------------------------------------------");
                }

                decimal totalPrize = topEntries.Sum(x => x.Entry.PrizeAmount);
                int totalScore = topEntries.Sum(x => x.Entry.MvpScore);
                sb.AppendLine($"Total Prize (Top {topEntries.Count}): {totalPrize:N0} VND");
                sb.AppendLine($"Total MVP Score (Top {topEntries.Count}): {totalScore:N0} pts");
            }

            sb.AppendLine("========================================================================");
            return sb.ToString();
        }

        /// <summary>
        /// Tạo nội dung CSV chuẩn UTF-8 phục vụ xuất bảng vinh danh Top 1, Top 2, Top 3 sang Excel.
        /// </summary>
        public string BuildCsvExportText(string? gameFilter = null, int topCount = 3)
        {
            var topEntries = GetTopPodium(topCount, gameFilter);
            var sb = new StringBuilder();
            sb.AppendLine("Rank,MvpPlayer,Team,Tournament,Game,MvpScore,PrizeVND,Achievement,AwardDate,Venue");

            foreach (var item in topEntries)
            {
                var e = item.Entry;
                sb.AppendLine(string.Join(",",
                    EscapeCsv($"Top {item.Rank}"),
                    EscapeCsv(e.PlayerName),
                    EscapeCsv(e.TeamName),
                    EscapeCsv(e.TournamentTitle),
                    EscapeCsv(e.GameTitle),
                    e.MvpScore.ToString(CultureInfo.InvariantCulture),
                    e.PrizeAmount.ToString("F0", CultureInfo.InvariantCulture),
                    EscapeCsv(e.AchievementNote),
                    e.AwardedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    EscapeCsv(e.Venue)));
            }

            return sb.ToString();
        }

        public void ExportLeaderboardToFile(string filePath, string? gameFilter = null, int topCount = 3)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("Export file path cannot be empty.", nameof(filePath));

            string fullPath = Path.GetFullPath(filePath);
            string? dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string content = string.Equals(Path.GetExtension(fullPath), ".csv", StringComparison.OrdinalIgnoreCase)
                ? BuildCsvExportText(gameFilter, topCount)
                : BuildHallOfFameExportText(gameFilter, topCount);

            File.WriteAllText(fullPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static string EscapeCsv(string? value)
        {
            string text = value ?? string.Empty;
            if (text.Contains(',') || text.Contains('"') || text.Contains('\n') || text.Contains('\r'))
            {
                return $"\"{text.Replace("\"", "\"\"")}\"";
            }
            return text;
        }
    }

    /// <summary>
    /// Hộp thoại Bảng Vinh Danh Top MVP & Thành Tích Giải Đấu tại phòng máy Master Game (Cơ sở Hà Nội).
    /// </summary>
    public class FormTournamentLeaderboard : Form
    {
        private readonly TournamentLeaderboardService _service;
        private readonly Tournament? _prefillTournament;
        private Func<string, string, MessageBoxButtons, MessageBoxIcon, DialogResult>? _promptHandler;
        private List<TournamentLeaderboardRankEntry> _currentRanked = new();
        private int? _selectedEntryId;
        private bool _bindingGrid;

        private readonly Label _lblTop1Player = new();
        private readonly Label _lblTop1Details = new();
        private readonly Label _lblTop2Player = new();
        private readonly Label _lblTop2Details = new();
        private readonly Label _lblTop3Player = new();
        private readonly Label _lblTop3Details = new();

        private readonly TextBox _txtPlayerName = new();
        private readonly TextBox _txtTeamName = new();
        private readonly TextBox _txtTournamentTitle = new();
        private readonly ComboBox _cboGameTitle = new();
        private readonly NumericUpDown _numMvpScore = new();
        private readonly NumericUpDown _numPrizeAmount = new();
        private readonly TextBox _txtAchievementNote = new();
        private readonly DateTimePicker _dtpAwardedDate = new();
        private readonly Button _btnAddMvp = new();
        private readonly Button _btnUpdateMvp = new();
        private readonly Button _btnDeleteMvp = new();
        private readonly Button _btnClearForm = new();

        private readonly ComboBox _cboFilterGame = new();
        private readonly TextBox _txtSearch = new();
        private readonly Label _lblTotalSummary = new();
        private readonly DataGridView _dgvLeaderboard = new();

        private readonly Button _btnExportTxt = new();
        private readonly Button _btnExportCsv = new();
        private readonly Button _btnPrintTop3 = new();
        private readonly Button _btnClose = new();

        private string _pendingPrintContent = string.Empty;
        private int _pendingPrintCharIndex;

        public TournamentLeaderboardService Service => _service;

        public string CurrentGameFilter => _cboFilterGame.SelectedItem?.ToString() ?? "All";

        public FormTournamentLeaderboard() : this(new DBTournament(), null)
        {
        }

        public FormTournamentLeaderboard(DBTournament dbTournament, Tournament? selectedTournament = null)
            : this(new TournamentLeaderboardService(dbTournament ?? throw new ArgumentNullException(nameof(dbTournament))), selectedTournament)
        {
        }

        public FormTournamentLeaderboard(TournamentLeaderboardService service)
            : this(service, null)
        {
        }

        private FormTournamentLeaderboard(TournamentLeaderboardService service, Tournament? selectedTournament)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _prefillTournament = selectedTournament;

            Text = $"Top MVP Hall of Fame & Achievements - {CenterProfileService.Current.DisplayCenterName}";
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1140, 720);
            MinimumSize = new Size(980, 650);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiThemeHelper.CanvasLight;
            ForeColor = UiThemeHelper.TextPrimary;
            Font = new Font("Segoe UI", 9.5f);

            InitializeLayout();
            UiThemeHelper.StyleSecondaryForm(this);
            ReapplySemanticButtonStyles();
            PopulateGameFilters();
            RefreshLeaderboard();
            ApplyPrefillTournament();
        }

        internal void SetPromptHandler(Func<string, string, MessageBoxButtons, MessageBoxIcon, DialogResult>? handler)
        {
            _promptHandler = handler;
        }

        private DialogResult ShowMessage(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            if (_promptHandler != null)
                return _promptHandler(text, caption, buttons, icon);

            return MessageBox.Show(this, text, caption, buttons, icon);
        }

        private void ApplyPrefillTournament()
        {
            if (_prefillTournament == null)
                return;

            _txtTournamentTitle.Text = _prefillTournament.Title;
            if (!string.IsNullOrWhiteSpace(_prefillTournament.GameTitle))
            {
                _cboGameTitle.Text = _prefillTournament.GameTitle;
            }
            if (_prefillTournament.PrizePool > 0)
            {
                decimal suggestedPrize = Math.Min(_numPrizeAmount.Maximum, decimal.Round(_prefillTournament.PrizePool * 0.5m, 0));
                _numPrizeAmount.Value = Math.Max(_numPrizeAmount.Minimum, suggestedPrize);
            }
        }

        private void InitializeLayout()
        {
            // 1. Header Slate Dark + Gold accent
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 74,
                BackColor = UiThemeHelper.HeaderDark,
                Padding = new Padding(20, 12, 20, 10)
            };

            var lblTitle = new Label
            {
                Text = "TOP MVP HALL OF FAME & TOURNAMENT ACHIEVEMENTS",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.FromArgb(250, 204, 21),
                AutoSize = true,
                Location = new Point(20, 12)
            };

            var lblSubtitle = new Label
            {
                Text = TournamentLeaderboardService.DefaultVenue,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = Color.FromArgb(203, 213, 225),
                AutoSize = true,
                Location = new Point(22, 42)
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);

            // 2. Top 3 Podium Cards
            var tblPodium = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 122,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(14, 10, 14, 6),
                BackColor = UiThemeHelper.CanvasLight
            };
            tblPodium.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tblPodium.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tblPodium.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));

            tblPodium.Controls.Add(
                CreatePodiumCard("TOP 1 - MVP CHAMPION", Color.FromArgb(255, 251, 235), Color.FromArgb(202, 138, 4), _lblTop1Player, _lblTop1Details),
                0, 0);
            tblPodium.Controls.Add(
                CreatePodiumCard("TOP 2 - MVP RUNNER-UP", UiThemeHelper.SurfaceWhite, UiThemeHelper.TextSecondary, _lblTop2Player, _lblTop2Details),
                1, 0);
            tblPodium.Controls.Add(
                CreatePodiumCard("TOP 3 - 3RD PLACE MVP", Color.FromArgb(255, 247, 237), Color.FromArgb(180, 83, 9), _lblTop3Player, _lblTop3Details),
                2, 0);

            // 3. Footer Action Bar
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Size = new Size(1120, 58),
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(16, 10, 16, 10)
            };

            ConfigureActionButton(_btnExportTxt, "Export Top 3 (.txt)", Color.FromArgb(22, 163, 74), Color.White, 210);
            _btnExportTxt.Name = "btnExportTxt";
            _btnExportTxt.Location = new Point(16, 11);
            _btnExportTxt.Click += BtnExportTxt_Click;

            ConfigureActionButton(_btnExportCsv, "Export Excel (.csv)", UiThemeHelper.AccentBlue, Color.White, 155);
            _btnExportCsv.Name = "btnExportCsv";
            _btnExportCsv.Location = new Point(236, 11);
            _btnExportCsv.Click += BtnExportCsv_Click;

            ConfigureActionButton(_btnPrintTop3, "Print Top 3 Hall of Fame", Color.FromArgb(124, 58, 237), Color.White, 200);
            _btnPrintTop3.Name = "btnPrintTop3";
            _btnPrintTop3.Location = new Point(401, 11);
            _btnPrintTop3.Click += BtnPrintTop3_Click;

            ConfigureActionButton(_btnClose, "Close", UiThemeHelper.SurfaceWhite, UiThemeHelper.TextPrimary, 95);
            _btnClose.Name = "btnClose";
            _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnClose.Location = new Point(pnlFooter.Width - 111, 11);
            _btnClose.Click += (_, _) => Close();

            pnlFooter.Controls.Add(_btnExportTxt);
            pnlFooter.Controls.Add(_btnExportCsv);
            pnlFooter.Controls.Add(_btnPrintTop3);
            pnlFooter.Controls.Add(_btnClose);

            // 4. Main Content (Left Input Form + Right Leaderboard Grid)
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 6, 14, 10),
                BackColor = UiThemeHelper.CanvasLight
            };

            var grpInput = BuildInputGroup();
            grpInput.Dock = DockStyle.Left;
            grpInput.Width = 345;

            var pnlSpacer = new Panel { Dock = DockStyle.Left, Width = 12 };

            var grpGrid = BuildLeaderboardGroup();
            grpGrid.Dock = DockStyle.Fill;

            pnlBody.Controls.Add(grpGrid);
            pnlBody.Controls.Add(pnlSpacer);
            pnlBody.Controls.Add(grpInput);

            Controls.Add(pnlBody);
            Controls.Add(tblPodium);
            Controls.Add(pnlHeader);
            Controls.Add(pnlFooter);
        }

        private void ReapplySemanticButtonStyles()
        {
            UiThemeHelper.StylePrimaryButton(_btnAddMvp);
            UiThemeHelper.StyleSecondaryButton(_btnUpdateMvp);
            UiThemeHelper.StyleDangerButton(_btnDeleteMvp);
            UiThemeHelper.StyleSecondaryButton(_btnClearForm);
            UiThemeHelper.StyleSecondaryButton(_btnClose);
            UiThemeHelper.StylePrimaryButton(_btnExportCsv);
        }

        private static Panel CreatePodiumCard(string badgeTitle, Color bgColor, Color accentColor, Label lblPlayer, Label lblDetails)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(6, 0, 6, 0),
                BackColor = bgColor,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(12, 8, 12, 8)
            };

            var lblHeader = new Label
            {
                Text = badgeTitle,
                Font = new Font("Segoe UI", 8.75f, FontStyle.Bold),
                ForeColor = accentColor,
                Dock = DockStyle.Top,
                Height = 20
            };

            lblPlayer.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            lblPlayer.ForeColor = UiThemeHelper.TextPrimary;
            lblPlayer.Dock = DockStyle.Top;
            lblPlayer.Height = 24;
            lblPlayer.Text = "-- None --";

            lblDetails.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            lblDetails.ForeColor = UiThemeHelper.TextSecondary;
            lblDetails.Dock = DockStyle.Fill;
            lblDetails.Text = "MVP Score: 0 | Prize: 0 VND";

            card.Controls.Add(lblDetails);
            card.Controls.Add(lblPlayer);
            card.Controls.Add(lblHeader);
            return card;
        }

        private GroupBox BuildInputGroup()
        {
            var grp = new GroupBox
            {
                Text = "Record & Update MVP Player",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(10)
            };

            var pnlScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            int y = 6;

            y = AddLabeledControl(pnlScroll, "MVP Player Name:", _txtPlayerName, "txtPlayerName", y);
            y = AddLabeledControl(pnlScroll, "Team:", _txtTeamName, "txtTeamName", y);
            y = AddLabeledControl(pnlScroll, "Tournament Title:", _txtTournamentTitle, "txtTournamentTitle", y);

            _cboGameTitle.DropDownStyle = ComboBoxStyle.DropDown;
            _cboGameTitle.Items.AddRange(new object[] { "Valorant", "League of Legends", "CS2", "FC Online", "Dota 2" });
            _cboGameTitle.SelectedIndex = 0;
            y = AddLabeledControl(pnlScroll, "Game Title:", _cboGameTitle, "cboGameTitle", y);

            _numMvpScore.Minimum = 1;
            _numMvpScore.Maximum = 100000;
            _numMvpScore.Value = 850;
            _numMvpScore.Increment = 10;
            y = AddLabeledControl(pnlScroll, "MVP Score:", _numMvpScore, "numMvpScore", y);

            _numPrizeAmount.Minimum = 0;
            _numPrizeAmount.Maximum = 1000000000;
            _numPrizeAmount.Value = 2000000;
            _numPrizeAmount.Increment = 100000;
            _numPrizeAmount.ThousandsSeparator = true;
            y = AddLabeledControl(pnlScroll, "Prize Amount (VND):", _numPrizeAmount, "numPrizeAmount", y);

            _dtpAwardedDate.Format = DateTimePickerFormat.Custom;
            _dtpAwardedDate.CustomFormat = "dd/MM/yyyy";
            _dtpAwardedDate.Value = DateTime.Today;
            y = AddLabeledControl(pnlScroll, "Award Date:", _dtpAwardedDate, "dtpAwardedDate", y);

            y = AddLabeledControl(pnlScroll, "Achievement / Notes:", _txtAchievementNote, "txtAchievementNote", y);

            ConfigureActionButton(_btnAddMvp, "Add MVP", UiThemeHelper.AccentBlue, Color.White, 146);
            _btnAddMvp.Name = "btnAddMvp";
            _btnAddMvp.Location = new Point(4, y + 6);
            _btnAddMvp.Click += BtnAddMvp_Click;

            ConfigureActionButton(_btnUpdateMvp, "Update MVP", UiThemeHelper.SurfaceWhite, UiThemeHelper.TextPrimary, 146);
            _btnUpdateMvp.Name = "btnUpdateMvp";
            _btnUpdateMvp.Location = new Point(158, y + 6);
            _btnUpdateMvp.Click += BtnUpdateMvp_Click;

            ConfigureActionButton(_btnDeleteMvp, "Delete Selected", UiThemeHelper.StatusMaintenance, Color.White, 146);
            _btnDeleteMvp.Name = "btnDeleteMvp";
            _btnDeleteMvp.Location = new Point(4, y + 48);
            _btnDeleteMvp.Click += BtnDeleteMvp_Click;

            ConfigureActionButton(_btnClearForm, "Clear Form", UiThemeHelper.SurfaceWhite, UiThemeHelper.TextPrimary, 146);
            _btnClearForm.Name = "btnClearForm";
            _btnClearForm.Location = new Point(158, y + 48);
            _btnClearForm.Click += (_, _) =>
            {
                _selectedEntryId = null;
                ClearInputFields();
                ApplyPrefillTournament();
            };

            pnlScroll.Controls.Add(_btnAddMvp);
            pnlScroll.Controls.Add(_btnUpdateMvp);
            pnlScroll.Controls.Add(_btnDeleteMvp);
            pnlScroll.Controls.Add(_btnClearForm);
            grp.Controls.Add(pnlScroll);
            return grp;
        }

        private GroupBox BuildLeaderboardGroup()
        {
            var grp = new GroupBox
            {
                Text = "Top MVP Leaderboard",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(10)
            };

            var pnlFilter = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                Padding = new Padding(0, 4, 0, 4)
            };

            var lblGame = new Label
            {
                Text = "Game:",
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(4, 9)
            };

            _cboFilterGame.Name = "cboFilterGame";
            _cboFilterGame.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboFilterGame.Font = new Font("Segoe UI", 9f);
            _cboFilterGame.Location = new Point(62, 6);
            _cboFilterGame.Width = 155;
            _cboFilterGame.SelectedIndexChanged += (_, _) => RefreshLeaderboard();

            var lblSearch = new Label
            {
                Text = "Search:",
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(228, 9)
            };

            _txtSearch.Name = "txtSearch";
            _txtSearch.Font = new Font("Segoe UI", 9f);
            _txtSearch.Location = new Point(292, 6);
            _txtSearch.Width = 220;
            _txtSearch.PlaceholderText = "Player, team, tournament...";
            _txtSearch.TextChanged += (_, _) => RefreshLeaderboard();

            _lblTotalSummary.Name = "lblTotalSummary";
            _lblTotalSummary.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
            _lblTotalSummary.ForeColor = UiThemeHelper.AccentBlue;
            _lblTotalSummary.AutoSize = true;
            _lblTotalSummary.Location = new Point(4, 38);

            pnlFilter.Controls.Add(lblGame);
            pnlFilter.Controls.Add(_cboFilterGame);
            pnlFilter.Controls.Add(lblSearch);
            pnlFilter.Controls.Add(_txtSearch);
            pnlFilter.Controls.Add(_lblTotalSummary);

            _dgvLeaderboard.Name = "dgvLeaderboard";
            _dgvLeaderboard.Dock = DockStyle.Fill;
            _dgvLeaderboard.ReadOnly = true;
            _dgvLeaderboard.AllowUserToAddRows = false;
            _dgvLeaderboard.AllowUserToDeleteRows = false;
            _dgvLeaderboard.MultiSelect = false;
            _dgvLeaderboard.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvLeaderboard.RowHeadersVisible = false;
            _dgvLeaderboard.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _dgvLeaderboard.CellFormatting += DgvLeaderboard_CellFormatting;
            _dgvLeaderboard.CellClick += DgvLeaderboard_CellClick;

            grp.Controls.Add(_dgvLeaderboard);
            grp.Controls.Add(pnlFilter);
            return grp;
        }

        private static int AddLabeledControl(Panel container, string labelText, Control control, string controlName, int startY)
        {
            var lbl = new Label
            {
                Text = labelText,
                Font = new Font("Segoe UI", 8.75f, FontStyle.Regular),
                ForeColor = UiThemeHelper.TextSecondary,
                AutoSize = true,
                Location = new Point(4, startY)
            };

            control.Name = controlName;
            control.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            control.Location = new Point(4, startY + 19);
            control.Width = 300;

            container.Controls.Add(lbl);
            container.Controls.Add(control);
            return startY + 50;
        }

        private static void ConfigureActionButton(Button btn, string text, Color backColor, Color foreColor, int width)
        {
            btn.Text = text;
            btn.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            btn.BackColor = backColor;
            btn.ForeColor = foreColor;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.Size = new Size(width, 34);
            btn.Cursor = Cursors.Hand;
            btn.UseVisualStyleBackColor = false;
        }

        private void PopulateGameFilters()
        {
            string? previous = _cboFilterGame.SelectedItem?.ToString();
            _cboFilterGame.Items.Clear();
            _cboFilterGame.Items.Add("All");
            foreach (string game in _service.GetDistinctGames())
            {
                _cboFilterGame.Items.Add(game);
            }

            if (!string.IsNullOrWhiteSpace(previous) && _cboFilterGame.Items.Contains(previous))
                _cboFilterGame.SelectedItem = previous;
            else
                _cboFilterGame.SelectedIndex = 0;
        }

        public void RefreshLeaderboard()
        {
            string filterGame = CurrentGameFilter;
            string keyword = _txtSearch.Text;

            _currentRanked = _service.GetRankedEntries(filterGame, keyword).ToList();

            _bindingGrid = true;
            try
            {
                _dgvLeaderboard.DataSource = _currentRanked.Select(r => new
                {
                    MaVinhDanh = r.Entry.EntryId,
                    Hang = r.MedalLabel,
                    TuyenThu = r.Entry.PlayerName,
                    DoiTuyen = r.Entry.TeamName,
                    GiaiDau = r.Entry.TournamentTitle,
                    TuaGame = r.Entry.GameTitle,
                    DiemVinhDanh = $"{r.Entry.MvpScore:N0}",
                    TienThuong = $"{r.Entry.PrizeAmount:N0} VND",
                    NgayVinhDanh = r.Entry.AwardedDate.ToString("dd/MM/yyyy"),
                    ThanhTich = r.Entry.AchievementNote
                }).ToList();

                SetColumnHeader("MaVinhDanh", "ID", 40);
                SetColumnHeader("Hang", "Rank", 74);
                SetColumnHeader("TuyenThu", "MVP Player", 150);
                SetColumnHeader("DoiTuyen", "Team", 120);
                SetColumnHeader("GiaiDau", "Tournament", 160);
                SetColumnHeader("TuaGame", "Game", 95);
                SetColumnHeader("DiemVinhDanh", "Score", 66, DataGridViewContentAlignment.MiddleRight);
                SetColumnHeader("TienThuong", "Prize", 112, DataGridViewContentAlignment.MiddleRight);
                SetColumnHeader("NgayVinhDanh", "Date", 82);
                SetColumnHeader("ThanhTich", "Achievement", 160);
            }
            finally
            {
                _bindingGrid = false;
            }

            var podium = _service.GetTopPodium(3, filterGame);
            UpdatePodiumCard(podium.ElementAtOrDefault(0), _lblTop1Player, _lblTop1Details);
            UpdatePodiumCard(podium.ElementAtOrDefault(1), _lblTop2Player, _lblTop2Details);
            UpdatePodiumCard(podium.ElementAtOrDefault(2), _lblTop3Player, _lblTop3Details);

            decimal totalPrize = _currentRanked.Sum(r => r.Entry.PrizeAmount);
            string storageLabel = _service.IsDatabaseBacked ? "SQL Server" : "Local Mode";
            _lblTotalSummary.Text = $"Total: {_currentRanked.Count} MVPs | Total Prizes: {totalPrize:N0} VND | {storageLabel}";
        }

        private void DgvLeaderboard_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (_bindingGrid || e.RowIndex < 0 || !_dgvLeaderboard.Columns.Contains("MaVinhDanh"))
                return;

            var row = _dgvLeaderboard.Rows[e.RowIndex];
            if (row.Cells["MaVinhDanh"].Value == null)
                return;

            int id = Convert.ToInt32(row.Cells["MaVinhDanh"].Value, CultureInfo.InvariantCulture);
            var selected = _currentRanked.FirstOrDefault(r => r.Entry.EntryId == id)?.Entry;
            if (selected == null)
                return;

            _selectedEntryId = selected.EntryId;
            _txtPlayerName.Text = selected.PlayerName;
            _txtTeamName.Text = selected.TeamName;
            _txtTournamentTitle.Text = selected.TournamentTitle;
            _cboGameTitle.Text = selected.GameTitle;
            _numMvpScore.Value = Math.Clamp(selected.MvpScore, (int)_numMvpScore.Minimum, (int)_numMvpScore.Maximum);
            _numPrizeAmount.Value = Math.Clamp(selected.PrizeAmount, _numPrizeAmount.Minimum, _numPrizeAmount.Maximum);
            _dtpAwardedDate.Value = selected.AwardedDate < _dtpAwardedDate.MinDate ? DateTime.Today : selected.AwardedDate;
            _txtAchievementNote.Text = selected.AchievementNote;
        }

        private void SetColumnHeader(
            string columnName,
            string headerText,
            int fillWeight,
            DataGridViewContentAlignment alignment = DataGridViewContentAlignment.MiddleLeft)
        {
            if (_dgvLeaderboard.Columns[columnName] is DataGridViewColumn col)
            {
                col.HeaderText = headerText;
                col.FillWeight = fillWeight;
                col.DefaultCellStyle.Alignment = alignment;
            }
        }

        private static void UpdatePodiumCard(TournamentLeaderboardRankEntry? rankEntry, Label lblPlayer, Label lblDetails)
        {
            if (rankEntry is null)
            {
                lblPlayer.Text = "-- No Player --";
                lblDetails.Text = "MVP Score: 0 pts\nPrize: 0 VND";
                return;
            }

            var e = rankEntry.Entry;
            lblPlayer.Text = $"{e.PlayerName} ({e.TeamName})";
            lblDetails.Text = $"{e.GameTitle} | MVP Score: {e.MvpScore:N0} pts\nPrize: {e.PrizeAmount:N0} VND";
        }

        private void DgvLeaderboard_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !_dgvLeaderboard.Columns.Contains("Hang"))
                return;

            string? rankText = _dgvLeaderboard.Rows[e.RowIndex].Cells["Hang"].Value?.ToString();
            if (string.IsNullOrWhiteSpace(rankText))
                return;

            if (rankText.Contains("Top 1", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.BackColor = Color.FromArgb(254, 249, 195);
                e.CellStyle.ForeColor = Color.FromArgb(113, 63, 18);
            }
            else if (rankText.Contains("Top 2", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.BackColor = Color.FromArgb(241, 245, 249);
                e.CellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            }
            else if (rankText.Contains("Top 3", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.BackColor = Color.FromArgb(255, 237, 213);
                e.CellStyle.ForeColor = Color.FromArgb(124, 45, 18);
            }
        }

        public string BuildCurrentExportText(int topCount = 3) =>
            _service.BuildHallOfFameExportText(CurrentGameFilter, topCount);

        public string BuildCurrentCsvText(int topCount = 3) =>
            _service.BuildCsvExportText(CurrentGameFilter, topCount);

        public void ExportTopLeaderboard(string filePath, int topCount = 3) =>
            _service.ExportLeaderboardToFile(filePath, CurrentGameFilter, topCount);

        private void BtnAddMvp_Click(object? sender, EventArgs e)
        {
            try
            {
                var newEntry = new TournamentMvpEntry
                {
                    TournamentId = _prefillTournament?.TournamentId,
                    PlayerName = _txtPlayerName.Text,
                    TeamName = _txtTeamName.Text,
                    TournamentTitle = _txtTournamentTitle.Text,
                    GameTitle = _cboGameTitle.Text,
                    MvpScore = (int)_numMvpScore.Value,
                    PrizeAmount = _numPrizeAmount.Value,
                    AchievementNote = _txtAchievementNote.Text,
                    AwardedDate = _dtpAwardedDate.Value.Date
                };

                _service.AddEntry(newEntry);
                _selectedEntryId = null;
                PopulateGameFilters();
                RefreshLeaderboard();
                ClearInputFields();
                ApplyPrefillTournament();
                ShowMessage("MVP player added to the Hall of Fame successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (ArgumentException ex)
            {
                ShowMessage(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnUpdateMvp_Click(object? sender, EventArgs e)
        {
            if (!_selectedEntryId.HasValue || _selectedEntryId.Value <= 0)
            {
                ShowMessage("Please select a player from the table before updating.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var updated = new TournamentMvpEntry
                {
                    EntryId = _selectedEntryId.Value,
                    TournamentId = _prefillTournament?.TournamentId,
                    PlayerName = _txtPlayerName.Text,
                    TeamName = _txtTeamName.Text,
                    TournamentTitle = _txtTournamentTitle.Text,
                    GameTitle = _cboGameTitle.Text,
                    MvpScore = (int)_numMvpScore.Value,
                    PrizeAmount = _numPrizeAmount.Value,
                    AchievementNote = _txtAchievementNote.Text,
                    AwardedDate = _dtpAwardedDate.Value.Date
                };

                if (_service.UpdateEntry(updated))
                {
                    PopulateGameFilters();
                    RefreshLeaderboard();
                    ShowMessage("MVP player details updated successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    ShowMessage("MVP record not found for update.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (ArgumentException ex)
            {
                ShowMessage(ex.Message, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnDeleteMvp_Click(object? sender, EventArgs e)
        {
            if (_dgvLeaderboard.CurrentRow == null || !_dgvLeaderboard.Columns.Contains("MaVinhDanh"))
            {
                ShowMessage("Please select a player to remove from the leaderboard.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int entryId = Convert.ToInt32(_dgvLeaderboard.CurrentRow.Cells["MaVinhDanh"].Value, CultureInfo.InvariantCulture);
            if (_service.RemoveEntry(entryId))
            {
                _selectedEntryId = null;
                PopulateGameFilters();
                RefreshLeaderboard();
                ClearInputFields();
                ApplyPrefillTournament();
            }
        }

        private void ClearInputFields()
        {
            _txtPlayerName.Clear();
            _txtTeamName.Clear();
            _txtTournamentTitle.Clear();
            _txtAchievementNote.Clear();
            _numMvpScore.Value = 850;
            _numPrizeAmount.Value = 2000000;
            _dtpAwardedDate.Value = DateTime.Today;
        }

        private void BtnExportTxt_Click(object? sender, EventArgs e)
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Export Top 3 MVP Hall of Fame (.txt)",
                Filter = "Text Files (*.txt)|*.txt",
                FileName = $"MVP_HallOfFame_{DateTime.Now:yyyyMMdd}.txt"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                ExportTopLeaderboard(sfd.FileName, topCount: 3);
                ShowMessage("Top 3 MVP Hall of Fame exported successfully.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void BtnExportCsv_Click(object? sender, EventArgs e)
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Export Top 3 MVP Hall of Fame (.csv)",
                Filter = "CSV Files (*.csv)|*.csv",
                FileName = $"MVP_HallOfFame_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                ExportTopLeaderboard(sfd.FileName, topCount: 3);
                ShowMessage("Top 3 MVP Hall of Fame exported to CSV successfully.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void BtnPrintTop3_Click(object? sender, EventArgs e)
        {
            try
            {
                _pendingPrintContent = BuildCurrentExportText(topCount: 3);
                _pendingPrintCharIndex = 0;

                using var printDoc = new PrintDocument
                {
                    DocumentName = $"Top MVP Hall of Fame - {CenterProfileService.Current.DisplayCenterName}"
                };
                printDoc.PrintPage += PrintDocument_PrintPage;

                using var preview = new PrintPreviewDialog
                {
                    Document = printDoc,
                    Width = 820,
                    Height = 620,
                    StartPosition = FormStartPosition.CenterParent
                };
                preview.ShowDialog(this);
            }
            catch (Exception ex)
            {
                ShowMessage($"Unable to open print preview: {ex.Message}", "Print Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void PrintDocument_PrintPage(object sender, PrintPageEventArgs e)
        {
            if (e.Graphics == null)
                return;

            using var printFont = new Font("Consolas", 10f);
            string remaining = _pendingPrintContent[_pendingPrintCharIndex..];

            e.Graphics.MeasureString(
                remaining,
                printFont,
                e.MarginBounds.Size,
                StringFormat.GenericTypographic,
                out int charsFitted,
                out _);

            string pageText = remaining[..charsFitted];
            e.Graphics.DrawString(pageText, printFont, Brushes.Black, e.MarginBounds, StringFormat.GenericTypographic);

            _pendingPrintCharIndex += charsFitted;
            e.HasMorePages = _pendingPrintCharIndex < _pendingPrintContent.Length;
        }
    }
}
