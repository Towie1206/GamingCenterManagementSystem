using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;
using Xunit;

namespace GamingCenterManagementSystem.Tests
{
    [Collection("GamingCenterSequential")]
    public class TournamentCommunityRegistrationTests
    {
        private static void RunOnSta(Action action)
        {
            Exception? threadEx = null;
            var t = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { threadEx = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            Assert.True(t.Join(TimeSpan.FromSeconds(20)), "STA thread timed out.");
            Assert.Null(threadEx);
        }

        [Fact]
        public void DBTournament_RegisterCancelApproveAndAutoPairRound1_WorksEndToEnd()
        {
            var offlineDb = new DBTournament(() => throw new IOException("Offline tournament registration test"));
            int tid = offlineDb.CreateTournament($"Community Valorant {Guid.NewGuid():N}", "Valorant", 8_000_000m, DateTime.Today.AddDays(1));

            try
            {
                var r1 = offlineDb.RegisterForTournament(tid, 10, "player_a", "Nguyễn A", "Alpha Squad", "0981111111", "Đủ 5 người");
                var r2 = offlineDb.RegisterForTournament(tid, 11, "player_b", "Trần B", "Beta Squad", "0982222222", "Team 5v5");
                var r3 = offlineDb.RegisterForTournament(tid, 12, "player_c", "Lê C", "Gamma Squad", "0983333333", "Team 5v5");

                Assert.True(r1.RegistrationId > 0);
                Assert.Equal("Registered", r1.Status);

                // Duplicate username or team name must be rejected
                Assert.Throws<InvalidOperationException>(() =>
                    offlineDb.RegisterForTournament(tid, 10, "player_a", "Nguyễn A", "Another Team"));
                Assert.Throws<InvalidOperationException>(() =>
                    offlineDb.RegisterForTournament(tid, 13, "player_d", "Phạm D", "alpha squad"));

                // Approve two teams and cancel third
                Assert.True(offlineDb.UpdateRegistrationStatus(r1.RegistrationId, "Approved"));
                Assert.True(offlineDb.UpdateRegistrationStatus(r2.RegistrationId, "Approved"));
                Assert.True(offlineDb.CancelRegistrationByMember(r3.RegistrationId, "player_c"));

                var regs = offlineDb.GetRegistrationsByTournament(tid);
                Assert.Equal(3, regs.Count);
                Assert.Equal(2, regs.Count(r => r.Status == "Approved"));
                Assert.Equal(1, regs.Count(r => r.Status == "Cancelled"));

                // Re-registering after cancel should succeed
                var r3Retry = offlineDb.RegisterForTournament(tid, 12, "player_c", "Lê C", "Gamma Reborn");
                Assert.True(offlineDb.UpdateRegistrationStatus(r3Retry.RegistrationId, "Approved"));

                // Auto pair 3 teams -> 1 regular match + 1 BYE match
                var matches = offlineDb.CreateRound1MatchesFromRegistrations(tid);
                Assert.Equal(2, matches.Count);
                Assert.Contains(matches, m => m.Team2Name.Contains("BYE", StringComparison.OrdinalIgnoreCase) && m.Status == "Finished");

                // Second call should reject since Round 1 already exists
                Assert.Throws<InvalidOperationException>(() => offlineDb.CreateRound1MatchesFromRegistrations(tid));
            }
            finally
            {
                offlineDb.Delete(tid);
            }
        }

        [Fact]
        public void FormClientDashboard_ShowsLivePromoPopupAndAllowsRegistration_OnSta()
        {
            TournamentCommunityHub.ClearLatestPromotion();
            RunOnSta(() =>
            {
                CurrentUserSession.SetUser(new AppUser
                {
                    UserId = 99,
                    Username = "promo_gamer",
                    FullName = "Hội viên Demo",
                    Role = "Member",
                    Balance = 200_000m
                });

                try
                {
                    using var dashboard = new FormClientDashboard(new DBStation(), new DBBilling(), new DBUser(), stationId: 5)
                    {
                        ShowInTaskbar = false,
                        WindowState = FormWindowState.Minimized
                    };
                    dashboard.SetPromptHandler((_, _, _, _) => DialogResult.No);
                    dashboard.Show();
                    Application.DoEvents();

                    var promoTourney = new Tournament
                    {
                        TournamentId = 1,
                        Title = "Master Game Valorant Weekend Cup",
                        GameTitle = "Valorant",
                        FormatType = "SingleElimination",
                        PrizePool = 10_000_000m,
                        Status = "Upcoming",
                        StartDate = DateTime.Today.AddDays(2)
                    };

                    TournamentCommunityHub.BroadcastPromotion(promoTourney, "Đăng ký ngay hôm nay nhận ưu đãi giờ chơi!");
                    Application.DoEvents();

                    Assert.True(dashboard.IsTournamentPromoPopupVisible);
                    Assert.Contains("Master Game Valorant Weekend Cup", dashboard.TournamentPromoHeadline);
                    Assert.Contains("Valorant", dashboard.TournamentPromoHeadline);

                    dashboard.DismissTournamentPromoPopup();
                    Assert.False(dashboard.IsTournamentPromoPopupVisible);

                    dashboard.SwitchToTournamentsTab();
                    Application.DoEvents();
                    Assert.NotNull(dashboard.Controls.Find("tabTournaments", true).FirstOrDefault());
                    Assert.NotNull(dashboard.Controls.Find("txtRegTeamName", true).FirstOrDefault());

                    dashboard.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                    TournamentCommunityHub.ClearLatestPromotion();
                }
            });
        }

        [Fact]
        public void FormTournament_And_RegistrationsDialog_ExposePromoAndRegistrationControlsOnSta()
        {
            RunOnSta(() =>
            {
                using var formTournament = new FormTournament
                {
                    ShowInTaskbar = false,
                    WindowState = FormWindowState.Minimized
                };
                formTournament.Show();
                Application.DoEvents();

                Assert.NotNull(formTournament.Controls.Find("btnDanhSachDangKy", true).FirstOrDefault());
                Assert.NotNull(formTournament.Controls.Find("btnQuangBaGiai", true).FirstOrDefault());

                var offlineDb = new DBTournament(() => throw new IOException("Offline reg dialog test"));
                var sampleTourney = new Tournament
                {
                    TournamentId = 1,
                    Title = "Master Game LoL Open",
                    GameTitle = "League of Legends",
                    FormatType = "SingleElimination",
                    PrizePool = 5_000_000m,
                    Status = "Upcoming",
                    StartDate = DateTime.Today.AddDays(3)
                };

                using var dlg = new FormTournamentRegistrationsDialog(offlineDb, sampleTourney)
                {
                    ShowInTaskbar = false,
                    WindowState = FormWindowState.Minimized
                };
                dlg.Show();
                Application.DoEvents();

                Assert.Equal(UiThemeHelper.CanvasLight, dlg.BackColor);
                Assert.NotNull(dlg.Controls.Find("btnBroadcastPromo", true).FirstOrDefault());
                Assert.NotNull(dlg.Controls.Find("btnCreateRound1FromRegs", true).FirstOrDefault());

                dlg.Close();
                formTournament.Close();
            });
        }
    }
}
