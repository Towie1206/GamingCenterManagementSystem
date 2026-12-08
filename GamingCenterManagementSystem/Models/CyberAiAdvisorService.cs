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
    /// Dịch vụ Trợ lý AI quản trị phòng máy Master Game tích hợp Gemini REST API (HttpClient + System.Text.Json).
    /// Tự động đọc dữ liệu thực tế từ SQL Server để AI phân tích kinh doanh, đồng thời có chế độ Fallback cục bộ
    /// đảm bảo 100% không bị gián đoạn khi chưa nhập API Key hoặc mất kết nối Internet.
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
            ("Phân tích tình hình quán hôm nay",
             "Hãy phân tích tổng quan tình hình hoạt động phòng máy hôm nay dựa trên số liệu thực tế: tỷ lệ lấp đầy từng khu vực/dàn máy, doanh thu, cảnh báo vận hành và 3 hành động nên làm ngay."),
            ("Kích cầu khung Happy Hours",
             "Dựa trên chính sách Happy Hours hiện tại của phòng máy và tình trạng máy trống, hãy đề xuất chiến dịch kéo khách khung giờ thấp điểm và tăng doanh thu F&B đi kèm."),
            ("Cảnh báo tồn kho F&B & Combo đêm",
             "Kiểm tra danh sách mặt hàng F&B sắp hết kho hiện tại, đề xuất kế hoạch nhập hàng ưu tiên và cách đẩy mạnh các gói Combo cày đêm (Mì + Nước, Cơm + Cà phê)."),
            ("Ý tưởng giải đấu cộng đồng cuối tuần",
             "Dựa trên cơ cấu dàn máy và số máy trống hiện có của phòng máy, hãy đề xuất 1 kế hoạch tổ chức giải đấu cộng đồng cuối tuần (cơ cấu giải thưởng, thể thức, cách ghép cụm máy)."),
            ("Tối ưu gói nạp 500K / 1M / 2M & giữ VIP",
             "Phân tích tổng số dư ví hội viên và số lượng hội viên VIP hiện tại. Đề xuất kịch bản tư vấn thu ngân chốt gói nạp 500K (+20%), 1M (+50%), 2M (+100%) hiệu quả nhất.")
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
                ? $"Đang mở Happy Hours (-{profile.HappyHourDiscountPercent:0.##}%, còn {(int)remainingHh.TotalHours:D2}h {remainingHh.Minutes:D2}p)"
                : (profile.HappyHourEnabled
                    ? $"Giờ tiêu chuẩn (Happy Hours mở lúc {profile.HappyHourStartHour:D2}:00 - {profile.HappyHourEndHour:D2}:00)"
                    : "Giờ tiêu chuẩn (Happy Hours đang tắt)");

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
                    .Select(i => $"{i.ServiceName} (còn {i.StockQuantity})")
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
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var sb = new StringBuilder();

            sb.AppendLine($"Bạn là Trợ lý AI Quản trị Kinh doanh & Vận hành của phòng máy {profile.DisplayCenterName.ToUpperInvariant()} ({profile.FullVenueLabel}).");
            sb.AppendLine("Hãy trả lời bằng tiếng Việt chuyên nghiệp, ngắn gọn, đi thẳng vào hành động thực tế, có gạch đầu dòng rõ ràng và dẫn chứng đúng các con số thực tế dưới đây.");
            sb.AppendLine();
            sb.AppendLine($"=== CHÍNH SÁCH PHÒNG MÁY {profile.DisplayCenterName.ToUpperInvariant()} ===");
            if (snapshot.ZoneSummaries.Count > 0)
            {
                string zonesLine = string.Join(", ", snapshot.ZoneSummaries.Select(z =>
                    $"{z.ZoneName} ({z.BasePricePerHour.ToString("N0", vi)}đ/h, hiện áp dụng {z.AppliedPricePerHour.ToString("N0", vi)}đ/h)"));
                sb.AppendLine($"- Danh mục {snapshot.ZoneSummaries.Count} khu vực máy cấu hình trong SQL Server: {zonesLine}.");
            }
            else
            {
                sb.AppendLine("- Chưa có khu vực máy nào được thiết lập trong cơ sở dữ liệu.");
            }
            sb.AppendLine($"- Chính sách giá khung giờ: {profile.HappyHourSummary}.");
            sb.AppendLine("- Khuyến mãi nạp ví: Nạp từ 500K tặng 20%, từ 1.000K tặng 50%, từ 2.000K tặng 100%.");
            sb.AppendLine();
            sb.AppendLine($"=== SỐ LIỆU THỜI GIAN THỰC ({snapshot.CapturedAt:HH:mm dd/MM/yyyy}) ===");
            sb.AppendLine($"- Khung giờ: {snapshot.HappyHourBadge}");
            sb.AppendLine($"- Máy trạm: {snapshot.InUseStations}/{snapshot.TotalStations} đang chơi ({snapshot.OccupancyRatePercent:0.#}%), {snapshot.AvailableStations} trống, {snapshot.MaintenanceStations} bảo trì, {snapshot.TournamentLockedStations} khóa giải đấu.");

            foreach (var z in snapshot.ZoneSummaries)
            {
                sb.AppendLine($"  * {z.ZoneName}: {z.InUse}/{z.Total} đang chơi, {z.Available} trống, {z.Maintenance} bảo trì | Giá gốc {z.BasePricePerHour.ToString("N0", vi)}đ/h -> Hiện áp dụng {z.AppliedPricePerHour.ToString("N0", vi)}đ/h.");
            }

            sb.AppendLine($"- Doanh thu hôm nay: {snapshot.TodayRevenue.ToString("N0", vi)} VNĐ ({snapshot.CompletedSessionsToday} phiên đã chốt, {snapshot.ActiveSessionsCount} phiên đang chạy).");
            sb.AppendLine($"- Tổng doanh thu tích lũy hệ thống: {snapshot.TotalRevenue.ToString("N0", vi)} VNĐ.");
            sb.AppendLine($"- Hội viên: {snapshot.TotalMembers} hội viên ({snapshot.VipMembers} hạng VIP/Gold/Silver), tổng quỹ ví còn lại {snapshot.TotalWalletBalance.ToString("N0", vi)} VNĐ.");
            sb.AppendLine($"- Tồn kho F&B sắp hết (<=10): {(snapshot.LowStockItems.Count > 0 ? string.Join(", ", snapshot.LowStockItems) : "Tồn kho ổn định, chưa có món nào dưới ngưỡng cảnh báo")}.");
            sb.AppendLine($"- Giải đấu phòng máy: {snapshot.ActiveTournaments} đang diễn ra, {snapshot.UpcomingTournaments} sắp khởi tranh.");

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
                throw new ArgumentException("Câu hỏi gửi cho Trợ lý AI không được để trống.", nameof(userQuestion));

            ArgumentNullException.ThrowIfNull(snapshot);

            string effectiveKey = ResolveEffectiveApiKey(apiKey);
            string effectiveModel = string.IsNullOrWhiteSpace(model) ? LoadSavedModel() : model.Trim();

            if (string.IsNullOrWhiteSpace(effectiveKey))
            {
                return new AiAdvisorResult
                {
                    Success = true,
                    UsedLiveApi = false,
                    SourceLabel = "Bộ phân tích cục bộ (Chưa cấu hình Gemini API Key)",
                    Content = BuildOfflineSmartAnalysis(userQuestion, snapshot, null),
                    DiagnosticNote = "Nhập Gemini API Key (miễn phí tại aistudio.google.com) để kích hoạt trả lời trực tiếp từ Google Gemini."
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
                        SourceLabel = "Bộ phân tích cục bộ (Fallback do lỗi Gemini API)",
                        Content = BuildOfflineSmartAnalysis(userQuestion, snapshot, errDetail),
                        DiagnosticNote = $"Gemini API trả lỗi: {errDetail}"
                    };
                }

                string? aiText = ExtractCandidateText(responseBody);
                if (string.IsNullOrWhiteSpace(aiText))
                {
                    return new AiAdvisorResult
                    {
                        Success = true,
                        UsedLiveApi = false,
                        SourceLabel = "Bộ phân tích cục bộ (Fallback do phản hồi trống)",
                        Content = BuildOfflineSmartAnalysis(userQuestion, snapshot, "Phản hồi từ Gemini không có nội dung văn bản."),
                        DiagnosticNote = "Phản hồi JSON không chứa candidates text."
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
                    SourceLabel = "Bộ phân tích cục bộ (Fallback Offline)",
                    Content = BuildOfflineSmartAnalysis(userQuestion, snapshot, ex.Message),
                    DiagnosticNote = $"Không thể kết nối Gemini API: {ex.Message}"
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
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            string q = (userQuestion ?? string.Empty).ToLowerInvariant();
            var sb = new StringBuilder();

            sb.AppendLine($"BÁO CÁO PHÂN TÍCH PHÒNG MÁY {profile.DisplayCenterName.ToUpperInvariant()} ({snapshot.CapturedAt:HH:mm dd/MM/yyyy})");
            sb.AppendLine(new string('─', 58));

            if (q.Contains("tồn kho") || q.Contains("f&b") || q.Contains("combo") || q.Contains("nhập hàng"))
            {
                sb.AppendLine("1. TÌNH TRẠNG TỒN KHO DỊCH VỤ F&B:");
                if (snapshot.LowStockItems.Count > 0)
                {
                    sb.AppendLine($"• Cảnh báo có {snapshot.LowStockItems.Count} mặt hàng sắp hết (<= 10): {string.Join(", ", snapshot.LowStockItems)}.");
                    sb.AppendLine("• Hành động ngay: Lập phiếu nhập bổ sung trước giờ cao điểm để không đứt nguồn phục vụ.");
                }
                else
                {
                    sb.AppendLine("• Tồn kho F&B hiện đang ở mức an toàn (chưa có mặt hàng nào dưới 10 đơn vị).");
                }
                sb.AppendLine("• Gợi ý tăng doanh thu F&B: Đẩy Combo Cày Đêm (Mì + Nước tăng lực) và Combo Năng Lượng (Cơm + Cà phê) gửi thông báo pop-up trực tiếp tới các máy đang chơi.");
            }
            else if (q.Contains("giải đấu") || q.Contains("tournament") || q.Contains("cuối tuần"))
            {
                string featuredZones = snapshot.ZoneSummaries.Count > 0
                    ? string.Join(", ", snapshot.ZoneSummaries.OrderByDescending(z => z.BasePricePerHour).Take(2).Select(z => z.ZoneName))
                    : "dàn máy cấu hình cao";
                sb.AppendLine($"1. KẾ HOẠCH GIẢI ĐẤU CỘNG ĐỒNG {profile.DisplayCenterName.ToUpperInvariant()}:");
                sb.AppendLine($"• Hiện có {snapshot.ActiveTournaments} giải đang diễn ra, {snapshot.UpcomingTournaments} giải sắp mở, {snapshot.AvailableStations} máy đang trống sẵn sàng ghép cụm.");
                sb.AppendLine($"• Đề xuất: Khóa cụm 10 máy tại {featuredZones} cho giải Valorant / LMHT 5v5 vào tối Thứ 7.");
                sb.AppendLine("• Cơ cấu gợi ý: Lệ phí 100K/đội + quán tài trợ 50% quỹ thưởng (Top 1: 50%, Top 2: 30%, Top 3: 20%) + tặng giờ chơi vào ví hội viên để giữ chân khách quay lại.");
            }
            else if (q.Contains("nạp") || q.Contains("vip") || q.Contains("500k") || q.Contains("khuyến mãi"))
            {
                sb.AppendLine("1. PHÂN TÍCH QUỸ VÍ & GÓI NẠP KHUYẾN MÃI:");
                sb.AppendLine($"• Tổng hội viên: {snapshot.TotalMembers} tài khoản (trong đó có {snapshot.VipMembers} hội viên VIP/Gold/Silver).");
                sb.AppendLine($"• Tổng số dư ví toàn hệ thống: {snapshot.TotalWalletBalance.ToString("N0", vi)} VNĐ.");
                sb.AppendLine("• Chiến thuật chốt sale tại quầy: Với khách thường xuyên chơi trên 3 tiếng/ngày, thu ngân gợi ý nâng lên gói Nạp 500K (+20% = 600K) hoặc rủ nhóm bạn góp nạp mốc 1M (+50%) / 2M (+100%).");
            }
            else if (q.Contains("happy") || q.Contains("23h") || q.Contains("đêm"))
            {
                sb.AppendLine($"1. PHÂN TÍCH KHUNG GIỜ HAPPY HOURS ({profile.HappyHourSummary}):");
                sb.AppendLine($"• Trạng thái hiện tại: {snapshot.HappyHourBadge}.");
                sb.AppendLine($"• Công suất hiện tại: {snapshot.InUseStations}/{snapshot.TotalStations} máy ({snapshot.OccupancyRatePercent:0.#}%), còn trống {snapshot.AvailableStations} máy.");
                sb.AppendLine($"• Đề xuất: Phát Broadcast Pop-up trước giờ áp dụng ({profile.HappyHourSummary}) kèm ưu đãi Combo Mì + Nước tăng lực để tăng tỷ lệ khách ở lại khung giờ thấp điểm.");
            }
            else
            {
                sb.AppendLine($"1. CÔNG SUẤT PHÒNG MÁY: {snapshot.InUseStations}/{snapshot.TotalStations} máy đang hoạt động ({snapshot.OccupancyRatePercent:0.#}%)");
                sb.AppendLine($"   • Trống: {snapshot.AvailableStations} máy | Bảo trì: {snapshot.MaintenanceStations} máy | Giải đấu: {snapshot.TournamentLockedStations} máy.");
                foreach (var z in snapshot.ZoneSummaries)
                {
                    sb.AppendLine($"   • {z.ZoneName}: {z.InUse}/{z.Total} đang chơi (Giá hiện tại: {z.AppliedPricePerHour.ToString("N0", vi)}đ/h).");
                }
                sb.AppendLine();
                sb.AppendLine("2. DOANH THU & HỘI VIÊN:");
                sb.AppendLine($"   • Doanh thu hôm nay: {snapshot.TodayRevenue.ToString("N0", vi)} VNĐ ({snapshot.CompletedSessionsToday} phiên đã chốt, {snapshot.ActiveSessionsCount} phiên đang chạy).");
                sb.AppendLine($"   • Tổng doanh thu tích lũy: {snapshot.TotalRevenue.ToString("N0", vi)} VNĐ | Quỹ ví hội viên: {snapshot.TotalWalletBalance.ToString("N0", vi)} VNĐ.");
                sb.AppendLine();
                sb.AppendLine("3. HÀNH ĐỘNG ĐỀ XUẤT NGAY:");
                if (snapshot.MaintenanceStations > 0)
                    sb.AppendLine($"   • Ưu tiên kiểm tra và đưa {snapshot.MaintenanceStations} máy đang bảo trì quay lại phục vụ trước giờ cao điểm.");
                if (snapshot.LowStockItems.Count > 0)
                    sb.AppendLine($"   • Nhập gấp mặt hàng F&B sắp hết: {string.Join(", ", snapshot.LowStockItems.Take(4))}.");
                if (snapshot.OccupancyRatePercent < 50)
                    sb.AppendLine($"   • Tỷ lệ lấp đầy dưới 50%: Đẩy thông báo khuyến mãi nạp 500K (+20%) và quảng bá khung giờ ưu đãi lên nhóm Zalo/Fanpage {profile.DisplayCenterName}.");
                else
                    sb.AppendLine("   • Công suất quán đang tốt: Chủ động chăm sóc đồ uống F&B tại máy để tối đa hóa biên lợi nhuận.");
            }

            if (!string.IsNullOrWhiteSpace(fallbackReason))
            {
                sb.AppendLine();
                sb.AppendLine($"[Ghi chú kỹ thuật] Đang dùng Bộ phân tích cục bộ vì: {fallbackReason}");
            }

            return sb.ToString().Trim();
        }
    }
}
