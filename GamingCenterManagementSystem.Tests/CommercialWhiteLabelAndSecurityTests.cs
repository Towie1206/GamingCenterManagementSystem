using System;
using System.Collections.Generic;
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
    public class CommercialWhiteLabelAndSecurityTests
    {
        [Fact]
        public void CenterProfileService_SwitchCafeBranding_PropagatesDynamicallyAcrossAllOutputs()
        {
            var original = CenterProfileService.Current;
            try
            {
                var customProfile = new CenterProfile
                {
                    CenterName = "Vikings Esports Arena",
                    BranchName = "Chi nhánh Quận 1",
                    Address = "123 Lê Lợi, TP.HCM",
                    Hotline = "0909 123 456",
                    BankBin = "970407",
                    BankName = "Techcombank",
                    BankAccountNumber = "1903888999",
                    BankAccountName = "VIKINGS ESPORTS ARENA",
                    ZaloGroupUrl = "https://zalo.me/vikings-esports",
                    FanpageUrl = "https://fb.com/vikings-esports",
                    DefaultVatPercent = 10m,
                    HappyHourEnabled = true,
                    HappyHourStartHour = 22,
                    HappyHourEndHour = 8,
                    HappyHourDiscountPercent = 30m
                };

                CenterProfileService.SetCurrentInMemory(customProfile);

                // 1. VietQR uses new owner's Techcombank BIN & Account
                string qrPayload = VietQrHelper.GenerateWalletTopUpPayload("VIP-01", "gamer01", 100000m);
                Assert.Contains("970407", qrPayload);
                Assert.Contains("1903888999", qrPayload);

                // 2. Deposit receipt uses new cafe name & branch
                string depositText = FormDepositReceiptDialog.BuildReceiptText(
                    "gamer01", "Nguyễn Văn A", "Chuyển khoản VietQR",
                    500000m, 100000m, 20m, 650000m, "#1", new DateTime(2026, 12, 6, 15, 0, 0));
                Assert.Contains("VIKINGS ESPORTS ARENA", depositText);
                Assert.Contains("CHI NHÁNH QUẬN 1", depositText);

                // 3. Shift handover report uses new cafe & address
                var summary = new ShiftHandoverSummary
                {
                    ShiftName = "Ca Tối",
                    CashierName = "Thu ngân A",
                    ReceiverName = "Thu ngân B",
                    ReportDate = new DateTime(2026, 12, 6, 22, 0, 0)
                };
                string handover = FormShiftHandoverDialog.BuildHandoverReportText(summary, 0m);
                Assert.Contains("VIKINGS ESPORTS ARENA — CHI NHÁNH QUẬN 1", handover);
                Assert.Contains("123 LÊ LỢI, TP.HCM", handover);

                // 4. Tournament prize report & MVP leaderboard use new venue
                var offlineTourney = new DBTournament(() => throw new IOException("Offline"));
                string prizeReport = offlineTourney.GeneratePrizeReport(1, 5000000m);
                Assert.Contains("VIKINGS ESPORTS ARENA", prizeReport);
                Assert.Contains("CHI NHÁNH QUẬN 1", prizeReport);
                Assert.Equal("Vikings Esports Arena — Chi nhánh Quận 1 (123 Lê Lợi, TP.HCM)", TournamentLeaderboardService.DefaultVenue);

                // 5. Community QR uses new cafe links
                Assert.Equal("https://zalo.me/vikings-esports", FormCommunityQrDialog.ZaloGroupUrl);
                Assert.Equal("https://fb.com/vikings-esports", FormCommunityQrDialog.FanpageUrl);

                // 6. AI Advisor prompt dynamically adapts to new cafe and zones
                var snapshot = new CyberCenterSnapshot
                {
                    CapturedAt = DateTime.Now,
                    TotalStations = 20,
                    InUseStations = 10,
                    AvailableStations = 10,
                    ZoneSummaries = new List<ZoneOccupancySummary>
                    {
                        new() { ZoneName = "Khu Streaming Pro", BasePricePerHour = 25000m, AppliedPricePerHour = 17500m, Total = 20, InUse = 10, Available = 10 }
                    }
                };
                string aiPrompt = CyberAiAdvisorService.BuildSystemInstruction(snapshot);
                Assert.Contains("VIKINGS ESPORTS ARENA", aiPrompt);
                Assert.Contains("Khu Streaming Pro", aiPrompt);
                Assert.DoesNotContain("Standard (10K/h)", aiPrompt);
            }
            finally
            {
                CenterProfileService.SetCurrentInMemory(original);
            }
        }

        [Fact]
        public void CenterProfileService_SaveAndLoadJson_ValidatesAndPersists()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), $"gcms_profile_{Guid.NewGuid():N}.json");
            try
            {
                var invalid = new CenterProfile { CenterName = "   " };
                Assert.False(CenterProfileService.Validate(invalid, out string err1));
                Assert.False(string.IsNullOrWhiteSpace(err1));

                var invalidBin = new CenterProfile { CenterName = "Spartacus", BankBin = "ABC" };
                Assert.False(CenterProfileService.Validate(invalidBin, out string err2));
                Assert.Contains("BIN", err2, StringComparison.OrdinalIgnoreCase);

                var valid = new CenterProfile
                {
                    CenterName = "Spartacus Cyber",
                    BranchName = "Cơ sở Mỹ Đình",
                    Address = "Hà Nội",
                    BankBin = "970436",
                    BankName = "Vietcombank",
                    BankAccountNumber = "001100999888",
                    BankAccountName = "SPARTACUS CYBER",
                    DefaultVatPercent = 10m
                };

                bool saved = CenterProfileService.Save(
                    valid,
                    out _,
                    connectionFactory: () => throw new IOException("Offline"),
                    customJsonPath: tempFile);
                Assert.True(saved);

                var loaded = CenterProfileService.Load(
                    connectionFactory: () => throw new IOException("Offline"),
                    customJsonPath: tempFile,
                    forceReload: true);
                Assert.Equal("Spartacus Cyber", loaded.CenterName);
                Assert.Equal("970436", loaded.BankBin);
                Assert.Equal("001100999888", loaded.BankAccountNumber);
                Assert.Equal(10m, loaded.DefaultVatPercent);
            }
            finally
            {
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
        }

        [Fact]
        public void FormCenterSettingsDialog_And_Form1Branding_WorkOnStaAndEnforceAdminRbac()
        {
            var original = CenterProfileService.Current;
            RunOnSTA(() =>
            {
                try
                {
                    CurrentUserSession.SetSession(5, "staff01", "Staff", "Thu Ngân");
                    using (var staffDlg = new FormCenterSettingsDialog())
                    {
                        Assert.False(staffDlg.TrySaveFromUi(out string staffErr));
                        Assert.Contains("Admin", staffErr);
                    }

                    CurrentUserSession.SetSession(1, "admin", "Admin", "Chủ Quán");
                    using var form1 = new Form1(
                        new DBStation(),
                        new DBUser(() => throw new IOException("Offline")),
                        new DBBilling(() => throw new IOException("Offline")))
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new System.Drawing.Point(-2000, -2000)
                    };
                    form1.Show();
                    Application.DoEvents();

                    Assert.True(form1.btnCenterSettings.Enabled);
                    Assert.Contains(CenterProfileService.Current.DisplayCenterName, form1.Text);

                    // Staff cannot access CenterSettings button
                    CurrentUserSession.SetSession(5, "staff01", "Staff", "Thu Ngân");
                    form1.ApplyRolePermissions();
                    Assert.False(form1.btnCenterSettings.Enabled);

                    // Member cannot open ChatHub programmatically
                    CurrentUserSession.SetSession(2, "gamer01", "Member", "Hội viên");
                    form1.SetPromptHandler((_, _, _, _) => DialogResult.OK);
                    Assert.Null(form1.OpenChatHub(1));

                    form1.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                    CenterProfileService.SetCurrentInMemory(original);
                }
            });
        }

        [Fact]
        public void FormAccountRecoveryDialog_BlocksAdminAndStaffSelfRecovery_AndMasksMemberPii()
        {
            RunOnSTA(() =>
            {
                var offlineUserDb = new DBUser(() => throw new IOException("Offline"));
                using var dlg = new FormAccountRecoveryDialog(offlineUserDb);

                // Admin and Staff must be blocked from unauthenticated recovery
                Assert.Null(dlg.LookupUser("admin"));
                Assert.Null(dlg.LookupUser("staff01"));
                Assert.False(dlg.TryResetPassword("admin", "123456", "NewPass123", out string adminErr));
                Assert.False(string.IsNullOrWhiteSpace(adminErr));

                // Member lookup succeeds and masks sensitive Phone / CitizenId
                var foundMember = dlg.LookupUser("gamer01");
                Assert.NotNull(foundMember);
                Assert.Equal("Member", foundMember!.Role);

                var txtPhone = typeof(FormAccountRecoveryDialog).GetField("txtFoundPhone", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(dlg) as TextBox;
                var txtCccd = typeof(FormAccountRecoveryDialog).GetField("txtFoundCccd", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(dlg) as TextBox;
                Assert.NotNull(txtPhone);
                Assert.NotNull(txtCccd);
                Assert.Contains("***", txtPhone!.Text);
                Assert.Contains("***", txtCccd!.Text);
                Assert.DoesNotContain("0981000002", txtPhone.Text);
                Assert.DoesNotContain("001099000002", txtCccd.Text);
            });
        }

        [Fact]
        public void DBUser_VerifyPassword_RejectsHardcodedDevBackdoorPasswords()
        {
            string hashed123456 = DBUser.HashPassword("123456");
            Assert.True(DBUser.VerifyPassword("123456", hashed123456));
            Assert.False(DBUser.VerifyPassword("admin123", hashed123456));
            Assert.False(DBUser.VerifyPassword("admin", hashed123456));
        }

        [Fact]
        public void SqlScriptsAndCodebase_MeetSecuritySchemaAndAdoNetStandards()
        {
            string repoRoot = FindRepoRoot();

            // 1. No duplicate .slnx causing MSBuild MSB1011
            Assert.True(File.Exists(Path.Combine(repoRoot, "GamingCenterManagementSystem.sln")));
            Assert.False(File.Exists(Path.Combine(repoRoot, "GamingCenterManagementSystem.slnx")));

            // 2. Both SQL scripts define all 15 tables, have FKs for tables 11-14, and contain ZERO plaintext '123456' password inserts
            foreach (string scriptName in new[] { "Database.sql", "Database_Empty.sql" })
            {
                string sql = File.ReadAllText(Path.Combine(repoRoot, scriptName));

                Assert.DoesNotContain("('admin', '123456'", sql);
                Assert.DoesNotContain("('gamer01', '123456'", sql);
                Assert.DoesNotContain("('staff01', '123456'", sql);
                Assert.Contains("PBKDF2$100000$", sql);
                Assert.Contains("CenterSettings", sql);
                Assert.Contains("FK_StaffCallLog_Station", sql);
                Assert.Contains("FK_StationMaintenance_Station", sql);
                Assert.Contains("FK_TournamentMvp_Tournament", sql);
                Assert.Contains("FK_TournamentReg_Tournament", sql);
                Assert.Contains("FK_TournamentReg_User", sql);
            }

            // 3. DBTournament.cs uses zero AddWithValue and zero string reader indexers
            string dbTournamentCode = File.ReadAllText(
                Path.Combine(repoRoot, "GamingCenterManagementSystem", "DAL", "DBTournament.cs"));
            Assert.DoesNotContain("AddWithValue", dbTournamentCode);
            Assert.DoesNotContain("reader[\"", dbTournamentCode);
        }

        private static string FindRepoRoot()
        {
            DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "GamingCenterManagementSystem.sln")))
                    return dir.FullName;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("Could not locate GamingCenterManagementSystem.sln");
        }

        private static void RunOnSTA(Action action)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (failure != null)
                throw failure;
        }
    }
}
