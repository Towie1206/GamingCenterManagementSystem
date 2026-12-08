using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;
using Microsoft.Data.SqlClient;
using Xunit;

namespace GamingCenterManagementSystem.Tests
{
    [Collection("GamingCenterSequential")]
    public class BoostOptimizationAndAdminFeaturesTests
    {
        private static SqlConnection ThrowingSqlFactory() => throw new IOException("Simulated Offline SQL");

        private static bool CanConnectLiveSql()
        {
            try
            {
                using var conn = Database.GetConnection();
                conn.Open();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void RunOnSTA(Action action)
        {
            Exception? captured = null;
            var thread = new Thread(() =>
            {
                ThreadExceptionEventHandler threadExceptionHandler = (_, args) => captured ??= args.Exception;
                Application.ThreadException += threadExceptionHandler;
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    captured ??= ex;
                }
                finally
                {
                    Application.ThreadException -= threadExceptionHandler;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (captured != null)
                throw new Exception($"STA thread test failed: {captured.Message}", captured);
        }

        private static string FindRepoRoot()
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Database.sql")))
                    return dir.FullName;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("Không tìm thấy thư mục gốc chứa Database.sql.");
        }

        private static void AssertNoEmojisRecursive(Control root)
        {
            AssertNoEmojiString(root.Text, root.Name);
            foreach (Control child in root.Controls)
                AssertNoEmojisRecursive(child);
        }

        private static void AssertNoEmojiString(string? text, string? controlName)
        {
            if (string.IsNullOrEmpty(text))
                return;

            foreach (var rune in text.EnumerateRunes())
            {
                int v = rune.Value;
                bool isEmoji = (v >= 0x1F300 && v <= 0x1FAFF) || (v >= 0x2600 && v <= 0x27BF);
                Assert.False(isEmoji, $"Control '{controlName}' chứa ký tự emoji ngoài chuẩn: U+{v:X} trong '{text}'");
            }
        }

        // =========================================================================
        // GÓI A1: DYNAMIC HAPPY HOURS & TARIFFPLAN PRICING
        // =========================================================================

        [Fact]
        public void GoiA1_HappyHourPricingEngine_DynamicCenterProfile_CustomWindowDiscountAndDisabled()
        {
            var customOvernight = new CenterProfile
            {
                HappyHourEnabled = true,
                HappyHourStartHour = 22,
                HappyHourEndHour = 8,
                HappyHourDiscountPercent = 30m
            };

            Assert.True(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 22, 0, 0), customOvernight));
            Assert.True(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 7, 59, 0), customOvernight));
            Assert.True(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 8, 0, 30), customOvernight));
            Assert.False(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 8, 1, 0), customOvernight));
            Assert.False(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 15, 0, 0), customOvernight));

            // 25,000 * 0.70 = 17,500
            Assert.Equal(17500m, HappyHourPricingEngine.GetEffectiveHourlyRate(25000m, new DateTime(2026, 6, 1, 23, 0, 0), customOvernight));
            Assert.Equal(25000m, HappyHourPricingEngine.GetEffectiveHourlyRate(25000m, new DateTime(2026, 6, 1, 14, 0, 0), customOvernight));

            // Same-day window: 13:00 - 16:00 at -20%
            var sameDay = new CenterProfile
            {
                HappyHourEnabled = true,
                HappyHourStartHour = 13,
                HappyHourEndHour = 16,
                HappyHourDiscountPercent = 20m
            };
            Assert.True(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 14, 30, 0), sameDay));
            Assert.False(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 17, 0, 0), sameDay));
            Assert.Equal(16000m, HappyHourPricingEngine.GetEffectiveHourlyRate(20000m, new DateTime(2026, 6, 1, 14, 30, 0), sameDay));

            // Equal StartHour == EndHour must disable cleanly
            var equalWindow = new CenterProfile
            {
                HappyHourEnabled = true,
                HappyHourStartHour = 10,
                HappyHourEndHour = 10,
                HappyHourDiscountPercent = 40m
            };
            Assert.False(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 10, 0, 0), equalWindow));

            // Disabled Happy Hours returns full price
            var disabled = new CenterProfile
            {
                HappyHourEnabled = false,
                HappyHourStartHour = 23,
                HappyHourEndHour = 11,
                HappyHourDiscountPercent = 40m
            };
            Assert.False(HappyHourPricingEngine.IsHappyHour(new DateTime(2026, 6, 1, 2, 0, 0), disabled));
            Assert.Equal(18000m, HappyHourPricingEngine.GetEffectiveHourlyRate(18000m, new DateTime(2026, 6, 1, 2, 0, 0), disabled));

            // EvaluateZoneQuote uses custom zone BasePricePerHour
            var engine = new HappyHourPricingEngine();
            var vipZone = new StationZone { ZoneId = 9, ZoneName = "VIP Pro", BasePricePerHour = 25000m };
            var quote = engine.EvaluateZoneQuote(vipZone, new DateTime(2026, 6, 1, 23, 30, 0), customOvernight);
            Assert.True(quote.IsHappyHourActive);
            Assert.Equal(25000m, quote.StandardPricePerHour);
            Assert.Equal(17500m, quote.AppliedPricePerHour);
            Assert.Equal(30m, quote.DiscountPercent);
        }

        [Fact]
        public void GoiA1_CloseStationSession_AppliesDynamicHappyHoursAndEditedTariffPlan_Offline()
        {
            var originalProfile = CenterProfileService.Current;
            var billing = new DBBilling(ThrowingSqlFactory);
            var originalPlans = billing.GetAllPlans();
            try
            {
                // Custom Happy Hours: 22:00 - 06:00, -25%
                CenterProfileService.SetCurrentInMemory(new CenterProfile
                {
                    CenterName = "Test Cyber",
                    HappyHourEnabled = true,
                    HappyHourStartHour = 22,
                    HappyHourEndHour = 6,
                    HappyHourDiscountPercent = 25m,
                    DefaultVatPercent = 8m
                });

                // 1. Hourly session settled during Happy Hours (02:00): 20,000 -25% = 15,000/h * 2h = 30,000
                var happyResult = billing.CloseStationSession(
                    stationId: 1,
                    basePricePerHour: 20000m,
                    endTime: new DateTime(2026, 6, 2, 2, 0, 0),
                    fallbackTariffType: "Hourly",
                    fallbackStartTime: new DateTime(2026, 6, 2, 0, 0, 0));

                Assert.True(happyResult.IsHappyHourApplied);
                Assert.Equal(15000m, happyResult.AppliedHourlyRate);
                Assert.Equal(30000m, happyResult.PlayCost);
                Assert.Contains("Happy Hours", happyResult.TariffDisplayName);

                // 2. Hourly session settled outside Happy Hours (15:00): full 20,000/h * 2h = 40,000
                var stdResult = billing.CloseStationSession(
                    stationId: 1,
                    basePricePerHour: 20000m,
                    endTime: new DateTime(2026, 6, 2, 15, 0, 0),
                    fallbackTariffType: "Hourly",
                    fallbackStartTime: new DateTime(2026, 6, 2, 13, 0, 0));

                Assert.False(stdResult.IsHappyHourApplied);
                Assert.Equal(20000m, stdResult.AppliedHourlyRate);
                Assert.Equal(40000m, stdResult.PlayCost);

                // 3. Edited NightCombo TariffPlan (FixedPrice 55,000 instead of hardcoded 45,000)
                var nightPlan = billing.GetAllPlans().First(p => p.TariffType.Equals("NightCombo", StringComparison.OrdinalIgnoreCase));
                nightPlan.FixedPrice = 55000m;
                billing.UpdatePlan(nightPlan);

                var nightResult = billing.CloseStationSession(
                    stationId: 1,
                    basePricePerHour: 15000m,
                    endTime: new DateTime(2026, 6, 2, 5, 0, 0),
                    fallbackTariffType: "NightCombo",
                    fallbackStartTime: new DateTime(2026, 6, 1, 22, 30, 0));

                Assert.Equal(55000m, nightResult.PlayCost);

                // 4. Edited Tournament TariffPlan (DiscountRate 0.30 instead of hardcoded 0.50 -> pays 70%)
                var tourPlan = billing.GetAllPlans().First(p => p.TariffType.Equals("Tournament", StringComparison.OrdinalIgnoreCase));
                tourPlan.DiscountRate = 0.30;
                billing.UpdatePlan(tourPlan);

                var tourResult = billing.CloseStationSession(
                    stationId: 1,
                    basePricePerHour: 20000m,
                    endTime: new DateTime(2026, 6, 2, 14, 0, 0),
                    fallbackTariffType: "Tournament",
                    fallbackStartTime: new DateTime(2026, 6, 2, 12, 0, 0));

                Assert.Equal(28000m, tourResult.PlayCost); // 2h * 20,000 * 0.70 = 28,000
            }
            finally
            {
                CenterProfileService.SetCurrentInMemory(originalProfile);
                foreach (var orig in originalPlans)
                {
                    try { billing.UpdatePlan(orig); } catch { }
                }
            }
        }

        [Fact]
        public void GoiA1_HappyHourRevenueAnalysis_RespectsCustomCenterProfileWindowAndDisabled()
        {
            var custom = new CenterProfile
            {
                HappyHourEnabled = true,
                HappyHourStartHour = 21,
                HappyHourEndHour = 7,
                HappyHourDiscountPercent = 35m
            };

            Assert.True(HappyHourRevenueAnalysis.IsHappyHour(new DateTime(2026, 6, 1, 21, 0, 0), custom));
            Assert.True(HappyHourRevenueAnalysis.IsHappyHour(new DateTime(2026, 6, 1, 6, 59, 0), custom));
            Assert.False(HappyHourRevenueAnalysis.IsHappyHour(new DateTime(2026, 6, 1, 7, 0, 0), custom));
            Assert.False(HappyHourRevenueAnalysis.IsHappyHour(new DateTime(2026, 6, 1, 20, 59, 0), custom));

            var sessions = new[]
            {
                new GamingSession { SessionId = 1, Status = "Completed", EndTime = new DateTime(2026, 6, 1, 21, 30, 0), PlayCost = 20000m, ServiceCost = 10000m, TotalCost = 30000m },
                new GamingSession { SessionId = 2, Status = "Completed", EndTime = new DateTime(2026, 6, 1, 14, 0, 0), PlayCost = 40000m, ServiceCost = 0m, TotalCost = 40000m }
            };

            var summary = HappyHourRevenueAnalysis.Summarize(sessions, new DateTime(2026, 6, 1), new DateTime(2026, 6, 1), custom);
            Assert.Equal(2, summary.Count);
            Assert.Equal(30000m, summary.Single(x => x.Period == "Happy Hours").Revenue);
            Assert.Equal(40000m, summary.Single(x => x.Period == "Standard Hours").Revenue);

            // Disabled Happy Hours routes all sessions to standard
            var disabled = new CenterProfile { HappyHourEnabled = false, HappyHourStartHour = 21, HappyHourEndHour = 7 };
            var disabledSummary = HappyHourRevenueAnalysis.Summarize(sessions, new DateTime(2026, 6, 1), new DateTime(2026, 6, 1), disabled);
            Assert.Single(disabledSummary);
            Assert.Equal("Standard Hours", disabledSummary[0].Period);
            Assert.Equal(70000m, disabledSummary[0].Revenue);
        }

        // =========================================================================
        // GÓI A2: 80MM THERMAL RECEIPT ON POS STATION CLOSURE
        // =========================================================================

        [Fact]
        public void GoiA2_ThermalReceiptFormatter_FormatSessionReceipt_CompleteAndMax40Chars()
        {
            var result = new SessionCloseResult
            {
                SessionId = 42,
                StationId = 7,
                StationName = "VIP-07",
                UserId = 12,
                Username = "proplayer99",
                TariffType = "Hourly",
                TariffDisplayName = "Tính giờ tiêu chuẩn (Happy Hours -40%)",
                StartTime = new DateTime(2026, 6, 1, 1, 0, 0),
                EndTime = new DateTime(2026, 6, 1, 3, 0, 0),
                AppliedHourlyRate = 9000m,
                IsHappyHourApplied = true,
                VatPercent = 8m,
                PlayCost = 18000m,
                ServiceCost = 35000m,
                TotalCost = 53000m,
                WalletDeducted = 40000m,
                CashDue = 13000m,
                RemainingBalance = 0m
            };

            var services = new List<SessionServiceDetail>
            {
                new() { SessionServiceId = 1, SessionId = 42, ServiceName = "Mì Trứng Xúc Xích", Quantity = 1, UnitPrice = 25000m, TotalPrice = 25000m, OrderStatus = "Served" },
                new() { SessionServiceId = 2, SessionId = 42, ServiceName = "Sting Dâu", Quantity = 1, UnitPrice = 10000m, TotalPrice = 10000m, OrderStatus = "Pending" },
                new() { SessionServiceId = 3, SessionId = 42, ServiceName = "Món Đã Hủy Không Tính", Quantity = 2, UnitPrice = 20000m, TotalPrice = 40000m, OrderStatus = "Cancelled" }
            };

            string receipt = ThermalReceiptFormatter.FormatSessionReceipt(result, services, "Thu ngân A");

            Assert.Contains("INV-000042", receipt);
            Assert.Contains("VIP-07", receipt);
            Assert.Contains("proplayer99", receipt);
            Assert.Contains("Mì Trứng Xúc Xích", receipt);
            Assert.Contains("Sting Dâu", receipt);
            Assert.DoesNotContain("Món Đã Hủy Không Tính", receipt);
            Assert.Contains("VAT (8%", receipt);
            Assert.Contains("Wallet Deducted: 40,000 VND", receipt);
            Assert.Contains("Cash Due: 13,000 VND", receipt);
            Assert.Contains("Remaining Balance: 0 VND", receipt);

            string[] lines = receipt.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            foreach (string line in lines)
            {
                Assert.True(line.Length <= 40, $"Dòng vượt quá 40 ký tự ({line.Length}): '{line}'");
            }
        }

        [Fact]
        public void GoiA2_Form1_CloseStation_LaunchesThermalReceiptDialogWithCompleteDetailsOnSta()
        {
            if (!CanConnectLiveSql())
                return;

            var dbStation = new DBStation();
            var dbUser = new DBUser();
            var dbBilling = new DBBilling();
            var availableStation = dbStation.GetAll().FirstOrDefault(s => s.Status == "Available");
            var firstItem = dbBilling.GetAllServiceItems(activeOnly: true).FirstOrDefault(i => i.StockQuantity >= 2);
            if (availableStation == null || firstItem == null)
                return;

            int originalStock = firstItem.StockQuantity;
            int openedSessionId = 0;

            RunOnSTA(() =>
            {
                try
                {
                    CurrentUserSession.SetSession(1, "admin", "Admin", "Chủ Quán");
                    using var form1 = new Form1(dbStation, dbUser, dbBilling)
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new Point(0, 0),
                        Opacity = 0
                    };

                    string? capturedReceiptText = null;
                    int launchCount = 0;
                    form1.SetPromptHandler((_, _, _, _) => DialogResult.OK);
                    form1.SetReceiptDialogLauncher(dlg =>
                    {
                        launchCount++;
                        capturedReceiptText = dlg.ReceiptText;
                        AssertNoEmojisRecursive(dlg);
                    });

                    form1.Show();
                    Application.DoEvents();

                    var selectMethod = typeof(Form1).GetMethod("SelectStation", BindingFlags.NonPublic | BindingFlags.Instance);
                    Assert.NotNull(selectMethod);
                    selectMethod!.Invoke(form1, new object[] { availableStation });

                    var btnMoMay = form1.Controls.Find("btnMoMay", true).OfType<Button>().First();
                    var btnDongMay = form1.Controls.Find("btnDongMay", true).OfType<Button>().First();

                    btnMoMay.PerformClick();
                    Application.DoEvents();

                    var activeSession = dbBilling.GetActiveSession(availableStation.StationId);
                    Assert.NotNull(activeSession);
                    openedSessionId = activeSession!.SessionId;
                    Assert.True(dbBilling.OrderServiceForSession(openedSessionId, firstItem.ServiceId, 1, "Ít đá"));

                    selectMethod.Invoke(form1, new object[] { dbStation.GetById(availableStation.StationId)! });
                    btnDongMay.PerformClick();
                    Application.DoEvents();

                    Assert.Equal(1, launchCount);
                    Assert.NotNull(capturedReceiptText);
                    Assert.Contains(availableStation.StationName, capturedReceiptText!);
                    Assert.Contains(firstItem.ServiceName, capturedReceiptText!);
                    Assert.Contains("GRAND TOTAL", capturedReceiptText!);
                    Assert.Contains("VAT (", capturedReceiptText!);

                    form1.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                    if (openedSessionId > 0)
                    {
                        using var conn = Database.GetConnection();
                        conn.Open();
                        using (var c1 = new SqlCommand("DELETE FROM dbo.SessionService WHERE SessionId = @Id", conn))
                        {
                            c1.Parameters.Add("@Id", SqlDbType.Int).Value = openedSessionId;
                            c1.ExecuteNonQuery();
                        }
                        using (var c2 = new SqlCommand("DELETE FROM dbo.GamingSession WHERE SessionId = @Id", conn))
                        {
                            c2.Parameters.Add("@Id", SqlDbType.Int).Value = openedSessionId;
                            c2.ExecuteNonQuery();
                        }
                        using (var c3 = new SqlCommand("UPDATE dbo.ComputerStation SET Status = N'Available' WHERE StationId = @StId", conn))
                        {
                            c3.Parameters.Add("@StId", SqlDbType.Int).Value = availableStation.StationId;
                            c3.ExecuteNonQuery();
                        }
                        using (var c4 = new SqlCommand("UPDATE dbo.ServiceItem SET StockQuantity = @Qty WHERE ServiceId = @SvcId", conn))
                        {
                            c4.Parameters.Add("@Qty", SqlDbType.Int).Value = originalStock;
                            c4.Parameters.Add("@SvcId", SqlDbType.Int).Value = firstItem.ServiceId;
                            c4.ExecuteNonQuery();
                        }
                    }
                }
            });
        }

        // =========================================================================
        // GÓI A3: SHIFT HANDOVER SQL PERSISTENCE & HISTORY TAB
        // =========================================================================

        [Fact]
        public void GoiA3_DBShiftHandover_SaveQueryDelete_LiveSqlAndOfflineFallback()
        {
            // 1. Offline fallback + date validation
            DBShiftHandover.ClearFallbackRecords();
            var offlineDal = new DBShiftHandover(ThrowingSqlFactory);
            var rec = new ShiftHandoverRecord
            {
                ShiftName = "Ca Sáng (07:00 - 14:00)",
                CashierName = "Thu ngân Test",
                ReceiverName = "Thu ngân Ca 2",
                CompletedSessionCount = 12,
                PlayRevenue = 420000m,
                ServiceRevenue = 180000m,
                WalletTopUpCashReceived = 300000m,
                WalletTopUpCashDrawer = 300000m,
                WalletTopUpPromoBonus = 60000m,
                ExpectedCash = 900000m,
                ActualCash = 905000m,
                Variance = 5000m,
                StatusLabel = "Dư két",
                Notes = "Dư 5k tiền lẻ"
            };

            Assert.True(offlineDal.SaveHandover(rec));
            Assert.True(rec.HandoverId > 0);
            var offlineList = offlineDal.GetHistory(DateTime.Today.AddDays(-1), DateTime.Today);
            Assert.Contains(offlineList, x => x.CashierName == "Thu ngân Test" && x.Variance == 5000m);
            Assert.Throws<ArgumentException>(() => offlineDal.GetHistory(DateTime.Today, DateTime.Today.AddDays(-2)));

            // 2. Live SQL round-trip with strict cleanup
            if (CanConnectLiveSql())
            {
                var liveDal = new DBShiftHandover();
                var liveRec = new ShiftHandoverRecord
                {
                    ShiftName = "Ca Tối Test (22:00 - 07:00)",
                    CashierName = "AutoTest_Cashier",
                    ReceiverName = "AutoTest_Next",
                    CompletedSessionCount = 5,
                    PlayRevenue = 150000m,
                    ServiceRevenue = 50000m,
                    WalletTopUpCashReceived = 200000m,
                    WalletTopUpCashDrawer = 200000m,
                    WalletTopUpPromoBonus = 0m,
                    ExpectedCash = 400000m,
                    ActualCash = 400000m,
                    Variance = 0m,
                    StatusLabel = "Khớp két",
                    Notes = "Live SQL verification"
                };

                try
                {
                    Assert.True(liveDal.SaveHandover(liveRec));
                    Assert.True(liveRec.HandoverId > 0);

                    var queried = liveDal.GetHistory(DateTime.Today.AddDays(-1), DateTime.Today.AddDays(1));
                    Assert.Contains(queried, x => x.HandoverId == liveRec.HandoverId && x.CashierName == "AutoTest_Cashier");
                }
                finally
                {
                    if (liveRec.HandoverId > 0)
                        liveDal.DeleteHandover(liveRec.HandoverId);
                }
            }
        }

        [Fact]
        public void GoiA3_FormShiftHandoverDialog_RendersTwoTabsAndSavesHistoryOnSta()
        {
            RunOnSTA(() =>
            {
                DBShiftHandover.ClearFallbackRecords();
                var offlineShiftDal = new DBShiftHandover(ThrowingSqlFactory);
                var offlineBilling = new DBBilling(ThrowingSqlFactory);
                var offlineUser = new DBUser(ThrowingSqlFactory);

                using var dlg = new FormShiftHandoverDialog(offlineBilling, new DBStation(), offlineUser, offlineShiftDal);
                AssertNoEmojisRecursive(dlg);

                var tabControl = dlg.Controls.Find("tabShiftMain", true).OfType<TabControl>().FirstOrDefault();
                Assert.NotNull(tabControl);
                Assert.Equal(2, tabControl!.TabPages.Count);

                // Original control names preserved
                Assert.Single(dlg.Controls.Find("cboCaLamViec", true));
                Assert.Single(dlg.Controls.Find("txtNhanVienBanGiao", true));
                Assert.Single(dlg.Controls.Find("txtNhanVienNhanCa", true));
                Assert.Single(dlg.Controls.Find("txtTienMatThucDem", true));
                Assert.Single(dlg.Controls.Find("lblChenhLechKet", true));
                Assert.Single(dlg.Controls.Find("txtGhiChuBanGiao", true));

                Assert.True(dlg.SaveCurrentShiftHandover(out string saveMsg));
                Assert.False(string.IsNullOrWhiteSpace(saveMsg));

                var historyGrid = dlg.Controls.Find("dgvLichSuChotCa", true).OfType<DataGridView>().FirstOrDefault();
                Assert.NotNull(historyGrid);
                Assert.True(historyGrid!.Rows.Count >= 1);
            });
        }

        // =========================================================================
        // GÓI A4: DYNAMIC STATION NAMES, FORMREVENUEREPORT OFFLINE & BILLING CSV
        // =========================================================================

        [Fact]
        public void GoiA4_RevenueReportAndCsvExport_UsesDynamicStationNamesAndRfc4180Escaping()
        {
            var sessions = new List<GamingSession>
            {
                new()
                {
                    SessionId = 101,
                    StationId = 1,
                    StartTime = new DateTime(2026, 6, 1, 10, 0, 0),
                    EndTime = new DateTime(2026, 6, 1, 12, 0, 0),
                    TariffType = "Hourly",
                    PlayCost = 30000m,
                    ServiceCost = 20000m,
                    TotalCost = 50000m,
                    Status = "Completed"
                },
                new()
                {
                    SessionId = 102,
                    StationId = 5,
                    StartTime = new DateTime(2026, 6, 1, 13, 0, 0),
                    EndTime = new DateTime(2026, 6, 1, 15, 0, 0),
                    TariffType = "Tournament",
                    PlayCost = 15000m,
                    ServiceCost = 0m,
                    TotalCost = 15000m,
                    Status = "Completed"
                }
            };

            var stationNames = new Dictionary<int, string>
            {
                [1] = "VIP-01",
                [5] = "PRO, \"ESPORTS\"-05"
            };

            string txtReport = DBBilling.BuildRevenueShiftReport(
                sessions,
                new DateTime(2026, 6, 1),
                new DateTime(2026, 6, 1),
                stationNames);
            Assert.Contains("VIP-01", txtReport);
            Assert.Contains("PRO, \"ESPORTS\"-05", txtReport);
            Assert.DoesNotContain("PC-01", txtReport);

            string csvReport = DBBilling.BuildRevenueCsvReport(
                sessions,
                new DateTime(2026, 6, 1),
                new DateTime(2026, 6, 1),
                stationNames);
            Assert.Contains("VIP-01", csvReport);
            Assert.Contains("\"PRO, \"\"ESPORTS\"\"-05\"", csvReport);
            Assert.Contains("SUMMARY", csvReport);
            Assert.DoesNotContain("PC-01", csvReport);
        }

        [Fact]
        public void GoiA4_FormRevenueReport_OfflineFallback_DoesNotCrashAndUsesDynamicStationNameOnSta()
        {
            RunOnSTA(() =>
            {
                var stationDal = new DBStation();
                var offlineUser = new DBUser(ThrowingSqlFactory);
                var offlineBilling = new DBBilling(ThrowingSqlFactory);

                // Rename Station #1 temporarily to verify dynamic display in FormRevenueReport offline fallback
                var st1 = stationDal.GetAll().First(s => s.StationId == 1);
                string originalName = st1.StationName;
                try
                {
                    st1.StationName = "ARENA-VIP-09";
                    stationDal.Update(st1);

                    // Ensure at least 1 active session on Station 1 in offline billing
                    if (offlineBilling.GetActiveSession(1) == null)
                        offlineBilling.OpenStationSession(1, null, "Hourly", startTime: null, minimumRequiredBalance: 0m);

                    using var form = new FormRevenueReport(offlineBilling, stationDal, offlineUser, ThrowingSqlFactory)
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new Point(0, 0),
                        Opacity = 0
                    };
                    form.Show();
                    Application.DoEvents();

                    Assert.True(form.IsOfflineMode);
                    var cmbSession = typeof(FormRevenueReport)
                        .GetField("sessions", BindingFlags.NonPublic | BindingFlags.Instance)
                        ?.GetValue(form) as ComboBox;
                    Assert.NotNull(cmbSession);
                    var displays = cmbSession!.Items.Cast<object>().Select(o => o.ToString() ?? string.Empty).ToList();
                    Assert.Contains(displays, d => d.Contains("ARENA-VIP-09"));
                    Assert.DoesNotContain(displays, d => d.Contains("PC-01"));

                    form.Close();
                }
                finally
                {
                    st1.StationName = originalName;
                    try { stationDal.Update(st1); } catch { }
                    try { offlineBilling.CloseStationSession(1, 10000m); } catch { }
                }
            });
        }

        [Fact]
        public void GoiA4_FormBilling_HasAdminAuditButtonAndQueueButtonsWithoutEmojisOnSta()
        {
            RunOnSTA(() =>
            {
                try
                {
                    CurrentUserSession.SetSession(1, "admin", "Admin", "Chủ Quán");
                    string? unexpectedPopup = null;
                    using var form = new FormBilling
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new Point(0, 0),
                        Opacity = 0
                    };
                    form.SetPromptHandler((msg, caption, _, _) =>
                    {
                        unexpectedPopup = $"{caption}: {msg}";
                        return DialogResult.OK;
                    });
                    form.Show();
                    Application.DoEvents();

                    Assert.Null(unexpectedPopup);
                    AssertNoEmojisRecursive(form);
                    var btnAudit = form.Controls.Find("btnMoNhatKyAudit", true).OfType<Button>().FirstOrDefault();
                    Assert.NotNull(btnAudit);
                    Assert.True(btnAudit!.Visible);
                    Assert.True(btnAudit.Enabled);

                    var btnServed = form.Controls.Find("btnDuyetDonFnB", true).OfType<Button>().FirstOrDefault();
                    var btnCancel = form.Controls.Find("btnHuyDonFnB", true).OfType<Button>().FirstOrDefault();
                    Assert.NotNull(btnServed);
                    Assert.NotNull(btnCancel);

                    form.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                }
            });
        }

        // =========================================================================
        // GÓI A5: LOYALTY REWARD INTEGRATION IN DBUSER & FORMMEMBER
        // =========================================================================

        [Fact]
        public void GoiA5_LoyaltyReward_SupportsStandardSilverGoldAndLegacyTiers()
        {
            // Standard / Member -> 1.0x (100,000 / 1,000 = 100 pts)
            Assert.Equal(100, LoyaltyReward.CalculatePoints(100000m, "Standard"));
            Assert.Equal(100, LoyaltyReward.CalculatePoints(100000m, "Member"));
            Assert.Equal(1.0, LoyaltyReward.GetTierMultiplier("Standard"));

            // Silver / VIP -> 1.5x (100 * 1.5 = 150 pts)
            Assert.Equal(150, LoyaltyReward.CalculatePoints(100000m, "Silver"));
            Assert.Equal(150, LoyaltyReward.CalculatePoints(100000m, "VIP"));
            Assert.Equal(1.5, LoyaltyReward.GetTierMultiplier("Silver"));

            // Gold / Tournament -> 2.0x (100 * 2.0 = 200 pts)
            Assert.Equal(200, LoyaltyReward.CalculatePoints(100000m, "Gold"));
            Assert.Equal(200, LoyaltyReward.CalculatePoints(100000m, "Tournament"));
            Assert.Equal(2.0, LoyaltyReward.GetTierMultiplier("Gold"));

            // Boundary values & redemption
            Assert.Equal(0, LoyaltyReward.CalculatePoints(0m, "Gold"));
            Assert.Equal(0, LoyaltyReward.CalculatePoints(-50000m, "Gold"));
            Assert.Equal(5000m, LoyaltyReward.RedeemPointsToCash(50));
            Assert.Equal(0m, LoyaltyReward.RedeemPointsToCash(0));
            Assert.Equal(0m, LoyaltyReward.RedeemPointsToCash(-10));
        }

        [Fact]
        public void GoiA5_DBUser_TopUpEarnsPointsAndRedeemLoyaltyPoints_LiveSqlAndOffline()
        {
            // 1. Offline verification
            DBAuditLog.ClearFallbackLogs();
            var offlineUserDal = new DBUser(ThrowingSqlFactory);
            var target = offlineUserDal.GetAll().First(u => u.Role == "Member" && u.IsActive);
            int pointsBefore = target.LoyaltyPoints;
            decimal balanceBefore = target.Balance;

            // Top up 500,000đ -> automatically earns >= 50 points
            Assert.True(offlineUserDal.TopUpBalance(target.UserId, 500000m, "Cash at Counter"));
            var afterTopUp = offlineUserDal.GetById(target.UserId)!;
            Assert.True(afterTopUp.LoyaltyPoints >= pointsBefore + 50);

            // Reject below minimum 50 points
            Assert.False(offlineUserDal.RedeemLoyaltyPoints(target.UserId, 20, out _, out string minErr));
            Assert.Contains("Minimum redemption", minErr, StringComparison.OrdinalIgnoreCase);

            // Reject excessive points
            Assert.False(offlineUserDal.RedeemLoyaltyPoints(target.UserId, afterTopUp.LoyaltyPoints + 500, out _, out string insErr));
            Assert.Contains("Insufficient loyalty points", insErr, StringComparison.OrdinalIgnoreCase);

            // Valid redemption of 50 points -> +5,000 VNĐ
            int ptsBeforeRedeem = afterTopUp.LoyaltyPoints;
            decimal balBeforeRedeem = afterTopUp.Balance;
            Assert.True(offlineUserDal.RedeemLoyaltyPoints(target.UserId, 50, out decimal cashCredited, out string redeemErr), redeemErr);
            Assert.Equal(5000m, cashCredited);

            var afterRedeem = offlineUserDal.GetById(target.UserId)!;
            Assert.Equal(ptsBeforeRedeem - 50, afterRedeem.LoyaltyPoints);
            Assert.Equal(balBeforeRedeem + 5000m, afterRedeem.Balance);

            var walletLogs = offlineUserDal.GetWalletTransactionsByUserId(target.UserId);
            Assert.Contains(walletLogs, tx => tx.TransactionType == "Refund" && tx.PaymentMethod == LoyaltyReward.RedemptionPaymentMethod && tx.Amount == 5000m);

            // 2. Live SQL verification with guaranteed cleanup
            if (CanConnectLiveSql())
            {
                var liveUserDal = new DBUser();
                string suffix = Guid.NewGuid().ToString("N")[..8];
                string uniqueCccd = $"0799{Random.Shared.Next(10000000, 99999999)}";
                var tempUser = new AppUser
                {
                    Username = $"loyalty_{suffix}",
                    FullName = "Loyalty Live Test",
                    CitizenId = uniqueCccd,
                    Role = "Member",
                    MemberTier = "Standard",
                    Balance = 10000m
                };
                int createdId = 0;
                try
                {
                    Assert.True(liveUserDal.CreateMember(tempUser, "Secret123", out string createErr), createErr);
                    createdId = tempUser.UserId;
                    Assert.True(createdId > 0);

                    // TopUp 500,000đ -> upgrades tier to Gold and awards points >= 50
                    Assert.True(liveUserDal.TopUpBalance(createdId, 500000m, "Cash at Counter"));
                    var refreshed = liveUserDal.GetById(createdId)!;
                    Assert.True(refreshed.LoyaltyPoints >= 50, $"Expected >= 50 points after 500k topup, got {refreshed.LoyaltyPoints}");

                    int pts = refreshed.LoyaltyPoints;
                    decimal bal = refreshed.Balance;
                    Assert.True(liveUserDal.RedeemLoyaltyPoints(createdId, 50, out decimal liveCash, out string liveErr), liveErr);
                    Assert.Equal(5000m, liveCash);

                    var afterLiveRedeem = liveUserDal.GetById(createdId)!;
                    Assert.Equal(pts - 50, afterLiveRedeem.LoyaltyPoints);
                    Assert.Equal(bal + 5000m, afterLiveRedeem.Balance);
                }
                finally
                {
                    if (createdId > 0)
                    {
                        using var conn = Database.GetConnection();
                        conn.Open();
                        using (var cmd1 = new SqlCommand("DELETE FROM dbo.WalletTransaction WHERE UserId = @Id", conn))
                        {
                            cmd1.Parameters.Add("@Id", SqlDbType.Int).Value = createdId;
                            cmd1.ExecuteNonQuery();
                        }
                        using (var cmd2 = new SqlCommand("DELETE FROM dbo.AppUser WHERE UserId = @Id", conn))
                        {
                            cmd2.Parameters.Add("@Id", SqlDbType.Int).Value = createdId;
                            cmd2.ExecuteNonQuery();
                        }
                    }
                }
            }
        }

        [Fact]
        public void GoiA5_FormMember_RendersLoyaltyGroupAndResetButton_AndKeepsExactly3TabsOnSta()
        {
            RunOnSTA(() =>
            {
                try
                {
                    CurrentUserSession.SetSession(1, "admin", "Admin", "Chủ Quán");
                    var offlineUser = new DBUser(ThrowingSqlFactory);
                    using var form = new FormMember(offlineUser)
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new Point(0, 0),
                        Opacity = 0
                    };
                    form.Show();
                    Application.DoEvents();

                    var tabMain = form.Controls.Find("tabMain", true).OfType<TabControl>().FirstOrDefault();
                    Assert.NotNull(tabMain);
                    Assert.Equal(3, tabMain!.TabPages.Count);

                    Assert.NotNull(form.Controls.Find("grpDiemThuong", true).FirstOrDefault());
                    Assert.NotNull(form.Controls.Find("btnDoiDiem", true).FirstOrDefault());
                    Assert.NotNull(form.Controls.Find("nudDiemDoi", true).FirstOrDefault());
                    Assert.NotNull(form.Controls.Find("btnCapLaiMatKhau", true).FirstOrDefault());

                    var dgv = form.Controls.Find("dgvHoiVien", true).OfType<DataGridView>().FirstOrDefault();
                    Assert.NotNull(dgv);
                    Assert.True(dgv!.Columns.Contains("DiemThuong"));

                    form.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                }
            });
        }

        // =========================================================================
        // GÓI B1: AUDIT LOG (SQL + FILTER + CSV + AUTO-LOGGING + VIEWER)
        // =========================================================================

        [Fact]
        public void GoiB1_DBAuditLog_LiveSqlAndOffline_FilterAndCsvExport()
        {
            DBAuditLog.ClearFallbackLogs();
            var offlineAudit = new DBAuditLog(ThrowingSqlFactory);

            Assert.True(offlineAudit.AddLog(new AuditLogEntry
            {
                CreatedAt = new DateTime(2026, 6, 1, 9, 0, 0),
                ActorUsername = "admin",
                ActorRole = "Admin",
                ActionType = AuditActionType.PasswordReset,
                TargetEntity = "AppUser",
                TargetId = "12",
                Details = "Reset mật khẩu, ghi chú \"khẩn\"",
                Severity = "Critical"
            }));

            Assert.True(offlineAudit.AddLog(new AuditLogEntry
            {
                CreatedAt = new DateTime(2026, 6, 2, 14, 0, 0),
                ActorUsername = "staff01",
                ActorRole = "Staff",
                ActionType = AuditActionType.WalletTopUp,
                TargetEntity = "AppUser",
                TargetId = "15",
                Details = "Nạp ví 100,000đ",
                Severity = "Info"
            }));

            var onlyCritical = offlineAudit.QueryLogs(
                fromDate: new DateTime(2026, 6, 1),
                toDate: new DateTime(2026, 6, 2),
                actorKeyword: "admin",
                actionType: AuditActionType.PasswordReset,
                severity: "Critical");
            Assert.Single(onlyCritical);
            Assert.Equal("admin", onlyCritical[0].ActorUsername);

            Assert.Throws<ArgumentException>(() => offlineAudit.QueryLogs(new DateTime(2026, 6, 5), new DateTime(2026, 6, 1)));

            string csv = DBAuditLog.ExportToCsv(onlyCritical);
            Assert.Contains("Log ID,Timestamp,Actor Username", csv);
            Assert.Contains("\"Reset mật khẩu, ghi chú \"\"khẩn\"\"\"", csv);

            // Live SQL test + cleanup
            if (CanConnectLiveSql())
            {
                var liveAudit = new DBAuditLog();
                var entry = new AuditLogEntry
                {
                    ActorUsername = "autotest_audit",
                    ActorRole = "Admin",
                    ActionType = AuditActionType.SettingsChanged,
                    TargetEntity = "CenterSettings",
                    TargetId = "1",
                    Details = "Kiểm thử tự động AuditLog SQL",
                    Severity = "Info"
                };

                try
                {
                    Assert.True(liveAudit.AddLog(entry));
                    Assert.True(entry.AuditId > 0);
                    var found = liveAudit.QueryLogs(DateTime.Today.AddDays(-1), DateTime.Today.AddDays(1), "autotest_audit", AuditActionType.SettingsChanged);
                    Assert.Contains(found, x => x.AuditId == entry.AuditId);
                }
                finally
                {
                    if (entry.AuditId > 0)
                    {
                        using var conn = Database.GetConnection();
                        conn.Open();
                        using var cmd = new SqlCommand("DELETE FROM dbo.AuditLog WHERE AuditId = @Id", conn);
                        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = entry.AuditId;
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        [Fact]
        public void GoiB1_SensitiveOperations_EmitAuditLogsAutomatically_Offline()
        {
            DBAuditLog.ClearFallbackLogs();
            var offlineUserDal = new DBUser(ThrowingSqlFactory);
            var member = offlineUserDal.GetAll().First(u => u.Role == "Member" && u.IsActive);

            // 1. Failed login
            Assert.False(offlineUserDal.TryAuthenticate("nonexistent_user_xyz", "wrongpass", out _, out _));

            // 2. Account lock + unlock
            Assert.True(offlineUserDal.SetUserActiveStatus(member.UserId, false));
            Assert.True(offlineUserDal.SetUserActiveStatus(member.UserId, true));

            // 3. TopUp + Deduct
            Assert.True(offlineUserDal.TopUpBalance(member.UserId, 50000m, "Cash at Counter"));
            Assert.True(offlineUserDal.DeductBalance(member.UserId, 10000m));

            // 4. Close session
            var offlineBilling = new DBBilling(ThrowingSqlFactory);
            offlineBilling.CloseStationSession(1, 10000m, DateTime.Now, fallbackStartTime: DateTime.Now.AddHours(-1));

            var logs = DBAuditLog.GetFallbackSnapshot();
            Assert.Contains(logs, l => l.ActionType == AuditActionType.LoginFailed);
            Assert.Contains(logs, l => l.ActionType == AuditActionType.AccountLockToggle);
            Assert.Contains(logs, l => l.ActionType == AuditActionType.WalletTopUp);
            Assert.Contains(logs, l => l.ActionType == AuditActionType.WalletDeduct);
            Assert.Contains(logs, l => l.ActionType == AuditActionType.SessionClose);
        }

        [Fact]
        public void GoiB1_FormAuditLogDialog_LoadsAndFiltersLogsWithoutEmojisOnSta()
        {
            RunOnSTA(() =>
            {
                try
                {
                    CurrentUserSession.SetSession(1, "admin", "Admin", "Chủ Quán");
                    DBAuditLog.ClearFallbackLogs();
                    var offlineAudit = new DBAuditLog(ThrowingSqlFactory);
                    offlineAudit.AddLog(new AuditLogEntry
                    {
                        CreatedAt = DateTime.Now,
                        ActorUsername = "admin",
                        ActorRole = "Admin",
                        ActionType = AuditActionType.DatabaseBackup,
                        Details = "Sao lưu định kỳ",
                        Severity = "Info"
                    });

                    using var dlg = new FormAuditLogDialog(offlineAudit)
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new Point(0, 0),
                        Opacity = 0
                    };
                    AssertNoEmojisRecursive(dlg);
                    dlg.ReloadLogs();
                    Assert.Single(dlg.CurrentLogs);
                    Assert.Equal(AuditActionType.DatabaseBackup, dlg.CurrentLogs[0].ActionType);
                }
                finally
                {
                    CurrentUserSession.Clear();
                }
            });
        }

        // =========================================================================
        // GÓI B2: SQL SERVER BACKUP / RESTORE & ADMIN CONTROL CENTER TABS
        // =========================================================================

        [Fact]
        public void GoiB2_DatabaseMaintenanceService_RbacAndPathValidation_AndLiveSqlBackupVerify()
        {
            var service = new DatabaseMaintenanceService();

            // 1. RBAC checks: Staff & Member blocked
            try
            {
                CurrentUserSession.SetSession(5, "staff01", "Staff", "Thu Ngân");
                Assert.False(service.BackupDatabase(@"C:\temp\test.bak", out string staffErr));
                Assert.Contains("Admin", staffErr);
                Assert.False(service.RestoreDatabase(@"C:\temp\test.bak", out string staffRestoreErr));
                Assert.Contains("Admin", staffRestoreErr);

                CurrentUserSession.SetSession(2, "gamer01", "Member", "Hội Viên");
                Assert.False(service.VerifyBackupFile(@"C:\temp\test.bak", out string memberErr));
                Assert.Contains("Admin", memberErr);

                // 2. Admin validation checks
                CurrentUserSession.SetSession(1, "admin", "Admin", "Chủ Quán");
                Assert.False(DatabaseMaintenanceService.ValidateBackupPath("", false, out _, out _));
                Assert.False(DatabaseMaintenanceService.ValidateBackupPath(@"C:\temp\not_a_bak.txt", false, out _, out string extErr));
                Assert.Contains(".bak", extErr);
                Assert.False(DatabaseMaintenanceService.ValidateBackupPath(@"C:\nonexistent_folder_99999\missing.bak", true, out _, out _));
                Assert.Throws<ArgumentException>(() => DatabaseMaintenanceService.QuoteDatabaseIdentifier("GamingCenterDB; DROP TABLE AppUser;"));
                Assert.Equal("[GamingCenterDB]", DatabaseMaintenanceService.QuoteDatabaseIdentifier("GamingCenterDB"));

                // 3. Real SQL Server Backup & RESTORE VERIFYONLY (temp .bak deleted in finally!)
                if (CanConnectLiveSql())
                {
                    string? backupDir = service.TryGetServerDefaultBackupDirectory();
                    Assert.False(string.IsNullOrWhiteSpace(backupDir));
                    string tempBak = Path.Combine(backupDir!, $"GamingCenterDB_AutoTest_{Guid.NewGuid():N}.bak");
                    try
                    {
                        bool backedUp = service.BackupDatabase(tempBak, out string bakMsg);
                        Assert.True(backedUp, bakMsg);
                        Assert.True(File.Exists(tempBak) || service.FileExistsOnSqlServer(tempBak),
                            $"Backup file was not visible on disk or SQL Server: {tempBak}");

                        bool verified = service.VerifyBackupFile(tempBak, out string verifyMsg);
                        Assert.True(verified, verifyMsg);
                    }
                    finally
                    {
                        try { if (File.Exists(tempBak)) File.Delete(tempBak); } catch { }
                    }
                }
            }
            finally
            {
                CurrentUserSession.Clear();
            }
        }

        [Fact]
        public void GoiB2_FormCenterSettingsDialog_RendersThreeAdminTabsWithoutEmojisOnSta()
        {
            RunOnSTA(() =>
            {
                try
                {
                    CurrentUserSession.SetSession(1, "admin", "Admin", "Chủ Quán");
                    var offlineAudit = new DBAuditLog(ThrowingSqlFactory);
                    using var dlg = new FormCenterSettingsDialog(offlineAudit, new DatabaseMaintenanceService());

                    AssertNoEmojisRecursive(dlg);

                    var tabs = dlg.Controls.Find("tabAdminCenter", true).OfType<TabControl>().FirstOrDefault();
                    Assert.NotNull(tabs);
                    Assert.Equal(3, tabs!.TabPages.Count);
                    Assert.Equal("tabBrandingPolicy", tabs.TabPages[0].Name);
                    Assert.Equal("tabAuditLog", tabs.TabPages[1].Name);
                    Assert.Equal("tabDatabaseBackup", tabs.TabPages[2].Name);

                    // Key controls on all 3 tabs
                    Assert.NotNull(dlg.Controls.Find("txtCenterName", true).FirstOrDefault());
                    Assert.NotNull(dlg.Controls.Find("dgvEmbeddedAuditLog", true).FirstOrDefault());
                    Assert.NotNull(dlg.Controls.Find("txtBackupPath", true).FirstOrDefault());
                    Assert.NotNull(dlg.Controls.Find("btnBackupDb", true).FirstOrDefault());
                    Assert.NotNull(dlg.Controls.Find("btnVerifyBak", true).FirstOrDefault());
                    Assert.NotNull(dlg.Controls.Find("btnRestoreDb", true).FirstOrDefault());

                    // Switching to Tab 2 triggers audit log reload cleanly
                    tabs.SelectedIndex = 1;
                    dlg.ReloadEmbeddedAuditLogs();
                }
                finally
                {
                    CurrentUserSession.Clear();
                }
            });
        }

        // =========================================================================
        // GÓI B3: COUNTER PASSWORD RESET (RBAC) & F&B ORDER APPROVAL QUEUE
        // =========================================================================

        [Fact]
        public void GoiB3_CounterPasswordReset_EnforcesRbacAndLogsCriticalAudit_LiveSqlAndOffline()
        {
            // 1. RBAC matrix
            Assert.True(DBUser.CanResetTargetPassword("Admin", "Admin", out _));
            Assert.True(DBUser.CanResetTargetPassword("Admin", "Staff", out _));
            Assert.True(DBUser.CanResetTargetPassword("Admin", "Member", out _));
            Assert.True(DBUser.CanResetTargetPassword("Staff", "Member", out _));
            Assert.True(DBUser.CanResetTargetPassword("Staff", "Staff", out _));

            Assert.False(DBUser.CanResetTargetPassword("Staff", "Admin", out string staffAdminErr));
            Assert.Contains("Admin", staffAdminErr);
            Assert.False(DBUser.CanResetTargetPassword("Member", "Member", out _));
            Assert.False(DBUser.CanResetTargetPassword("Guest", "Member", out _));
            Assert.False(DBUser.CanResetTargetPassword("", "Member", out _));

            // 2. Offline reset test
            DBAuditLog.ClearFallbackLogs();
            var offlineUserDal = new DBUser(ThrowingSqlFactory);
            var adminUser = offlineUserDal.GetAll().First(u => u.Role == "Admin");
            var memberUser = offlineUserDal.GetAll().First(u => u.Role == "Member");

            // Staff CANNOT reset Admin
            Assert.False(offlineUserDal.AdminResetPassword(adminUser.UserId, "NewPass123", "Staff", "staff01", 5, out string err));
            Assert.Contains("Admin", err);

            // Staff CAN reset Member -> verifies via PBKDF2 + emits Critical AuditLog (always restore seed password)
            try
            {
                Assert.True(offlineUserDal.AdminResetPassword(memberUser.UserId, "ResetAtCounter99", "Staff", "staff01", 5, out string okErr), okErr);
                Assert.True(offlineUserDal.TryAuthenticate(memberUser.Username, "ResetAtCounter99", out _, out _));
                Assert.Contains(DBAuditLog.GetFallbackSnapshot(), l => l.ActionType == AuditActionType.PasswordReset && l.Severity == "Critical" && l.ActorUsername == "staff01");
            }
            finally
            {
                offlineUserDal.AdminResetPassword(memberUser.UserId, "123456", "Admin", "admin", 1, out _);
            }

            // 3. Live SQL reset test with cleanup
            if (CanConnectLiveSql())
            {
                var liveUserDal = new DBUser();
                string suffix = Guid.NewGuid().ToString("N")[..8];
                string uniqueCccd = $"0798{Random.Shared.Next(10000000, 99999999)}";
                var tempUser = new AppUser
                {
                    Username = $"reset_{suffix}",
                    FullName = "Reset Live Test",
                    CitizenId = uniqueCccd,
                    Role = "Member",
                    MemberTier = "Standard",
                    Balance = 15000m
                };
                int createdId = 0;
                try
                {
                    Assert.True(liveUserDal.CreateMember(tempUser, "OldPass123", out string cErr), cErr);
                    createdId = tempUser.UserId;

                    Assert.True(liveUserDal.AdminResetPassword(createdId, "NewCounterPass456", "Admin", "admin", 1, out string rErr), rErr);
                    Assert.False(liveUserDal.TryAuthenticate(tempUser.Username, "OldPass123", out _, out _));
                    Assert.True(liveUserDal.TryAuthenticate(tempUser.Username, "NewCounterPass456", out _, out _));
                }
                finally
                {
                    if (createdId > 0)
                    {
                        using var conn = Database.GetConnection();
                        conn.Open();
                        using var cmd = new SqlCommand("DELETE FROM dbo.AppUser WHERE UserId = @Id", conn);
                        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = createdId;
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        [Fact]
        public void GoiB3_FnBOrderQueue_PendingToServedAndCancelledRestoresStock_OfflineAndSta()
        {
            DBAuditLog.ClearFallbackLogs();
            var offlineBilling = new DBBilling(ThrowingSqlFactory);
            var activeSession = offlineBilling.OpenStationSession(stationId: 3, userId: null, tariffType: "Hourly", startTime: null, minimumRequiredBalance: 0m);
            var menuItem = offlineBilling.GetAllServiceItems(activeOnly: true).First(i => i.StockQuantity >= 5);
            int initialStock = menuItem.StockQuantity;

            try
            {
                // Order #1 (will be Cancelled -> must restore stock and reduce session ServiceCost)
                Assert.True(offlineBilling.OrderServiceForSession(activeSession.SessionId, menuItem.ServiceId, 2, "Không đá"));
                // Order #2 (will be Served -> must stay billed and block cancellation)
                Assert.True(offlineBilling.OrderServiceForSession(activeSession.SessionId, menuItem.ServiceId, 1, "Ít đường"));

                int stockAfterOrders = offlineBilling.GetAllServiceItems().First(i => i.ServiceId == menuItem.ServiceId).StockQuantity;
                Assert.Equal(initialStock - 3, stockAfterOrders);

                var pendingBefore = offlineBilling.GetPendingServiceOrders()
                    .Where(p => p.SessionId == activeSession.SessionId)
                    .OrderBy(p => p.SessionServiceId)
                    .ToList();
                Assert.Equal(2, pendingBefore.Count);

                // Verify FormFnBOrderQueueDialog displays pending orders cleanly on STA
                RunOnSTA(() =>
                {
                    using var queueDlg = new FormFnBOrderQueueDialog(offlineBilling);
                    AssertNoEmojisRecursive(queueDlg);
                    Assert.True(queueDlg.CurrentOrders.Count >= 2);
                });

                // Cancel Order #1 (qty = 2) -> restores +2 stock, deducts 2 * UnitPrice from session ServiceCost
                var orderToCancel = pendingBefore[0];
                Assert.True(offlineBilling.UpdateSessionServiceStatus(orderToCancel.SessionServiceId, "Cancelled", out string cancelErr), cancelErr);

                int stockAfterCancel = offlineBilling.GetAllServiceItems().First(i => i.ServiceId == menuItem.ServiceId).StockQuantity;
                Assert.Equal(initialStock - 1, stockAfterCancel);

                var sessionAfterCancel = offlineBilling.GetActiveSession(3)!;
                Assert.Equal(menuItem.UnitPrice * 1, sessionAfterCancel.ServiceCost);

                // Double cancellation must be blocked!
                Assert.False(offlineBilling.UpdateSessionServiceStatus(orderToCancel.SessionServiceId, "Cancelled", out string doubleCancelErr));
                Assert.Contains("already cancelled", doubleCancelErr, StringComparison.OrdinalIgnoreCase);

                // Serve Order #2 -> removes from pending queue and blocks subsequent cancellation
                var orderToServe = pendingBefore[1];
                Assert.True(offlineBilling.UpdateSessionServiceStatus(orderToServe.SessionServiceId, "Served", out string serveErr), serveErr);
                Assert.False(offlineBilling.UpdateSessionServiceStatus(orderToServe.SessionServiceId, "Cancelled", out string cancelServedErr));
                Assert.Contains("already been served", cancelServedErr, StringComparison.OrdinalIgnoreCase);

                var pendingAfter = offlineBilling.GetPendingServiceOrders().Where(p => p.SessionId == activeSession.SessionId).ToList();
                Assert.Empty(pendingAfter);

                // Verify AuditLogs recorded both Served and Cancelled
                var logs = DBAuditLog.GetFallbackSnapshot();
                Assert.True(logs.Count(l => l.ActionType == AuditActionType.OrderStatusChanged) >= 2);
            }
            finally
            {
                try { offlineBilling.CloseStationSession(3, 10000m); } catch { }
            }
        }

        [Fact]
        public void GoiB3_FnBOrderQueue_LiveSql_CancelRestoresStockAndServeLocksOrder()
        {
            if (!CanConnectLiveSql())
                return;

            var liveBilling = new DBBilling();
            var liveStation = new DBStation();
            var available = liveStation.GetAll().FirstOrDefault(s => s.Status == "Available");
            var menuItem = liveBilling.GetAllServiceItems(activeOnly: true).FirstOrDefault(i => i.StockQuantity >= 5);
            if (available == null || menuItem == null)
                return;

            int originalStock = menuItem.StockQuantity;
            int sessionId = 0;
            try
            {
                var session = liveBilling.OpenStationSession(available.StationId, null, "Hourly", startTime: null, minimumRequiredBalance: 0m);
                sessionId = session.SessionId;

                Assert.True(liveBilling.OrderServiceForSession(sessionId, menuItem.ServiceId, 2, "Live Cancel Test"));
                Assert.True(liveBilling.OrderServiceForSession(sessionId, menuItem.ServiceId, 1, "Live Serve Test"));

                var pending = liveBilling.GetPendingServiceOrders()
                    .Where(p => p.SessionId == sessionId)
                    .OrderBy(p => p.SessionServiceId)
                    .ToList();
                Assert.Equal(2, pending.Count);
                Assert.Equal(available.StationName, pending[0].StationName);

                // Cancel first order -> stock restored +2, ServiceCost = 1 * UnitPrice
                Assert.True(liveBilling.UpdateSessionServiceStatus(pending[0].SessionServiceId, "Cancelled", out string cErr), cErr);
                int stockAfterCancel = liveBilling.GetAllServiceItems().First(i => i.ServiceId == menuItem.ServiceId).StockQuantity;
                Assert.Equal(originalStock - 1, stockAfterCancel);
                Assert.Equal(menuItem.UnitPrice, liveBilling.GetActiveSession(available.StationId)!.ServiceCost);

                // Serve second order -> cannot cancel afterward
                Assert.True(liveBilling.UpdateSessionServiceStatus(pending[1].SessionServiceId, "Served", out string sErr), sErr);
                Assert.False(liveBilling.UpdateSessionServiceStatus(pending[1].SessionServiceId, "Cancelled", out _));
            }
            finally
            {
                if (sessionId > 0)
                {
                    using var conn = Database.GetConnection();
                    conn.Open();
                    using (var cmd1 = new SqlCommand("DELETE FROM dbo.SessionService WHERE SessionId = @SId", conn))
                    {
                        cmd1.Parameters.Add("@SId", SqlDbType.Int).Value = sessionId;
                        cmd1.ExecuteNonQuery();
                    }
                    using (var cmd2 = new SqlCommand("DELETE FROM dbo.GamingSession WHERE SessionId = @SId", conn))
                    {
                        cmd2.Parameters.Add("@SId", SqlDbType.Int).Value = sessionId;
                        cmd2.ExecuteNonQuery();
                    }
                    using (var cmd3 = new SqlCommand("UPDATE dbo.ComputerStation SET Status = N'Available' WHERE StationId = @StId", conn))
                    {
                        cmd3.Parameters.Add("@StId", SqlDbType.Int).Value = available.StationId;
                        cmd3.ExecuteNonQuery();
                    }
                    using (var cmd4 = new SqlCommand("UPDATE dbo.ServiceItem SET StockQuantity = @Stock WHERE ServiceId = @SvcId", conn))
                    {
                        cmd4.Parameters.Add("@Stock", SqlDbType.Int).Value = originalStock;
                        cmd4.Parameters.Add("@SvcId", SqlDbType.Int).Value = menuItem.ServiceId;
                        cmd4.ExecuteNonQuery();
                    }
                }
            }
        }

        [Fact]
        public void GoiA1_CloseStationSession_LiveSql_AppliesDynamicHappyHoursAndCleansUp()
        {
            if (!CanConnectLiveSql())
                return;

            var originalProfile = CenterProfileService.Current;
            var liveBilling = new DBBilling();
            var liveStation = new DBStation();
            var available = liveStation.GetAll().FirstOrDefault(s => s.Status == "Available");
            if (available == null)
                return;

            int sessionId = 0;
            try
            {
                CenterProfileService.SetCurrentInMemory(new CenterProfile
                {
                    CenterName = originalProfile.CenterName,
                    HappyHourEnabled = true,
                    HappyHourStartHour = 23,
                    HappyHourEndHour = 11,
                    HappyHourDiscountPercent = 40m,
                    DefaultVatPercent = 8m
                });

                var session = liveBilling.OpenStationSession(available.StationId, null, "Hourly", startTime: null, minimumRequiredBalance: 0m);
                sessionId = session.SessionId;

                // Update StartTime to 00:00 and close at 02:00 (inside Happy Hours 23:00-11:00)
                var start = new DateTime(2026, 6, 3, 0, 0, 0);
                var end = new DateTime(2026, 6, 3, 2, 0, 0);
                using (var conn = Database.GetConnection())
                {
                    conn.Open();
                    using var cmd = new SqlCommand("UPDATE dbo.GamingSession SET StartTime = @Start WHERE SessionId = @Id", conn);
                    cmd.Parameters.Add("@Start", SqlDbType.DateTime).Value = start;
                    cmd.Parameters.Add("@Id", SqlDbType.Int).Value = sessionId;
                    cmd.ExecuteNonQuery();
                }

                var result = liveBilling.CloseStationSession(available.StationId, 10000m, endTime: end);
                Assert.True(result.IsHappyHourApplied);
                Assert.Equal(6000m, result.AppliedHourlyRate);
                Assert.Equal(12000m, result.PlayCost);
                Assert.Equal(available.StationName, result.StationName);
            }
            finally
            {
                CenterProfileService.SetCurrentInMemory(originalProfile);
                if (sessionId > 0)
                {
                    using var conn = Database.GetConnection();
                    conn.Open();
                    using (var cmd1 = new SqlCommand("DELETE FROM dbo.GamingSession WHERE SessionId = @SId", conn))
                    {
                        cmd1.Parameters.Add("@SId", SqlDbType.Int).Value = sessionId;
                        cmd1.ExecuteNonQuery();
                    }
                    using (var cmd2 = new SqlCommand("UPDATE dbo.ComputerStation SET Status = N'Available' WHERE StationId = @StId", conn))
                    {
                        cmd2.Parameters.Add("@StId", SqlDbType.Int).Value = available.StationId;
                        cmd2.ExecuteNonQuery();
                    }
                }
            }
        }

        // =========================================================================
        // SCHEMA & ADO.NET HYGIENE VERIFICATION
        // =========================================================================

        [Fact]
        public void Boost_SchemaScriptsAndNewDalFiles_FollowProjectStandards()
        {
            string root = FindRepoRoot();
            string[] scripts = { Path.Combine(root, "Database.sql"), Path.Combine(root, "Database_Empty.sql") };

            foreach (string scriptPath in scripts)
            {
                string sql = File.ReadAllText(scriptPath);
                Assert.Contains("SET QUOTED_IDENTIFIER ON", sql);
                Assert.Contains("dbo.ShiftHandoverLog", sql);
                Assert.Contains("dbo.AuditLog", sql);
                Assert.Contains("LoyaltyPoints", sql);
                Assert.Contains("OrderStatus", sql);
                Assert.Contains("ON DELETE SET NULL", sql);
            }

            string[] newDalFiles =
            {
                Path.Combine(root, "GamingCenterManagementSystem", "DAL", "DBAuditLog.cs"),
                Path.Combine(root, "GamingCenterManagementSystem", "DAL", "DBShiftHandover.cs"),
                Path.Combine(root, "GamingCenterManagementSystem", "DAL", "DatabaseMaintenanceService.cs")
            };

            foreach (string dalPath in newDalFiles)
            {
                string code = File.ReadAllText(dalPath);
                Assert.DoesNotContain("AddWithValue", code);
                Assert.DoesNotContain("reader[\"", code);
            }
        }
    }
}
