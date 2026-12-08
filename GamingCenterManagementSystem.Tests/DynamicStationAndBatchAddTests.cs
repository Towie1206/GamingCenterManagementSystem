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
    public class DynamicStationAndBatchAddTests
    {
        [Fact]
        public void BuildStationBatchPlan_GeneratesSequentialNamesAndIps()
        {
            var plan = FormBatchAddStationsDialog.BuildStationBatchPlan(
                prefix: "VIP-",
                startNumber: 1,
                endNumber: 5,
                padDigits: 2,
                zoneId: 2,
                ipSubnetPrefix: "192.168.10.",
                startLastOctet: 51,
                status: "Available");

            Assert.Equal(5, plan.Count);
            Assert.Equal("VIP-01", plan[0].StationName);
            Assert.Equal("192.168.10.51", plan[0].IpAddress);
            Assert.Equal(2, plan[0].ZoneId);
            Assert.Equal("Available", plan[0].Status);

            Assert.Equal("VIP-05", plan[4].StationName);
            Assert.Equal("192.168.10.55", plan[4].IpAddress);
        }

        [Fact]
        public void BuildStationBatchPlan_SupportsThreeDigitAndUnpaddedFormats()
        {
            var padded3 = FormBatchAddStationsDialog.BuildStationBatchPlan("PRO-", 1, 2, 3, 1, "10.0.0", 10);
            Assert.Equal("PRO-001", padded3[0].StationName);
            Assert.Equal("PRO-002", padded3[1].StationName);

            var unpadded = FormBatchAddStationsDialog.BuildStationBatchPlan("M", 9, 10, 0, 1, "10.0.0", 10, "Maintenance");
            Assert.Equal("M9", unpadded[0].StationName);
            Assert.Equal("M10", unpadded[1].StationName);
            Assert.Equal("Maintenance", unpadded[0].Status);
        }

        [Theory]
        [InlineData("", 1, 5, 1, "192.168.1", 100)]
        [InlineData("PC-", 5, 1, 1, "192.168.1", 100)]
        [InlineData("PC-", 1, 101, 1, "192.168.1", 10)]
        [InlineData("PC-", 1, 5, 0, "192.168.1", 100)]
        [InlineData("PC-", 1, 5, 1, "192.168.999", 100)]
        [InlineData("PC-", 1, 10, 1, "192.168.1", 250)]
        public void BuildStationBatchPlan_InvalidInputs_ThrowsArgumentException(
            string prefix, int start, int end, int zoneId, string subnet, int startOctet)
        {
            Assert.Throws<ArgumentException>(() =>
                FormBatchAddStationsDialog.BuildStationBatchPlan(prefix, start, end, 2, zoneId, subnet, startOctet));
        }

        [Fact]
        public void ExecuteBatchInsert_AddsNewStationsAndSkipsDuplicates_ThenCleansUp()
        {
            var db = new DBStation();
            var zones = db.GetAllZones();
            Assert.NotEmpty(zones);
            int targetZoneId = zones[0].ZoneId;

            string uniquePrefix = $"UTB{DateTime.Now:HHmmss}-";
            var plan = FormBatchAddStationsDialog.BuildStationBatchPlan(
                uniquePrefix, 1, 3, 2, targetZoneId, "10.99.88", 10);

            try
            {
                var firstRun = FormBatchAddStationsDialog.ExecuteBatchInsert(db, plan);
                Assert.Equal(3, firstRun.CreatedCount);
                Assert.Empty(firstRun.SkippedNames);

                // Second run with the same plan must skip all 3 duplicates safely
                var secondRun = FormBatchAddStationsDialog.ExecuteBatchInsert(db, plan);
                Assert.Equal(0, secondRun.CreatedCount);
                Assert.Equal(3, secondRun.SkippedNames.Count);
            }
            finally
            {
                var created = db.GetAll()
                    .Where(s => s.StationName.StartsWith(uniquePrefix, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (var st in created)
                {
                    db.Delete(st.StationId);
                }
            }
        }

        [Fact]
        public void FormBatchAddStationsDialog_InitializesWithLivePreviewOnSTA()
        {
            RunOnSTA(() =>
            {
                var db = new DBStation();
                var zones = new List<StationZone>
                {
                    new() { ZoneId = 1, ZoneName = "Khu VIP Custom", BasePricePerHour = 18000m }
                };
                var existing = new List<ComputerStation>();

                using var dlg = new FormBatchAddStationsDialog(db, zones, existing);
                dlg.Show();
                Application.DoEvents();

                Assert.Equal(UiThemeHelper.CanvasLight, dlg.BackColor);
                var preview = FindControlByName<TextBox>(dlg, "txtBatchPreview");
                var confirm = FindControlByName<Button>(dlg, "btnBatchConfirm");
                Assert.NotNull(preview);
                Assert.NotNull(confirm);
                Assert.True(confirm!.Enabled);
                Assert.Contains("Khu VIP Custom", preview!.Text);
                Assert.Contains("PC-01", preview.Text);

                dlg.Close();
            });
        }

        [Fact]
        public void FormStation_ContainsBatchAddButtonWithoutOverlapOnSTA()
        {
            RunOnSTA(() =>
            {
                using var form = new FormStation();
                form.Show();
                Application.DoEvents();

                var btnBatch = FindControlByName<Button>(form, "btnThemHangLoat");
                var btnRefresh = FindControlByName<Button>(form, "btnLamMoi");
                var grp = FindControlByName<GroupBox>(form, "grpThongTinMay");

                Assert.NotNull(btnBatch);
                Assert.NotNull(btnRefresh);
                Assert.NotNull(grp);
                Assert.False(btnBatch!.Bounds.IntersectsWith(btnRefresh!.Bounds));
                Assert.True(grp!.ClientRectangle.Contains(btnBatch.Bounds));

                form.Close();
            });
        }

        [Fact]
        public void FormStationRemoteControl_BroadcastCheckboxReflectsActualStationCountOnSTA()
        {
            RunOnSTA(() =>
            {
                var stations = Enumerable.Range(1, 7)
                    .Select(i => new ComputerStation { StationId = i, StationName = $"VIP-{i:D2}", Status = "Available", ZoneId = 1 })
                    .ToList();
                var zones = new List<StationZone>
                {
                    new() { ZoneId = 1, ZoneName = "Khu Custom", BasePricePerHour = 12000m }
                };

                using var dlg = new FormStationRemoteControl(stations[0], stations, zones, new DBBilling(), new DBStation());
                dlg.Show();
                Application.DoEvents();

                var chkBroadcast = FindControlByName<CheckBox>(dlg, "chkBroadcast");
                Assert.NotNull(chkBroadcast);
                Assert.Contains("7 stations", chkBroadcast!.Text);
                Assert.DoesNotContain("30 stations", chkBroadcast.Text);

                dlg.Close();
            });
        }

        [Fact]
        public void DatabaseEmptySql_DefinesAll14TablesWithoutPreSeededStationsOrZones()
        {
            string repoRoot = FindRepoRoot();
            string emptySqlPath = Path.Combine(repoRoot, "Database_Empty.sql");
            Assert.True(File.Exists(emptySqlPath), $"Missing {emptySqlPath}");

            string sql = File.ReadAllText(emptySqlPath);
            string[] expectedTables =
            {
                "StationZone", "ComputerStation", "AppUser", "TariffPlan",
                "GamingSession", "Tournament", "TournamentMatch", "ServiceItem",
                "SessionService", "WalletTransaction", "StaffCallLog",
                "StationMaintenanceLog", "TournamentMvp", "TournamentRegistration"
            };

            foreach (string table in expectedTables)
            {
                Assert.Contains(table, sql);
            }

            Assert.Contains("INSERT INTO dbo.AppUser", sql);
            Assert.DoesNotContain("INSERT INTO ComputerStation", sql);
            Assert.DoesNotContain("INSERT INTO StationZone", sql);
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

        private static T? FindControlByName<T>(Control root, string name) where T : Control
        {
            foreach (Control child in root.Controls)
            {
                if (child is T typed && string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase))
                    return typed;

                var nested = FindControlByName<T>(child, name);
                if (nested != null)
                    return nested;
            }
            return null;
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
