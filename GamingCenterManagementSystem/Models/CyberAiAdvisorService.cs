using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GamingCenterManagementSystem.DAL;

namespace GamingCenterManagementSystem.Models
{
    public sealed class ZoneOccupancySummary
    {
        public string ZoneName { get; set; } = string.Empty;
        public decimal BasePricePerHour { get; set; }
        public decimal AppliedPricePerHour { get; set; }
        public int Total { get; set; }
        public int InUse { get; set; }
        public int Available { get; set; }
        public int Maintenance { get; set; }
    }

    public sealed class CyberCenterSnapshot
    {
        public DateTime CapturedAt { get; set; } = DateTime.Now;
        public int TotalStations { get; set; }
        public int AvailableStations { get; set; }
        public int InUseStations { get; set; }
        public int MaintenanceStations { get; set; }
        public int TournamentLockedStations { get; set; }
        public List<ZoneOccupancySummary> ZoneSummaries { get; set; } = new();
        public bool IsHappyHourActive { get; set; }
        public string HappyHourBadge { get; set; } = string.Empty;
        public int ActiveSessionsCount { get; set; }
        public int CompletedSessionsToday { get; set; }
        public decimal TodayRevenue { get; set; }
        public decimal TotalRevenue { get; set; }
        public int TotalMembers { get; set; }
        public int VipMembers { get; set; }
        public decimal TotalWalletBalance { get; set; }
        public List<string> LowStockItems { get; set; } = new();
        public int ActiveTournaments { get; set; }
        public int UpcomingTournaments { get; set; }

        public double OccupancyRatePercent => TotalStations > 0
            ? Math.Round((double)InUseStations * 100.0 / TotalStations, 1)
            : 0.0;
    }

    public sealed class AiAdvisorResult
    {
        public bool Success { get; init; } = true;
        public bool UsedLiveApi { get; init; }
        public string SourceLabel { get; init; } = string.Empty;
        public string Content { get; init; } = string.Empty;
        public string? DiagnosticNote { get; init; }
        public DateTime RespondedAt { get; init; } = DateTime.Now;
    }

    /// <summary>
    /// AI Operations Advisor service integrating Google Gemini REST API (HttpClient + System.Text.Json).
    /// Reads live SQL Server metrics for business analytics, with a built-in Local Offline Fallback engine
    /// guaranteeing uninterrupted availability without an API key or Internet connection.
    /// </summary>
    public sealed class CyberAiAdvisorService
    {
        public const string DefaultModel = "gemini-2.5-flash";
        public const string ApiKeyEnvVar = "GEMINI_API_KEY";

        public static readonly IReadOnlyList<string> SupportedModels = new[]
        {
            "gemini-2.5-flash",
            "gemini-2.0-flash",
            "gemini-2.5-pro"
        };

        public static readonly IReadOnlyList<(string Label, string Prompt)> QuickPrompts = new List<(string, string)>
        {
            ("Today's Operations Overview",
             "Analyze today's cyber cafe performance using live metrics: zone occupancy rates, revenue, operational alerts, and 3 immediate action items."),
            ("Boost Happy Hours Demand",
             "Based on current Happy Hours pricing and idle stations, suggest campaigns to attract off-peak players and boost snack & drink sales."),
            ("F&B Stock & Night Combos",
             "Review low-stock F&B items, suggest a priority restock plan, and recommend ways to promote overnight combos (Noodles + Drink, Rice + Coffee)."),
            ("Weekend Community Tournament",
             "Based on our station zones and available PCs, propose a weekend community tournament plan (prize pool, format, and station grouping)."),
            ("Optimize 500K / 1M / 2M & VIP",
             "Analyze total member wallet float and VIP members. Recommend cashier upsell scripts for 500K (+20%), 1M (+50%), and 2M (+100%) top-up tiers.")
        }.AsReadOnly();

        private static readonly HttpClient SharedHttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(25)
        };

        private readonly HttpClient _httpClient;
        private readonly string _settingsFilePath;

        private sealed class AiSettingsPayload
        {
            public string ApiKey { get; set; } = string.Empty;
            public string Model { get; set; } = DefaultModel;
        }

