using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using GamingCenterManagementSystem.Models;
using Xunit;

namespace GamingCenterManagementSystem.Tests
{
    [Collection("GamingCenterSequential")]
    public class PosUiAndQolTests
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
            bool completed = staThread.Join(TimeSpan.FromSeconds(20));

            Assert.True(completed, "STA thread timed out.");
            Assert.Null(threadException);
        }

        [Fact]
        public void Form1_SwitchViewMode_TogglesFloorplanAndStationTableCleanly()
        {
            RunOnStaThread(() =>
            {
                CurrentUserSession.SetUser(new AppUser
                {
                    UserId = 1,
                    Username = "admin",
                    FullName = "Quản trị viên",
                    Role = "Admin"
                });

                try
                {
                    using var form = new Form1
                    {
                        ShowInTaskbar = false,
                        WindowState = FormWindowState.Minimized
                    };
                    form.Show();
                    Application.DoEvents();

                    var flp = form.Controls.Find("flpDanhSachMay", true).FirstOrDefault();
                    var dgv = form.Controls.Find("dgvStationTable", true).FirstOrDefault() as DataGridView;

                    Assert.NotNull(flp);
                    Assert.NotNull(dgv);

                    Assert.False(form.IsTableViewMode);
                    Assert.True(flp!.Visible);
                    Assert.False(dgv!.Visible);

                    form.SwitchViewMode(true);
                    Application.DoEvents();

                    Assert.True(form.IsTableViewMode);
                    Assert.False(flp.Visible);
                    Assert.True(dgv.Visible);
                    Assert.True(dgv.Rows.Count >= 1);

                    form.SwitchViewMode(false);
                    Application.DoEvents();

                    Assert.False(form.IsTableViewMode);
                    Assert.True(flp.Visible);
                    Assert.False(dgv.Visible);

                    form.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                }
            });
        }

        [Fact]
        public void Form1_QuickSearchAndStatusFilter_FiltersTableAndClearFiltersResets()
        {
            RunOnStaThread(() =>
            {
                CurrentUserSession.SetUser(new AppUser
                {
                    UserId = 1,
                    Username = "admin",
                    FullName = "Quản trị viên",
                    Role = "Admin"
                });

                try
                {
                    using var form = new Form1
                    {
                        ShowInTaskbar = false,
                        WindowState = FormWindowState.Minimized
                    };
                    form.Show();
                    Application.DoEvents();

                    form.SwitchViewMode(true);
                    Application.DoEvents();

                    var dgv = Assert.IsType<DataGridView>(form.Controls.Find("dgvStationTable", true).First());
                    var txtSearch = Assert.IsType<TextBox>(form.Controls.Find("txtStationSearch", true).First());
                    var cboStatus = Assert.IsType<ComboBox>(form.Controls.Find("cboStatusFilter", true).First());

                    int totalCount = dgv.Rows.Count;
                    Assert.True(totalCount >= 2);

                    txtSearch.Text = "PC-01";
                    Application.DoEvents();
                    Assert.True(dgv.Rows.Count >= 1 && dgv.Rows.Count < totalCount);

                    cboStatus.SelectedIndex = 1; // Sẵn sàng
                    Application.DoEvents();

                    form.ClearFilters();
                    Application.DoEvents();

                    Assert.Equal(string.Empty, txtSearch.Text);
                    Assert.Equal(0, cboStatus.SelectedIndex);
                    Assert.Equal(totalCount, dgv.Rows.Count);

                    form.Close();
                }
                finally
                {
                    CurrentUserSession.Clear();
                }
            });
        }

        [Fact]
        public void Form1_ShowToast_DisplaysNonBlockingToastBannerAndStoresLastMessage()
        {
            RunOnStaThread(() =>
            {
                using var form = new Form1
                {
                    ShowInTaskbar = false,
                    WindowState = FormWindowState.Minimized
                };
                form.Show();
                Application.DoEvents();

                var toastPanel = form.Controls.Find("pnlToastBanner", true).FirstOrDefault();
                Assert.NotNull(toastPanel);

                form.ShowToast("Đã mở máy PC-01 thành công");
                Application.DoEvents();

                Assert.Equal("Đã mở máy PC-01 thành công", form.LastToastMessage);
                Assert.True(toastPanel!.Visible);

                form.ShowToast("Cảnh báo bảo trì máy PC-05", isWarning: true);
                Application.DoEvents();

                Assert.Equal("Cảnh báo bảo trì máy PC-05", form.LastToastMessage);
                Assert.True(toastPanel.Visible);

                form.Close();
            });
        }

        [Fact]
        public void FormLogin_QuickDemoRoleButtons_FillExpectedCredentials()
        {
            RunOnStaThread(() =>
            {
                using var form = new FormLogin
                {
                    ShowInTaskbar = false,
                    WindowState = FormWindowState.Minimized
                };
                form.Show();
                Application.DoEvents();

                var txtUser = Assert.IsType<TextBox>(form.Controls.Find("txtUsername", true).First());
                var txtPass = Assert.IsType<TextBox>(form.Controls.Find("txtPassword", true).First());
                var btnAdmin = Assert.IsType<Button>(form.Controls.Find("btnQuickAdmin", true).First());
                var btnStaff = Assert.IsType<Button>(form.Controls.Find("btnQuickStaff", true).First());
                var btnMember = Assert.IsType<Button>(form.Controls.Find("btnQuickMember", true).First());

                btnAdmin.PerformClick();
                Assert.Equal("admin", txtUser.Text);
                Assert.Equal("123456", txtPass.Text);

                btnStaff.PerformClick();
                Assert.Equal("staff01", txtUser.Text);
                Assert.Equal("123456", txtPass.Text);

                btnMember.PerformClick();
                Assert.Equal("gamer01", txtUser.Text);
                Assert.Equal("123456", txtPass.Text);

                form.Close();
            });
        }

        [Fact]
        public void UiThemeHelper_PosStylesAndDrawStationPosCard_RenderWithoutError()
        {
            using var primaryBtn = new Button();
            UiThemeHelper.StylePrimaryButton(primaryBtn);
            Assert.Equal(UiThemeHelper.AccentBlue, primaryBtn.BackColor);
            Assert.Equal(Color.White, primaryBtn.ForeColor);

            using var secondaryBtn = new Button();
            UiThemeHelper.StyleSecondaryButton(secondaryBtn);
            Assert.Equal(UiThemeHelper.SurfaceWhite, secondaryBtn.BackColor);
            Assert.Equal(UiThemeHelper.TextPrimary, secondaryBtn.ForeColor);

            using var dangerBtn = new Button();
            UiThemeHelper.StyleDangerButton(dangerBtn);
            Assert.Equal(UiThemeHelper.StatusMaintenance, dangerBtn.BackColor);

            using var bmp = new Bitmap(160, 88);
            using var g = Graphics.FromImage(bmp);
            var rect = new Rectangle(0, 0, 160, 88);

            UiThemeHelper.DrawStationPosCard(g, rect, "PC-01", "Dàn Standard", "Sẵn sàng", "10.000đ/h", UiThemeHelper.StatusAvailable, UiThemeHelper.SurfaceWhite, false, false);
            UiThemeHelper.DrawStationPosCard(g, rect, "PC-02", "gamer01", "Đang chơi", "00:45:10", UiThemeHelper.StatusInUse, Color.FromArgb(255, 247, 237), true, false);
            UiThemeHelper.DrawStationPosCard(g, rect, "PC-03", "Dàn Master", "Bảo trì", "", UiThemeHelper.StatusMaintenance, Color.FromArgb(254, 242, 242), false, true);
            UiThemeHelper.DrawStationPosCard(g, rect, "PC-21", "Dàn Maximum", "Khóa giải đấu", "", UiThemeHelper.StatusTournament, Color.FromArgb(254, 252, 232), true, true);
            UiThemeHelper.DrawStationPosCard(g, rect, "PC-04", "gamer02", "BỊ KHÓA", "Vi phạm", UiThemeHelper.StatusLocked, Color.FromArgb(254, 226, 226), false, false);
        }
    }
}
