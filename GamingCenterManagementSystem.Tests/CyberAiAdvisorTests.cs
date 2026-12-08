using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;
using Xunit;

namespace GamingCenterManagementSystem.Tests
{
    [Collection("GamingCenterSequential")]
    public class CyberAiAdvisorTests
    {
        private sealed class FakeHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
            public HttpRequestMessage? LastRequest { get; private set; }
            public string? LastRequestBody { get; private set; }

            public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            {
                _responder = responder;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastRequest = request;
                LastRequestBody = request.Content != null
                    ? await request.Content.ReadAsStringAsync(cancellationToken)
                    : null;
                return _responder(request);
            }
        }

        private static CyberCenterSnapshot CreateSampleSnapshot()
        {
            return new CyberCenterSnapshot
            {
                CapturedAt = new DateTime(2026, 11, 29, 23, 30, 0),
                TotalStations = 30,
                InUseStations = 12,
                AvailableStations = 15,
                MaintenanceStations = 2,
                TournamentLockedStations = 1,
                IsHappyHourActive = true,
                HappyHourBadge = "Đang mở Happy Hours (-40%, còn 11h 30p)",
                ActiveSessionsCount = 12,
                CompletedSessionsToday = 18,
                TodayRevenue = 2_450_000m,
                TotalRevenue = 15_800_000m,
                TotalMembers = 42,
                VipMembers = 9,
                TotalWalletBalance = 8_500_000m,
                LowStockItems = new List<string> { "Bò Húc (còn 3)", "Mì Tôm Trứng Xúc Xích (còn 5)" },
                ActiveTournaments = 1,
                UpcomingTournaments = 2,
                ZoneSummaries = new List<ZoneOccupancySummary>
                {
                    new() { ZoneName = "Dàn Máy Standard", BasePricePerHour = 10000m, AppliedPricePerHour = 6000m, Total = 10, InUse = 4, Available = 5, Maintenance = 1 },
                    new() { ZoneName = "Dàn Máy Master", BasePricePerHour = 13000m, AppliedPricePerHour = 8000m, Total = 10, InUse = 5, Available = 5, Maintenance = 0 },
                    new() { ZoneName = "Dàn Máy Maximum", BasePricePerHour = 15000m, AppliedPricePerHour = 9000m, Total = 10, InUse = 3, Available = 5, Maintenance = 1 }
                }
            };
        }

        [Fact]
        public void BuildSystemInstruction_IncludesMasterGamePoliciesAndLiveMetrics()
        {
            var snapshot = CreateSampleSnapshot();
            var profile = CenterProfileService.Current;
            string instruction = CyberAiAdvisorService.BuildSystemInstruction(snapshot);

            Assert.Contains(profile.DisplayCenterName.ToUpperInvariant(), instruction);
            Assert.Contains(profile.DisplayBranchName, instruction);
            Assert.Contains("12/30", instruction);
            Assert.Contains("2,450,000 VND", instruction);
            Assert.Contains("Bò Húc (còn 3)", instruction);
            Assert.Contains("Dàn Máy Maximum", instruction);
        }

        [Theory]
        [InlineData("Phân tích tình hình quán hôm nay", "STATION OCCUPANCY")]
        [InlineData("Cảnh báo tồn kho F&B và Combo đêm", "F&B INVENTORY STATUS")]
        [InlineData("Ý tưởng giải đấu cộng đồng cuối tuần", "COMMUNITY TOURNAMENT PLAN")]
        [InlineData("Tối ưu gói nạp 500K và hội viên VIP", "MEMBER WALLET FLOAT & PROMO TIER ANALYSIS")]
        [InlineData("Kích cầu khung Happy Hours 23h", "HAPPY HOURS")]
        public async Task AskAsync_WithoutApiKey_UsesOfflineSmartAnalysisGracefully(string question, string expectedHeading)
        {
            string tempSettings = Path.Combine(Path.GetTempPath(), $"gcms_ai_empty_{Guid.NewGuid():N}.json");
            var service = new CyberAiAdvisorService(settingsFilePath: tempSettings);
            var snapshot = CreateSampleSnapshot();

            var result = await service.AskAsync(question, snapshot, apiKey: "");

            Assert.True(result.Success);
            Assert.False(result.UsedLiveApi);
            Assert.Contains(expectedHeading, result.Content);
            Assert.Contains("Local Analytics Engine", result.SourceLabel, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task AskAsync_WithValidGeminiApiResponse_SendsExpectedRequestAndReturnsLiveAnswer()
        {
            string fakeJson = """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      { "text": "Đề xuất Master Game: Nhập thêm Bò Húc và đẩy mạnh Combo Cày Đêm 40K trong khung Happy Hours." }
                    ]
                  }
                }
              ]
            }
            """;

            var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(fakeJson, Encoding.UTF8, "application/json")
            });
            using var client = new HttpClient(handler);
            string tempSettings = Path.Combine(Path.GetTempPath(), $"gcms_ai_live_{Guid.NewGuid():N}.json");
            var service = new CyberAiAdvisorService(client, tempSettings);

            var result = await service.AskAsync(
                "Gợi ý tối ưu đêm nay",
                CreateSampleSnapshot(),
                apiKey: "AIzaSyTestKey123456",
                model: "gemini-2.5-flash",
                history: new List<(string, string)> { ("user", "Chào AI"), ("model", "Chào bạn") });

            Assert.True(result.Success);
            Assert.True(result.UsedLiveApi);
            Assert.Contains("Google Gemini AI", result.SourceLabel);
            Assert.Contains("Combo Cày Đêm 40K", result.Content);

            Assert.NotNull(handler.LastRequest);
            Assert.Contains("generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent", handler.LastRequest!.RequestUri!.ToString());
            Assert.True(handler.LastRequest.Headers.TryGetValues("x-goog-api-key", out var keyValues));
            Assert.Contains("AIzaSyTestKey123456", keyValues!);
            Assert.Contains("system_instruction", handler.LastRequestBody);
            Assert.Contains("Gợi ý tối ưu đêm nay", handler.LastRequestBody);
        }

