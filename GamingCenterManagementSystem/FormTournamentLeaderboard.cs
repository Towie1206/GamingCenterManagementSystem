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
                throw new ArgumentException("Mã bản ghi MVP không hợp lệ.", nameof(entry));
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
                throw new ArgumentException("Tên tuyển thủ MVP không được để trống.", nameof(entry));
            if (entry.PlayerName.Trim().Length > 100)
                throw new ArgumentException("Tên tuyển thủ MVP không được vượt quá 100 ký tự.", nameof(entry));

            if (string.IsNullOrWhiteSpace(entry.TeamName))
                throw new ArgumentException("Tên đội tuyển không được để trống.", nameof(entry));
            if (entry.TeamName.Trim().Length > 100)
                throw new ArgumentException("Tên đội tuyển không được vượt quá 100 ký tự.", nameof(entry));

            if (string.IsNullOrWhiteSpace(entry.TournamentTitle))
                throw new ArgumentException("Tên giải đấu không được để trống.", nameof(entry));
            if (entry.TournamentTitle.Trim().Length > 150)
                throw new ArgumentException("Tên giải đấu không được vượt quá 150 ký tự.", nameof(entry));

            if (string.IsNullOrWhiteSpace(entry.GameTitle))
                throw new ArgumentException("Tựa game không được để trống.", nameof(entry));
            if (entry.GameTitle.Trim().Length > 100)
                throw new ArgumentException("Tựa game không được vượt quá 100 ký tự.", nameof(entry));

            if (entry.MvpScore <= 0)
                throw new ArgumentException("Điểm vinh danh MVP phải lớn hơn 0.", nameof(entry));

            if (entry.PrizeAmount < 0)
                throw new ArgumentException("Tiền thưởng không được là số âm.", nameof(entry));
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
                throw new ArgumentOutOfRangeException(nameof(topCount), "Số lượng vinh danh phải lớn hơn 0.");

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
            string scope = string.IsNullOrWhiteSpace(gameFilter) || string.Equals(gameFilter, "Tất cả", StringComparison.OrdinalIgnoreCase)
                ? "Tất cả các bộ môn giải đấu"
                : $"Bộ môn: {gameFilter.Trim()}";

            var sb = new StringBuilder();
            sb.AppendLine("========================================================================");
            sb.AppendLine($"        BẢNG VINH DANH TOP MVP & THÀNH TÍCH GIẢI ĐẤU - {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()}");
            sb.AppendLine("========================================================================");
            sb.AppendLine($"Địa điểm : {DefaultVenue}");
            sb.AppendLine($"Phạm vi  : {scope}");
            sb.AppendLine($"Ngày xuất: {timestamp:dd/MM/yyyy HH:mm}");
            sb.AppendLine("------------------------------------------------------------------------");

            if (topEntries.Count == 0)
            {
                sb.AppendLine("Chưa có dữ liệu tuyển thủ MVP nào trong danh sách vinh danh.");
            }
            else
            {
                foreach (var item in topEntries)
                {
                    var e = item.Entry;
                    sb.AppendLine($"{item.MedalLabel} | Tuyển thủ: {e.PlayerName} — Đội: {e.TeamName}");
                    sb.AppendLine($"   Giải đấu       : {e.TournamentTitle} ({e.GameTitle})");
                    sb.AppendLine($"   Điểm vinh danh : {e.MvpScore:N0} điểm");
                    sb.AppendLine($"   Tiền thưởng    : {e.PrizeAmount:N0} VNĐ");
                    if (!string.IsNullOrWhiteSpace(e.AchievementNote))
                    {
                        sb.AppendLine($"   Thành tích     : {e.AchievementNote}");
                    }
                    sb.AppendLine($"   Ngày vinh danh : {e.AwardedDate:dd/MM/yyyy}");
                    sb.AppendLine("------------------------------------------------------------------------");
                }

                decimal totalPrize = topEntries.Sum(x => x.Entry.PrizeAmount);
                int totalScore = topEntries.Sum(x => x.Entry.MvpScore);
                sb.AppendLine($"Tổng tiền thưởng Top {topEntries.Count}: {totalPrize:N0} VNĐ");
                sb.AppendLine($"Tổng điểm vinh danh Top {topEntries.Count}: {totalScore:N0} điểm");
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
            sb.AppendLine("Hang,TuyenThuMVP,DoiTuyen,GiaiDau,TuaGame,DiemVinhDanh,TienThuongVND,ThanhTich,NgayVinhDanh,DiaDiem");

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
                throw new ArgumentException("Đường dẫn tệp xuất không được để trống.", nameof(filePath));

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

        public string CurrentGameFilter => _cboFilterGame.SelectedItem?.ToString() ?? "Tất cả";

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

            Text = $"Bảng Vinh Danh Top MVP & Thành Tích Giải Đấu — {CenterProfileService.Current.DisplayCenterName}";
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
                Text = "BẢNG VINH DANH TOP MVP & THÀNH TÍCH GIẢI ĐẤU",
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
                CreatePodiumCard("TOP 1 — QUÁN QUÂN MVP", Color.FromArgb(255, 251, 235), Color.FromArgb(202, 138, 4), _lblTop1Player, _lblTop1Details),
                0, 0);
            tblPodium.Controls.Add(
                CreatePodiumCard("TOP 2 — Á QUÂN MVP", UiThemeHelper.SurfaceWhite, UiThemeHelper.TextSecondary, _lblTop2Player, _lblTop2Details),
                1, 0);
            tblPodium.Controls.Add(
                CreatePodiumCard("TOP 3 — HẠNG BA MVP", Color.FromArgb(255, 247, 237), Color.FromArgb(180, 83, 9), _lblTop3Player, _lblTop3Details),
                2, 0);

            // 3. Footer Action Bar
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Size = new Size(1120, 58),
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(16, 10, 16, 10)
            };

            ConfigureActionButton(_btnExportTxt, "Xuất Vinh Danh Top 3 (.txt)", Color.FromArgb(22, 163, 74), Color.White, 210);
            _btnExportTxt.Name = "btnExportTxt";
            _btnExportTxt.Location = new Point(16, 11);
            _btnExportTxt.Click += BtnExportTxt_Click;

            ConfigureActionButton(_btnExportCsv, "Xuất Excel (.csv)", UiThemeHelper.AccentBlue, Color.White, 155);
            _btnExportCsv.Name = "btnExportCsv";
            _btnExportCsv.Location = new Point(236, 11);
            _btnExportCsv.Click += BtnExportCsv_Click;

            ConfigureActionButton(_btnPrintTop3, "In Bảng Vinh Danh Top 3", Color.FromArgb(124, 58, 237), Color.White, 200);
            _btnPrintTop3.Name = "btnPrintTop3";
            _btnPrintTop3.Location = new Point(401, 11);
            _btnPrintTop3.Click += BtnPrintTop3_Click;

            ConfigureActionButton(_btnClose, "Đóng", UiThemeHelper.SurfaceWhite, UiThemeHelper.TextPrimary, 95);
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
            lblPlayer.Text = "-- Chưa có --";

            lblDetails.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            lblDetails.ForeColor = UiThemeHelper.TextSecondary;
            lblDetails.Dock = DockStyle.Fill;
            lblDetails.Text = "Điểm vinh danh: 0 | Thưởng: 0 VNĐ";

            card.Controls.Add(lblDetails);
            card.Controls.Add(lblPlayer);
            card.Controls.Add(lblHeader);
            return card;
        }

        private GroupBox BuildInputGroup()
        {
            var grp = new GroupBox
            {
                Text = "Ghi Nhận & Cập Nhật Tuyển Thủ MVP",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(10)
            };

            var pnlScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            int y = 6;

            y = AddLabeledControl(pnlScroll, "Tên tuyển thủ (MVP):", _txtPlayerName, "txtPlayerName", y);
            y = AddLabeledControl(pnlScroll, "Đội tuyển:", _txtTeamName, "txtTeamName", y);
            y = AddLabeledControl(pnlScroll, "Tên giải đấu:", _txtTournamentTitle, "txtTournamentTitle", y);

            _cboGameTitle.DropDownStyle = ComboBoxStyle.DropDown;
            _cboGameTitle.Items.AddRange(new object[] { "Valorant", "League of Legends", "CS2", "FC Online", "Dota 2" });
            _cboGameTitle.SelectedIndex = 0;
            y = AddLabeledControl(pnlScroll, "Tựa game:", _cboGameTitle, "cboGameTitle", y);

            _numMvpScore.Minimum = 1;
            _numMvpScore.Maximum = 100000;
            _numMvpScore.Value = 850;
            _numMvpScore.Increment = 10;
            y = AddLabeledControl(pnlScroll, "Điểm vinh danh (MVP):", _numMvpScore, "numMvpScore", y);

            _numPrizeAmount.Minimum = 0;
            _numPrizeAmount.Maximum = 1000000000;
            _numPrizeAmount.Value = 2000000;
            _numPrizeAmount.Increment = 100000;
            _numPrizeAmount.ThousandsSeparator = true;
            y = AddLabeledControl(pnlScroll, "Tiền thưởng (VNĐ):", _numPrizeAmount, "numPrizeAmount", y);

            _dtpAwardedDate.Format = DateTimePickerFormat.Custom;
            _dtpAwardedDate.CustomFormat = "dd/MM/yyyy";
            _dtpAwardedDate.Value = DateTime.Today;
            y = AddLabeledControl(pnlScroll, "Ngày vinh danh:", _dtpAwardedDate, "dtpAwardedDate", y);

            y = AddLabeledControl(pnlScroll, "Thành tích / Ghi chú:", _txtAchievementNote, "txtAchievementNote", y);

            ConfigureActionButton(_btnAddMvp, "Ghi Nhận MVP", UiThemeHelper.AccentBlue, Color.White, 146);
            _btnAddMvp.Name = "btnAddMvp";
            _btnAddMvp.Location = new Point(4, y + 6);
            _btnAddMvp.Click += BtnAddMvp_Click;

            ConfigureActionButton(_btnUpdateMvp, "Cập Nhật MVP", UiThemeHelper.SurfaceWhite, UiThemeHelper.TextPrimary, 146);
            _btnUpdateMvp.Name = "btnUpdateMvp";
            _btnUpdateMvp.Location = new Point(158, y + 6);
            _btnUpdateMvp.Click += BtnUpdateMvp_Click;

            ConfigureActionButton(_btnDeleteMvp, "Xóa Mục Chọn", UiThemeHelper.StatusMaintenance, Color.White, 146);
            _btnDeleteMvp.Name = "btnDeleteMvp";
            _btnDeleteMvp.Location = new Point(4, y + 48);
            _btnDeleteMvp.Click += BtnDeleteMvp_Click;

            ConfigureActionButton(_btnClearForm, "Nhập Mới", UiThemeHelper.SurfaceWhite, UiThemeHelper.TextPrimary, 146);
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
                Text = "Danh Sách Vinh Danh Tuyển Thủ Xuất Sắc Nhất",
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
                Text = "Bộ môn:",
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
                Text = "Tìm kiếm:",
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(228, 9)
            };

            _txtSearch.Name = "txtSearch";
            _txtSearch.Font = new Font("Segoe UI", 9f);
            _txtSearch.Location = new Point(292, 6);
            _txtSearch.Width = 220;
            _txtSearch.PlaceholderText = "Tuyển thủ, đội, giải đấu...";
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
            _cboFilterGame.Items.Add("Tất cả");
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
                    TienThuong = $"{r.Entry.PrizeAmount:N0} VNĐ",
                    NgayVinhDanh = r.Entry.AwardedDate.ToString("dd/MM/yyyy"),
                    ThanhTich = r.Entry.AchievementNote
                }).ToList();

                SetColumnHeader("MaVinhDanh", "ID", 40);
                SetColumnHeader("Hang", "Hạng", 74);
                SetColumnHeader("TuyenThu", "Tuyển Thủ MVP", 150);
                SetColumnHeader("DoiTuyen", "Đội Tuyển", 120);
                SetColumnHeader("GiaiDau", "Giải Đấu", 160);
                SetColumnHeader("TuaGame", "Tựa Game", 95);
                SetColumnHeader("DiemVinhDanh", "Điểm", 66, DataGridViewContentAlignment.MiddleRight);
                SetColumnHeader("TienThuong", "Tiền Thưởng", 112, DataGridViewContentAlignment.MiddleRight);
                SetColumnHeader("NgayVinhDanh", "Ngày", 82);
                SetColumnHeader("ThanhTich", "Thành Tích", 160);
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
            string storageLabel = _service.IsDatabaseBacked ? "Lưu SQL Server" : "Chế độ cục bộ";
            _lblTotalSummary.Text = $"Tổng: {_currentRanked.Count} MVP | Quỹ thưởng: {totalPrize:N0} VNĐ | {storageLabel}";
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
                lblPlayer.Text = "-- Chưa có tuyển thủ --";
                lblDetails.Text = "Điểm vinh danh: 0 điểm\nTiền thưởng: 0 VNĐ";
                return;
            }

            var e = rankEntry.Entry;
            lblPlayer.Text = $"{e.PlayerName} ({e.TeamName})";
            lblDetails.Text = $"{e.GameTitle} • Điểm vinh danh: {e.MvpScore:N0} điểm\nTiền thưởng: {e.PrizeAmount:N0} VNĐ";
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
                ShowMessage("Đã ghi nhận tuyển thủ MVP vào Bảng Vinh Danh thành công!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (ArgumentException ex)
            {
                ShowMessage(ex.Message, "Kiểm tra thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnUpdateMvp_Click(object? sender, EventArgs e)
        {
            if (!_selectedEntryId.HasValue || _selectedEntryId.Value <= 0)
            {
                ShowMessage("Vui lòng chọn một tuyển thủ trên bảng trước khi cập nhật.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                    ShowMessage("Đã cập nhật thông tin tuyển thủ MVP thành công!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    ShowMessage("Không tìm thấy bản ghi MVP để cập nhật.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (ArgumentException ex)
            {
                ShowMessage(ex.Message, "Kiểm tra thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnDeleteMvp_Click(object? sender, EventArgs e)
        {
            if (_dgvLeaderboard.CurrentRow == null || !_dgvLeaderboard.Columns.Contains("MaVinhDanh"))
            {
                ShowMessage("Vui lòng chọn một tuyển thủ cần xóa khỏi bảng vinh danh.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                Title = "Xuất Bảng Vinh Danh Top 3 MVP (.txt)",
                Filter = "Text Files (*.txt)|*.txt",
                FileName = $"BangVinhDanh_TopMVP_MasterGame_{DateTime.Now:yyyyMMdd}.txt"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                ExportTopLeaderboard(sfd.FileName, topCount: 3);
                ShowMessage("Đã xuất Bảng Vinh Danh Top 1, Top 2, Top 3 thành công!", "Xuất tệp", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void BtnExportCsv_Click(object? sender, EventArgs e)
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Xuất Bảng Vinh Danh Top 3 MVP (.csv)",
                Filter = "CSV Files (*.csv)|*.csv",
                FileName = $"BangVinhDanh_TopMVP_MasterGame_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                ExportTopLeaderboard(sfd.FileName, topCount: 3);
                ShowMessage("Đã xuất Bảng Vinh Danh Top 1, Top 2, Top 3 sang CSV thành công!", "Xuất tệp", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                    DocumentName = $"Bang Vinh Danh Top MVP {CenterProfileService.Current.DisplayCenterName}"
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
                ShowMessage($"Không thể mở xem trước bản in: {ex.Message}", "Lỗi in ấn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
