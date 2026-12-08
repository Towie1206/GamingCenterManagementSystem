using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;
using Xunit;

namespace GamingCenterManagementSystem.Tests
{
    [Collection("GamingCenterSequential")]
    public class ShiftHandoverAndIconTests
    {
        private static void RunOnStaThread(Action action)
        {
            Exception? threadException = null;
            Thread staThread = new(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    threadException = ex;
                }
            });

            staThread.SetApartmentState(ApartmentState.STA);
            staThread.Start();
            bool completed = staThread.Join(TimeSpan.FromSeconds(25));

            Assert.True(completed, "STA thread timed out.");
            Assert.Null(threadException);
        }

        [Fact]
        public void ComputeSummary_CalculatesSessionsRevenueWalletCashAndSeparatesPromoBonus()
        {
            var reportDate = new DateTime(2026, 12, 3, 15, 30, 0);
            var sessions = new List<GamingSession>
            {
                // Completed member session today
                new()
                {
                    SessionId = 1, StationId = 1, UserId = 2,
                    StartTime = reportDate.Date.AddHours(8),
                    EndTime = reportDate.Date.AddHours(10),
                    PlayCost = 20000m, ServiceCost = 15000m, TotalCost = 35000m,
                    Status = "Completed"
                },
                // Completed walk-in (cash) session today
                new()
                {
                    SessionId = 2, StationId = 2, UserId = null,
                    StartTime = reportDate.Date.AddHours(11),
                    EndTime = reportDate.Date.AddHours(13),
                    PlayCost = 30000m, ServiceCost = 25000m, TotalCost = 55000m,
                    Status = "Completed"
                },
                // Active session (not counted in completed revenue)
                new()
                {
                    SessionId = 3, StationId = 3, UserId = 3,
                    StartTime = reportDate.Date.AddHours(14),
                    EndTime = null,
                    PlayCost = 10000m, ServiceCost = 10000m, TotalCost = 20000m,
                    Status = "Active"
                },
                // Yesterday session (excluded)
                new()
                {
                    SessionId = 4, StationId = 4, UserId = null,
                    StartTime = reportDate.Date.AddDays(-1).AddHours(10),
                    EndTime = reportDate.Date.AddDays(-1).AddHours(12),
                    PlayCost = 99000m, ServiceCost = 0m, TotalCost = 99000m,
                    Status = "Completed"
                }
            };

            var stations = new List<ComputerStation>
            {
                new() { StationId = 1, StationName = "PC-01", Status = "Available" },
                new() { StationId = 2, StationName = "PC-02", Status = "InUse" },
                new() { StationId = 3, StationName = "PC-03", Status = "Maintenance" }
            };

            var transactions = new List<WalletTransaction>
            {
                // Cash top-up today
                new()
                {
                    TransactionId = 1, UserId = 2, TransactionType = "TopUp",
                    Amount = 200000m, PaymentMethod = "Tiền mặt tại quầy",
                    CreatedAt = reportDate.Date.AddHours(9)
                },
                // Promo bonus for the 200K top-up (must be separated, NOT in real cash)
                new()
                {
                    TransactionId = 2, UserId = 2, TransactionType = "TopUp",
                    Amount = 50000m, PaymentMethod = DepositPromotionEngine.BonusPaymentMethod,
                    CreatedAt = reportDate.Date.AddHours(9)
                },
                // Bank transfer / VietQR top-up today (real revenue, not physical cash drawer)
                new()
                {
                    TransactionId = 3, UserId = 3, TransactionType = "TopUp",
                    Amount = 100000m, PaymentMethod = "Chuyển khoản VietQR",
                    CreatedAt = reportDate.Date.AddHours(12)
                },
                // SessionPayment (not a TopUp)
                new()
                {
                    TransactionId = 4, UserId = 2, TransactionType = "SessionPayment",
                    Amount = 35000m, PaymentMethod = "Ví điện tử",
                    CreatedAt = reportDate.Date.AddHours(10)
                },
                // Yesterday TopUp (excluded)
                new()
                {
                    TransactionId = 5, UserId = 2, TransactionType = "TopUp",
                    Amount = 500000m, PaymentMethod = "Tiền mặt tại quầy",
                    CreatedAt = reportDate.Date.AddDays(-1).AddHours(10)
                }
            };

            var summary = FormShiftHandoverDialog.ComputeSummary(
                reportDate,
                "Ca Chiều 14:00-22:00",
                "Nguyễn Thu Ngân",
                "Trần Ca Sau",
                sessions,
                stations,
                transactions);

            Assert.Equal(2, summary.CompletedSessionCount);
            Assert.Equal(1, summary.ActiveSessionCount);
            Assert.Equal(3, summary.TotalStationsCount);
            Assert.Equal(1, summary.AvailableStationCount);
            Assert.Equal(1, summary.MaintenanceStationCount);
            Assert.Equal(50000m, summary.PlayRevenue);
            Assert.Equal(40000m, summary.ServiceRevenue);
            Assert.Equal(90000m, summary.TotalSessionRevenue);
            Assert.Equal(300000m, summary.WalletTopUpCashReceived);
            Assert.Equal(200000m, summary.WalletTopUpCashDrawer);
            Assert.Equal(100000m, summary.WalletTopUpTransfer);
            Assert.Equal(50000m, summary.WalletTopUpPromoBonus);
            Assert.Equal(55000m, summary.WalkInCashRevenue);
            Assert.Equal(255000m, summary.ExpectedCashInDrawer);
        }

        [Fact]
        public void CalculateVariance_ReturnsExactSurplusAndShortageWithExpectedColors()
        {
            var matched = FormShiftHandoverDialog.CalculateVariance(500000m, 500000m);
            Assert.Equal(0m, matched.Variance);
            Assert.Equal("Balanced", matched.StatusLabel);
            Assert.Equal(UiThemeHelper.StatusAvailable, matched.StatusColor);
            Assert.Contains("Balanced", matched.DisplayText);

            var surplus = FormShiftHandoverDialog.CalculateVariance(500000m, 540000m);
            Assert.Equal(40000m, surplus.Variance);
            Assert.Equal("Over", surplus.StatusLabel);
            Assert.Equal(UiThemeHelper.StatusInUse, surplus.StatusColor);
            Assert.Contains("Over", surplus.DisplayText);
            Assert.Contains("+40,000", surplus.DisplayText);

            var shortage = FormShiftHandoverDialog.CalculateVariance(500000m, 475000m);
            Assert.Equal(-25000m, shortage.Variance);
            Assert.Equal("Short", shortage.StatusLabel);
            Assert.Equal(UiThemeHelper.StatusMaintenance, shortage.StatusColor);
            Assert.Contains("Short", shortage.DisplayText);
            Assert.Contains("-25,000", shortage.DisplayText);
        }

        [Theory]
        [InlineData(6, "Morning Shift 06:00-14:00")]
        [InlineData(13, "Morning Shift 06:00-14:00")]
        [InlineData(14, "Afternoon Shift 14:00-22:00")]
        [InlineData(21, "Afternoon Shift 14:00-22:00")]
        [InlineData(22, "Night Shift 22:00-06:00")]
        [InlineData(2, "Night Shift 22:00-06:00")]
        public void DetectShiftName_MapsHourToCorrectShift(int hour, string expectedShift)
        {
            var ts = new DateTime(2026, 12, 3, hour, 15, 0);
            Assert.Equal(expectedShift, FormShiftHandoverDialog.DetectShiftName(ts));
        }

        [Fact]
        public void BuildHandoverReportText_ContainsMasterGameAddressCashierShiftVarianceAndNotes()
        {
            var summary = new ShiftHandoverSummary
            {
                ReportDate = new DateTime(2026, 12, 3, 21, 55, 0),
                ShiftName = "Ca Chiều 14:00-22:00",
                CashierName = "Lê Minh Thu Ngân",
                ReceiverName = "Phạm Văn Ca Đêm",
                CompletedSessionCount = 12,
                ActiveSessionCount = 4,
                TotalStationsCount = 24,
                AvailableStationCount = 19,
                MaintenanceStationCount = 1,
                PlayRevenue = 620000m,
                ServiceRevenue = 185000m,
                WalletTopUpCashReceived = 800000m,
                WalletTopUpCashDrawer = 600000m,
                WalletTopUpTransfer = 200000m,
                WalletTopUpPromoBonus = 150000m,
                WalkInCashRevenue = 120000m
            };

            string report = FormShiftHandoverDialog.BuildHandoverReportText(
                summary,
                actualCash: 700000m,
                notes: "PC-09 thay chuột mới; Sting Dâu còn 4 lon.");

            Assert.Contains(CenterProfileService.Current.ReceiptHeader, report);
            Assert.Contains("Ca Chiều 14:00-22:00", report);
            Assert.Contains("Lê Minh Thu Ngân", report);
            Assert.Contains("Phạm Văn Ca Đêm", report);
            Assert.Contains("Short (-20,000 VND)", report);
            Assert.Contains("PC-09 thay chuột mới; Sting Dâu còn 4 lon.", report);
            Assert.Contains("150,000 VND", report);
        }

        [Fact]
        public void FormShiftHandoverDialog_RendersOnSTA_AndReconcilesCashLive()
        {
            RunOnStaThread(() =>
            {
                CurrentUserSession.SetSession(5, "staff01", "Staff", "Nhân Viên Quầy");
                try
                {
                    var offlineBilling = new DBBilling(() => throw new TimeoutException("Offline"));
                    var dbStation = new DBStation();
                    var offlineUser = new DBUser(() => throw new TimeoutException("Offline"));

                    using var dlg = new FormShiftHandoverDialog(offlineBilling, dbStation, offlineUser)
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new Point(-2000, -2000)
                    };

                    dlg.Show();
                    Application.DoEvents();

                    Assert.NotNull(dlg.Icon);
                    Assert.Equal(UiThemeHelper.CanvasLight, dlg.BackColor);

                    var cboShift = Assert.IsType<ComboBox>(dlg.Controls.Find("cboCaLamViec", true).Single());
                    var txtCashier = Assert.IsType<TextBox>(dlg.Controls.Find("txtNhanVienBanGiao", true).Single());
                    var txtReceiver = Assert.IsType<TextBox>(dlg.Controls.Find("txtNhanVienNhanCa", true).Single());
                    var txtActual = Assert.IsType<TextBox>(dlg.Controls.Find("txtTienMatThucDem", true).Single());
                    var lblVariance = Assert.IsType<Label>(dlg.Controls.Find("lblChenhLechKet", true).Single());
                    var txtNotes = Assert.IsType<TextBox>(dlg.Controls.Find("txtGhiChuBanGiao", true).Single());

                    Assert.Equal(3, cboShift.Items.Count);
                    Assert.Contains("Nhân Viên Quầy", txtCashier.Text);

                    txtReceiver.Text = "Nguyễn Ca Đêm";
                    txtNotes.Text = "Bàn giao đủ chìa khóa tủ lạnh.";
                    decimal expected = dlg.CurrentSummary.ExpectedCashInDrawer;
                    txtActual.Text = (expected + 30000m).ToString("0");
                    Application.DoEvents();

                    Assert.Contains("Over", lblVariance.Text);
                    Assert.Equal(UiThemeHelper.StatusInUse, lblVariance.ForeColor);

                    string report = dlg.GetGeneratedReportText();
                    Assert.Contains(CenterProfileService.Current.ReceiptHeader, report);
                    Assert.Contains("Nguyễn Ca Đêm", report);
                    Assert.Contains("Bàn giao đủ chìa khóa tủ lạnh.", report);

                    dlg.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                }
            });
        }

        [Fact]
        public void AppIconFactory_And_MasterGameIcoAsset_LoadCleanly()
        {
            Icon appIcon = AppIconFactory.GetAppIcon();
            Assert.NotNull(appIcon);
            Assert.True(appIcon.Width > 0 && appIcon.Height > 0);

            using Icon fallbackIcon = AppIconFactory.CreateFallbackIcon(32);
            Assert.NotNull(fallbackIcon);
            Assert.Equal(32, fallbackIcon.Width);
            Assert.Equal(32, fallbackIcon.Height);

            string outputIcoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "mastergame.ico");
            string repoIcoPath = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..",
                "GamingCenterManagementSystem", "Assets", "mastergame.ico"));

            string resolvedIcoPath = File.Exists(outputIcoPath) ? outputIcoPath : repoIcoPath;
            Assert.True(File.Exists(resolvedIcoPath), $"Expected mastergame.ico at {outputIcoPath} or {repoIcoPath}");

            using var loadedIco = new Icon(resolvedIcoPath);
            Assert.True(loadedIco.Width > 0 && loadedIco.Height > 0);

            RunOnStaThread(() =>
            {
                using var testForm = new Form();
                UiThemeHelper.ApplyAppIcon(testForm);
                Assert.NotNull(testForm.Icon);
            });
        }

        [Fact]
        public void Form1_BtnBanGiaoCa_RespectsRolePermissionsAndHasNoOverlapAtDefaultAndMinimumSize()
        {
            RunOnStaThread(() =>
            {
                try
                {
                    var dbStation = new DBStation();
                    var offlineUser = new DBUser(() => throw new TimeoutException("Offline"));
                    var offlineBilling = new DBBilling(() => throw new TimeoutException("Offline"));

                    CurrentUserSession.SetSession(1, "admin", "Admin", "Quản Lý Cyber");

                    using var form1 = new Form1(dbStation, offlineUser, offlineBilling)
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new Point(-2000, -2000)
                    };

                    form1.Show();
                    Application.DoEvents();

                    Assert.NotNull(form1.Icon);
                    Assert.Contains("CyberPOS", form1.Text);
                    Assert.NotNull(form1.btnBanGiaoCa);
                    Assert.Equal("Shift Handover", form1.btnBanGiaoCa.Text);

                    var btnGoiMon = form1.GetBtnGoiMon();
                    Assert.Equal(Color.FromArgb(230, 126, 34), btnGoiMon.BackColor);
                    Assert.Contains("ORDER F&B", btnGoiMon.Text.ToUpperInvariant());

                    var btnClientMode = typeof(Form1).GetField("btnClientMode", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(form1) as Button;
                    var btnLamMoiSoDo = typeof(Form1).GetField("btnLamMoiSoDo", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(form1) as Button;
                    Assert.NotNull(btnClientMode);
                    Assert.NotNull(btnLamMoiSoDo);
                    Assert.Contains("Client Station", btnClientMode!.Text);

                    // Admin: visible & enabled
                    Assert.True(form1.btnBanGiaoCa.Visible);
                    Assert.True(form1.btnBanGiaoCa.Enabled);
                    Assert.True(form1.btnAiAdvisor.Visible);
                    Assert.True(form1.btnAiAdvisor.Enabled);

                    void AssertNavHasNoOverlap()
                    {
                        Assert.True(form1.btnChatHub.Right < form1.btnAiAdvisor.Left,
                            $"btnChatHub.Right ({form1.btnChatHub.Right}) >= btnAiAdvisor.Left ({form1.btnAiAdvisor.Left})");
                        Assert.True(form1.btnAiAdvisor.Right < form1.btnBanGiaoCa.Left,
                            $"btnAiAdvisor.Right ({form1.btnAiAdvisor.Right}) >= btnBanGiaoCa.Left ({form1.btnBanGiaoCa.Left})");
                        Assert.True(form1.btnBanGiaoCa.Right < btnLamMoiSoDo!.Left,
                            $"btnBanGiaoCa.Right ({form1.btnBanGiaoCa.Right}) >= btnLamMoiSoDo.Left ({btnLamMoiSoDo.Left})");
                        Assert.True(btnLamMoiSoDo.Right <= form1.ClientSize.Width,
                            $"btnLamMoiSoDo.Right ({btnLamMoiSoDo.Right}) > ClientSize.Width ({form1.ClientSize.Width})");
                    }

                    // Default size (1340x820)
                    AssertNavHasNoOverlap();

                    // Minimum size (1180x760)
                    form1.Size = form1.MinimumSize;
                    Application.DoEvents();
                    AssertNavHasNoOverlap();

                    // Staff: visible & enabled
                    CurrentUserSession.SetSession(5, "staff01", "Staff", "Nhân Viên Quầy");
                    form1.ApplyRolePermissions();
                    Assert.True(form1.btnBanGiaoCa.Visible);
                    Assert.True(form1.btnBanGiaoCa.Enabled);
                    Assert.True(form1.btnAiAdvisor.Visible);
                    Assert.True(form1.btnAiAdvisor.Enabled);

                    // Member: hidden & disabled
                    CurrentUserSession.SetSession(2, "gamer01", "Member", "Nguyễn Văn A", 50000m);
                    form1.ApplyRolePermissions();
                    Assert.False(form1.btnBanGiaoCa.Visible);
                    Assert.False(form1.btnBanGiaoCa.Enabled);
                    Assert.False(form1.btnAiAdvisor.Visible);
                    Assert.False(form1.btnAiAdvisor.Enabled);

                    form1.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                }
            });
        }
    }
}