        [Fact]
        public async Task AskAsync_WhenGeminiReturnsHttpError_FallsBackToOfflineAnalysisWithoutThrowing()
        {
            string errorJson = """{"error":{"code":429,"message":"Quota exceeded for model."}}""";
            var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent(errorJson, Encoding.UTF8, "application/json")
            });
            using var client = new HttpClient(handler);
            string tempSettings = Path.Combine(Path.GetTempPath(), $"gcms_ai_err_{Guid.NewGuid():N}.json");
            var service = new CyberAiAdvisorService(client, tempSettings);

            var result = await service.AskAsync("Phân tích tình hình quán hôm nay", CreateSampleSnapshot(), apiKey: "AIzaSyQuotaTest");

            Assert.True(result.Success);
            Assert.False(result.UsedLiveApi);
            Assert.Contains("Quota exceeded", result.DiagnosticNote);
            Assert.Contains("STATION OCCUPANCY", result.Content);
        }

        [Fact]
        public void SaveSettings_And_LoadSettings_PersistsApiKeyAndModelInIsolatedTempPath()
        {
            string tempSettings = Path.Combine(Path.GetTempPath(), $"gcms_ai_cfg_{Guid.NewGuid():N}", "ai_settings.json");
            try
            {
                var service = new CyberAiAdvisorService(settingsFilePath: tempSettings);
                service.SaveSettings("AIzaSySavedKey999", "gemini-2.5-pro");

                Assert.Equal("AIzaSySavedKey999", service.LoadSavedApiKey());
                Assert.Equal("gemini-2.5-pro", service.LoadSavedModel());
                Assert.Equal("AIzaSySavedKey999", service.ResolveEffectiveApiKey());
            }
            finally
            {
                string? dir = Path.GetDirectoryName(tempSettings);
                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void FormAiAdvisorDialog_InitializesAndSendsOfflinePrompt_OnSTAThread()
        {
            Exception? threadException = null;
            string tempSettings = Path.Combine(Path.GetTempPath(), $"gcms_ai_ui_{Guid.NewGuid():N}.json");

            Thread staThread = new(() =>
            {
                try
                {
                    var aiService = new CyberAiAdvisorService(settingsFilePath: tempSettings);
                    using var dlg = new FormAiAdvisorDialog(aiService, new DBStation(), new DBBilling(), new DBUser(), new DBTournament())
                    {
                        ShowInTaskbar = false,
                        WindowState = FormWindowState.Minimized
                    };
                    dlg.Show();
                    Application.DoEvents();

                    Assert.Contains("AI Operations Advisor", dlg.Text);

                    var sendTask = dlg.SendPromptAsync("Phân tích tình hình quán hôm nay");
                    while (!sendTask.IsCompleted)
                    {
                        Application.DoEvents();
                        Thread.Sleep(15);
                    }
                    sendTask.GetAwaiter().GetResult();

                    dlg.Close();
                }
                catch (Exception ex)
                {
                    threadException = ex;
                }
            });

            staThread.SetApartmentState(ApartmentState.STA);
            staThread.Start();
            bool completed = staThread.Join(TimeSpan.FromSeconds(15));

            Assert.True(completed, "STA thread timed out");
            Assert.Null(threadException);
        }

        [Fact]
        public void Form1_AiAdvisorButton_ExistsAndRespectsRolePermissions_OnSTAThread()
        {
            Exception? threadException = null;

            Thread staThread = new(() =>
            {
                try
                {
                    using var form = new Form1
                    {
                        ShowInTaskbar = false,
                        WindowState = FormWindowState.Minimized
                    };
                    form.Show();
                    Application.DoEvents();

                    Assert.NotNull(form.btnAiAdvisor);
                    Assert.True(form.btnAiAdvisor.Visible);

                    CurrentUserSession.SetUser(new AppUser
                    {
                        UserId = 88,
                        Username = "member88",
                        FullName = "Test Member",
                        Role = "Member",
                        Balance = 100000m
                    });
                    form.ApplyRolePermissions();
                    Assert.False(form.btnAiAdvisor.Enabled);

                    CurrentUserSession.SetUser(new AppUser
                    {
                        UserId = 1,
                        Username = "admin",
                        FullName = "Admin",
                        Role = "Admin"
                    });
                    form.ApplyRolePermissions();
                    Assert.True(form.btnAiAdvisor.Enabled);

                    CurrentUserSession.Clear();
                    form.Close();
                }
                catch (Exception ex)
                {
                    threadException = ex;
                }
            });

            staThread.SetApartmentState(ApartmentState.STA);
            staThread.Start();
            bool completed = staThread.Join(TimeSpan.FromSeconds(15));

            Assert.True(completed, "STA thread timed out");
            Assert.Null(threadException);
        }
    }
}