        public CyberAiAdvisorService(HttpClient? httpClient = null, string? settingsFilePath = null)
        {
            _httpClient = httpClient ?? SharedHttpClient;
            _settingsFilePath = string.IsNullOrWhiteSpace(settingsFilePath)
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "MasterGame",
                    "ai_settings.json")
                : settingsFilePath;
        }

        public string LoadSavedApiKey()
        {
            var payload = LoadSettingsPayload();
            return payload?.ApiKey?.Trim() ?? string.Empty;
        }

        public string LoadSavedModel()
        {
            var payload = LoadSettingsPayload();
            string model = payload?.Model?.Trim() ?? string.Empty;
            return string.IsNullOrWhiteSpace(model) ? DefaultModel : model;
        }

        public void SaveSettings(string? apiKey, string? model)
        {
            string? dir = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var payload = new AiSettingsPayload
            {
                ApiKey = (apiKey ?? string.Empty).Trim(),
                Model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim()
            };

            string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsFilePath, json, Encoding.UTF8);
        }

        public string ResolveEffectiveApiKey(string? explicitApiKey = null)
        {
            if (!string.IsNullOrWhiteSpace(explicitApiKey))
                return explicitApiKey.Trim();

            string saved = LoadSavedApiKey();
            if (!string.IsNullOrWhiteSpace(saved))
                return saved;

            string? envKey = Environment.GetEnvironmentVariable(ApiKeyEnvVar);
            return string.IsNullOrWhiteSpace(envKey) ? string.Empty : envKey.Trim();
        }

        private AiSettingsPayload? LoadSettingsPayload()
        {
            try
            {
                if (!File.Exists(_settingsFilePath))
                    return null;

                string json = File.ReadAllText(_settingsFilePath, Encoding.UTF8);
                return JsonSerializer.Deserialize<AiSettingsPayload>(json);
            }
            catch
            {
                return null;
            }
        }

        public static CyberCenterSnapshot CaptureLiveSnapshot(
            DBStation? dbStation = null,
            DBBilling? dbBilling = null,
            DBUser? dbUser = null,
            DBTournament? dbTournament = null,
            DateTime? now = null)
        {
            DateTime checkTime = now ?? DateTime.Now;
            var snapshot = new CyberCenterSnapshot
            {
                CapturedAt = checkTime,
                IsHappyHourActive = HappyHourPricingEngine.IsHappyHour(checkTime)
            };

            var profile = CenterProfileService.Current;
            var pricingEngine = new HappyHourPricingEngine();
            var remainingHh = HappyHourPricingEngine.GetRemainingHappyHour(checkTime, profile);
            snapshot.HappyHourBadge = snapshot.IsHappyHourActive
                ? $"Happy Hours Active (-{profile.HappyHourDiscountPercent:0.##}%, {(int)remainingHh.TotalHours:D2}h {remainingHh.Minutes:D2}m left)"
                : (profile.HappyHourEnabled
                    ? $"Standard Rate (Happy Hours: {profile.HappyHourStartHour:D2}:00 - {profile.HappyHourEndHour:D2}:00)"
                    : "Standard Rate (Happy Hours disabled)");

            // 1. Stations & Zones
            try
            {
                var stDal = dbStation ?? new DBStation();
                var zones = stDal.GetAllZones();
                var stations = stDal.GetAll();

                snapshot.TotalStations = stations.Count;
                snapshot.AvailableStations = stations.Count(s => string.Equals(s.Status, "Available", StringComparison.OrdinalIgnoreCase));
                snapshot.InUseStations = stations.Count(s => string.Equals(s.Status, "InUse", StringComparison.OrdinalIgnoreCase));
                snapshot.MaintenanceStations = stations.Count(s => string.Equals(s.Status, "Maintenance", StringComparison.OrdinalIgnoreCase));
                snapshot.TournamentLockedStations = stations.Count(s => string.Equals(s.Status, "TournamentLocked", StringComparison.OrdinalIgnoreCase));

                foreach (var z in zones)
                {
                    var zoneSt = stations.Where(s => s.ZoneId == z.ZoneId).ToList();
                    var quote = pricingEngine.EvaluateZoneQuote(z, checkTime);
                    snapshot.ZoneSummaries.Add(new ZoneOccupancySummary
                    {
                        ZoneName = z.ZoneName,
                        BasePricePerHour = z.BasePricePerHour,
                        AppliedPricePerHour = quote.AppliedPricePerHour,
                        Total = zoneSt.Count,
                        InUse = zoneSt.Count(s => string.Equals(s.Status, "InUse", StringComparison.OrdinalIgnoreCase)),
                        Available = zoneSt.Count(s => string.Equals(s.Status, "Available", StringComparison.OrdinalIgnoreCase)),
                        Maintenance = zoneSt.Count(s => string.Equals(s.Status, "Maintenance", StringComparison.OrdinalIgnoreCase))
                    });
                }
            }
            catch { }

            // 2. Sessions, Revenue & F&B Stock
            try
            {
                var billDal = dbBilling ?? new DBBilling();
                var sessions = billDal.GetAllSessions();
                snapshot.ActiveSessionsCount = sessions.Count(s => string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase));

                var completed = sessions.Where(s => string.Equals(s.Status, "Completed", StringComparison.OrdinalIgnoreCase)).ToList();
                snapshot.TotalRevenue = completed.Sum(s => s.TotalCost);

                var todayCompleted = completed.Where(s => s.EndTime.HasValue && s.EndTime.Value.Date == checkTime.Date).ToList();
                snapshot.CompletedSessionsToday = todayCompleted.Count;
                snapshot.TodayRevenue = todayCompleted.Sum(s => s.TotalCost);

                var lowStock = billDal.GetAllServiceItems(true)
                    .Where(i => i.StockQuantity <= 10)
                    .OrderBy(i => i.StockQuantity)
                    .Take(8)
                    .Select(i => $"{i.ServiceName} ({i.StockQuantity} left)")
                    .ToList();
                snapshot.LowStockItems = lowStock;
            }
            catch { }

            // 3. Members & Wallet Float
            try
            {
                var userDal = dbUser ?? new DBUser();
                var members = userDal.GetAll()
                    .Where(u => string.Equals(u.Role, "Member", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                snapshot.TotalMembers = members.Count;
                snapshot.VipMembers = members.Count(u =>
                    string.Equals(u.MemberTier, "VIP", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(u.MemberTier, "Gold", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(u.MemberTier, "Silver", StringComparison.OrdinalIgnoreCase));
                snapshot.TotalWalletBalance = members.Sum(u => u.Balance);
            }
            catch { }

            // 4. Tournaments
            try
            {
                var tDal = dbTournament ?? new DBTournament();
                var tournaments = tDal.GetAll();
                snapshot.ActiveTournaments = tournaments.Count(t => string.Equals(t.Status, "Ongoing", StringComparison.OrdinalIgnoreCase));
                snapshot.UpcomingTournaments = tournaments.Count(t => string.Equals(t.Status, "Upcoming", StringComparison.OrdinalIgnoreCase));
            }
            catch { }

            return snapshot;
        }

        public static string BuildSystemInstruction(CyberCenterSnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            var profile = CenterProfileService.Current;
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();

            sb.AppendLine($"You are the AI Business & Operations Advisor for {profile.DisplayCenterName.ToUpperInvariant()} ({profile.FullVenueLabel}).");
            sb.AppendLine("Respond in concise, professional commercial English with clear bullet points, actionable recommendations, and direct references to the live metrics below.");
            sb.AppendLine();
            sb.AppendLine($"=== {profile.DisplayCenterName.ToUpperInvariant()} POLICIES ===");
            if (snapshot.ZoneSummaries.Count > 0)
            {
                string zonesLine = string.Join(", ", snapshot.ZoneSummaries.Select(z =>
                    $"{z.ZoneName} ({z.BasePricePerHour.ToString("N0", ci)} VND/h, current rate {z.AppliedPricePerHour.ToString("N0", ci)} VND/h)"));
                sb.AppendLine($"- {snapshot.ZoneSummaries.Count} configured station zones in SQL Server: {zonesLine}.");
            }
            else
            {
                sb.AppendLine("- No station zones are currently configured in the database.");
            }
            sb.AppendLine($"- Pricing Schedule: {profile.HappyHourSummary}.");
            sb.AppendLine("- Wallet Top-Up Tiers: 500K (+20% bonus), 1,000K (+50% bonus), 2,000K (+100% bonus).");
            sb.AppendLine();
            sb.AppendLine($"=== LIVE METRICS ({snapshot.CapturedAt:HH:mm dd/MM/yyyy}) ===");
            sb.AppendLine($"- Rate Period: {snapshot.HappyHourBadge}");
            sb.AppendLine($"- Stations: {snapshot.InUseStations}/{snapshot.TotalStations} in use ({snapshot.OccupancyRatePercent:0.#}%), {snapshot.AvailableStations} available, {snapshot.MaintenanceStations} maintenance, {snapshot.TournamentLockedStations} tournament locked.");

            foreach (var z in snapshot.ZoneSummaries)
            {
                sb.AppendLine($"  * {z.ZoneName}: {z.InUse}/{z.Total} in use, {z.Available} available, {z.Maintenance} maintenance | Base {z.BasePricePerHour.ToString("N0", ci)} VND/h -> Applied {z.AppliedPricePerHour.ToString("N0", ci)} VND/h.");
            }

            sb.AppendLine($"- Today's Revenue: {snapshot.TodayRevenue.ToString("N0", ci)} VND ({snapshot.CompletedSessionsToday} closed sessions, {snapshot.ActiveSessionsCount} active sessions).");
            sb.AppendLine($"- Cumulative System Revenue: {snapshot.TotalRevenue.ToString("N0", ci)} VND.");
            sb.AppendLine($"- Members: {snapshot.TotalMembers} total ({snapshot.VipMembers} VIP/Gold/Silver), total wallet float {snapshot.TotalWalletBalance.ToString("N0", ci)} VND.");
            sb.AppendLine($"- Low F&B Stock (<=10): {(snapshot.LowStockItems.Count > 0 ? string.Join(", ", snapshot.LowStockItems) : "Healthy, no items below threshold")}.");
            sb.AppendLine($"- Tournaments: {snapshot.ActiveTournaments} ongoing, {snapshot.UpcomingTournaments} upcoming.");

            return sb.ToString();
        }

        public async Task<AiAdvisorResult> AskAsync(
            string userQuestion,
            CyberCenterSnapshot snapshot,
            string? apiKey = null,
            string? model = null,
            IReadOnlyList<(string Role, string Text)>? history = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userQuestion))
                throw new ArgumentException("Question for the AI Advisor cannot be empty.", nameof(userQuestion));

            ArgumentNullException.ThrowIfNull(snapshot);

            string effectiveKey = ResolveEffectiveApiKey(apiKey);
            string effectiveModel = string.IsNullOrWhiteSpace(model) ? LoadSavedModel() : model.Trim();

            if (string.IsNullOrWhiteSpace(effectiveKey))
            {
                return new AiAdvisorResult
                {
                    Success = true,
                    UsedLiveApi = false,
                    SourceLabel = "Local Analytics Engine (No Gemini API Key)",
                    Content = BuildOfflineSmartAnalysis(userQuestion, snapshot, null),
                    DiagnosticNote = "Enter a free Gemini API key from aistudio.google.com to enable live Google Gemini responses."
                };
            }

            try
            {
                string endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(effectiveModel)}:generateContent";
                var contents = new List<object>();

                if (history != null)
                {
                    foreach (var turn in history.TakeLast(6))
                    {
                        if (string.IsNullOrWhiteSpace(turn.Text)) continue;
                        string geminiRole = string.Equals(turn.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
                        contents.Add(new
                        {
                            role = geminiRole,
                            parts = new[] { new { text = turn.Text } }
                        });
                    }
                }

                contents.Add(new
                {
                    role = "user",
                    parts = new[] { new { text = userQuestion.Trim() } }
                });

                var payload = new
                {
                    system_instruction = new
                    {
                        parts = new[] { new { text = BuildSystemInstruction(snapshot) } }
                    },
                    contents,
                    generationConfig = new
                    {
                        temperature = 0.5,
                        maxOutputTokens = 1024
                    }
                };

                string jsonBody = JsonSerializer.Serialize(payload, new JsonSerializerOptions
                {
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                });
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
                };
                request.Headers.Add("x-goog-api-key", effectiveKey);

                using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
                string responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    string errDetail = ExtractApiErrorMessage(responseBody) ?? $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase})";
                    return new AiAdvisorResult
                    {
                        Success = true,
                        UsedLiveApi = false,
                        SourceLabel = "Local Analytics Engine (Gemini API Fallback)",
                        Content = BuildOfflineSmartAnalysis(userQuestion, snapshot, errDetail),
                        DiagnosticNote = $"Gemini API error: {errDetail}"
                    };
                }

                string? aiText = ExtractCandidateText(responseBody);
                if (string.IsNullOrWhiteSpace(aiText))
                {
                    return new AiAdvisorResult
                    {
                        Success = true,
                        UsedLiveApi = false,
                        SourceLabel = "Local Analytics Engine (Empty Response Fallback)",
                        Content = BuildOfflineSmartAnalysis(userQuestion, snapshot, "Gemini returned an empty text response."),
                        DiagnosticNote = "JSON response contained no candidate text."
                    };
                }

                return new AiAdvisorResult
                {
                    Success = true,
                    UsedLiveApi = true,
                    SourceLabel = $"Google Gemini AI ({effectiveModel})",
                    Content = aiText.Trim()
                };
            }
            catch (Exception ex)
            {
                return new AiAdvisorResult
                {
                    Success = true,
                    UsedLiveApi = false,
                    SourceLabel = "Local Analytics Engine (Offline Fallback)",
                    Content = BuildOfflineSmartAnalysis(userQuestion, snapshot, ex.Message),
                    DiagnosticNote = $"Unable to reach Gemini API: {ex.Message}"
                };
            }
        }

        public static string? ExtractCandidateText(string responseJson)
        {
            if (string.IsNullOrWhiteSpace(responseJson))
                return null;

            try
            {
                using var doc = JsonDocument.Parse(responseJson);
                if (!doc.RootElement.TryGetProperty("candidates", out var candidates) ||
                    candidates.ValueKind != JsonValueKind.Array ||
                    candidates.GetArrayLength() == 0)
                    return null;

                var first = candidates[0];
                if (!first.TryGetProperty("content", out var content) ||
                    !content.TryGetProperty("parts", out var parts) ||
                    parts.ValueKind != JsonValueKind.Array)
                    return null;

                var sb = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
                    {
                        if (sb.Length > 0) sb.AppendLine();
                        sb.Append(textProp.GetString());
                    }
                }

                return sb.Length > 0 ? sb.ToString() : null;
            }
            catch
            {
                return null;
            }
        }

        public static string? ExtractApiErrorMessage(string responseJson)
        {
            if (string.IsNullOrWhiteSpace(responseJson))
                return null;

            try
            {
                using var doc = JsonDocument.Parse(responseJson);
                if (doc.RootElement.TryGetProperty("error", out var errorObj) &&
                    errorObj.TryGetProperty("message", out var msgProp) &&
                    msgProp.ValueKind == JsonValueKind.String)
                {
                    return msgProp.GetString();
                }
            }
            catch { }

            return null;
        }

        public static string BuildOfflineSmartAnalysis(string userQuestion, CyberCenterSnapshot snapshot, string? fallbackReason)
        {
            var profile = CenterProfileService.Current;
            var ci = CultureInfo.InvariantCulture;
            string q = (userQuestion ?? string.Empty).ToLowerInvariant();
            var sb = new StringBuilder();

            sb.AppendLine($"{profile.DisplayCenterName.ToUpperInvariant()} OPERATIONS REPORT ({snapshot.CapturedAt:HH:mm dd/MM/yyyy})");
            sb.AppendLine(new string('-', 58));

            if (q.Contains("stock") || q.Contains("inventory") || q.Contains("restock") || q.Contains("f&b") || q.Contains("combo")
                || q.Contains("tồn kho") || q.Contains("nhập hàng"))
            {
                sb.AppendLine("1. F&B INVENTORY STATUS:");
                if (snapshot.LowStockItems.Count > 0)
                {
                    sb.AppendLine($"- Alert: {snapshot.LowStockItems.Count} item(s) running low (<= 10): {string.Join(", ", snapshot.LowStockItems)}.");
                    sb.AppendLine("- Immediate Action: Issue a restock purchase order before peak hours to prevent stockouts.");
                }
                else
                {
                    sb.AppendLine("- F&B inventory levels are healthy (no items below 10 units).");
                }
                sb.AppendLine("- F&B Upsell Idea: Promote Overnight Combos (Noodles + Energy Drink) and Energy Combos (Chicken Rice + Coffee) via on-screen popup alerts to active stations.");
            }
            else if (q.Contains("tournament") || q.Contains("weekend") || q.Contains("giải đấu") || q.Contains("cuối tuần"))
            {
                string featuredZones = snapshot.ZoneSummaries.Count > 0
                    ? string.Join(", ", snapshot.ZoneSummaries.OrderByDescending(z => z.BasePricePerHour).Take(2).Select(z => z.ZoneName))
                    : "high-spec zones";
                sb.AppendLine($"1. {profile.DisplayCenterName.ToUpperInvariant()} COMMUNITY TOURNAMENT PLAN:");
                sb.AppendLine($"- Current Status: {snapshot.ActiveTournaments} ongoing, {snapshot.UpcomingTournaments} upcoming, {snapshot.AvailableStations} available PCs ready for bracket grouping.");
                sb.AppendLine($"- Proposal: Lock a 10-PC cluster in {featuredZones} for a Saturday night Valorant / LoL 5v5 tournament.");
                sb.AppendLine("- Suggested Structure: 100K VND/team entry fee + 50% house prize sponsorship (1st: 50%, 2nd: 30%, 3rd: 20%) + bonus play credits to member wallets for retention.");
            }
            else if (q.Contains("top-up") || q.Contains("topup") || q.Contains("wallet") || q.Contains("vip") || q.Contains("500k") || q.Contains("promo")
                || q.Contains("nạp") || q.Contains("khuyến mãi"))
            {
                sb.AppendLine("1. MEMBER WALLET FLOAT & PROMO TIER ANALYSIS:");
                sb.AppendLine($"- Total Members: {snapshot.TotalMembers} accounts ({snapshot.VipMembers} VIP/Gold/Silver tier).");
                sb.AppendLine($"- Total System Wallet Balance: {snapshot.TotalWalletBalance.ToString("N0", ci)} VND.");
                sb.AppendLine("- Counter Upsell Playbook: For regulars playing 3+ hours/day, recommend the 500K (+20% = 600K) tier or group top-ups at 1M (+50%) / 2M (+100%).");
            }
            else if (q.Contains("happy") || q.Contains("off-peak") || q.Contains("23h") || q.Contains("đêm"))
            {
                sb.AppendLine($"1. HAPPY HOURS ANALYSIS ({profile.HappyHourSummary}):");
                sb.AppendLine($"- Current Rate Status: {snapshot.HappyHourBadge}.");
                sb.AppendLine($"- Current Occupancy: {snapshot.InUseStations}/{snapshot.TotalStations} PCs ({snapshot.OccupancyRatePercent:0.#}%), {snapshot.AvailableStations} available.");
                sb.AppendLine($"- Recommendation: Send a Broadcast Popup before Happy Hours ({profile.HappyHourSummary}) bundled with a Noodles + Energy Drink combo to boost off-peak retention.");
            }
            else
            {
                sb.AppendLine($"1. STATION OCCUPANCY: {snapshot.InUseStations}/{snapshot.TotalStations} PCs active ({snapshot.OccupancyRatePercent:0.#}%)");
                sb.AppendLine($"   - Available: {snapshot.AvailableStations} PCs | Maintenance: {snapshot.MaintenanceStations} PCs | Tournament: {snapshot.TournamentLockedStations} PCs.");
                foreach (var z in snapshot.ZoneSummaries)
                {
                    sb.AppendLine($"   - {z.ZoneName}: {z.InUse}/{z.Total} in use (Applied rate: {z.AppliedPricePerHour.ToString("N0", ci)} VND/h).");
                }
                sb.AppendLine();
                sb.AppendLine("2. REVENUE & MEMBERS:");
                sb.AppendLine($"   - Today's Revenue: {snapshot.TodayRevenue.ToString("N0", ci)} VND ({snapshot.CompletedSessionsToday} closed, {snapshot.ActiveSessionsCount} active sessions).");
                sb.AppendLine($"   - Cumulative Revenue: {snapshot.TotalRevenue.ToString("N0", ci)} VND | Member Wallet Float: {snapshot.TotalWalletBalance.ToString("N0", ci)} VND.");
                sb.AppendLine();
                sb.AppendLine("3. RECOMMENDED IMMEDIATE ACTIONS:");
                if (snapshot.MaintenanceStations > 0)
                    sb.AppendLine($"   - Prioritize servicing {snapshot.MaintenanceStations} maintenance station(s) before peak hours.");
                if (snapshot.LowStockItems.Count > 0)
                    sb.AppendLine($"   - Restock low F&B items urgently: {string.Join(", ", snapshot.LowStockItems.Take(4))}.");
                if (snapshot.OccupancyRatePercent < 50)
                    sb.AppendLine($"   - Occupancy below 50%: Promote the 500K (+20%) wallet bonus and Happy Hours rates on {profile.DisplayCenterName} social channels.");
                else
                    sb.AppendLine("   - Strong occupancy: Proactively offer in-seat F&B service to maximize margin per session.");
            }

            if (!string.IsNullOrWhiteSpace(fallbackReason))
            {
                sb.AppendLine();
                sb.AppendLine($"[Technical Note] Using Local Analytics Engine because: {fallbackReason}");
            }

            return sb.ToString().Trim();
        }
    }
}
