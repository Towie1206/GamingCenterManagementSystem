using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using Xunit;

namespace GamingCenterManagementSystem.Tests
{
    [Collection("GamingCenterSequential")]
    public class SqlConfigAndDefensePolishTests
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

        private static bool ContainsEmoji(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            foreach (char c in text)
            {
                if (char.IsSurrogate(c) || (c >= '\u2600' && c <= '\u27BF'))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AssertNoEmojisRecursive(Control root)
        {
            Assert.False(ContainsEmoji(root.Text), $"Emoji detected in control '{root.Name}' text: '{root.Text}'");
            foreach (Control child in root.Controls)
            {
                AssertNoEmojisRecursive(child);
            }
        }

        [Fact]
        public void Database_DefaultConnectionString_HasShortTimeoutAndCompatibleGetConnection()
        {
            var defaultBuilder = new SqlConnectionStringBuilder(Database.DefaultConnectionString);
            Assert.InRange(defaultBuilder.ConnectTimeout, 1, 5);
            Assert.Equal(3, defaultBuilder.ConnectTimeout);
            Assert.Equal(@".\SQLEXPRESS", defaultBuilder.DataSource);
            Assert.Equal("GamingCenterDB", defaultBuilder.InitialCatalog);
            Assert.True(defaultBuilder.IntegratedSecurity);
            Assert.True(defaultBuilder.TrustServerCertificate);

            using SqlConnection conn = Database.GetConnection();
            Assert.NotNull(conn);
            Assert.False(string.IsNullOrWhiteSpace(conn.ConnectionString));
        }

        [Fact]
        public void Database_BuildConnectionString_SupportsWindowsAuthSqlAuthAndValidation()
        {
            string winConn = Database.BuildConnectionString(
                server: @"(localdb)\MSSQLLocalDB",
                database: "GamingCenterDB",
                integratedSecurity: true,
                timeoutSeconds: 4);

            var winBuilder = new SqlConnectionStringBuilder(winConn);
            Assert.Equal(@"(localdb)\MSSQLLocalDB", winBuilder.DataSource);
            Assert.Equal("GamingCenterDB", winBuilder.InitialCatalog);
            Assert.True(winBuilder.IntegratedSecurity);
            Assert.True(winBuilder.TrustServerCertificate);
            Assert.Equal(4, winBuilder.ConnectTimeout);
            Assert.True(string.IsNullOrEmpty(winBuilder.UserID));

            string sqlConn = Database.BuildConnectionString(
                server: "192.168.1.10",
                database: "MasterGameDB",
                integratedSecurity: false,
                userId: "sa",
                password: "StrongPassword#1",
                timeoutSeconds: 3);

            var sqlBuilder = new SqlConnectionStringBuilder(sqlConn);
            Assert.Equal("192.168.1.10", sqlBuilder.DataSource);
            Assert.Equal("MasterGameDB", sqlBuilder.InitialCatalog);
            Assert.False(sqlBuilder.IntegratedSecurity);
            Assert.Equal("sa", sqlBuilder.UserID);
            Assert.Equal("StrongPassword#1", sqlBuilder.Password);
            Assert.Equal(3, sqlBuilder.ConnectTimeout);

            Assert.Throws<ArgumentException>(() => Database.BuildConnectionString("", "GamingCenterDB", true));
            Assert.Throws<ArgumentException>(() => Database.BuildConnectionString(".", "", true));
            Assert.Throws<ArgumentException>(() => Database.BuildConnectionString(".", "GamingCenterDB", false, userId: ""));
        }

        [Fact]
        public void Database_SaveLoadResetAndEnvPriority_WorkInIsolatedTempPath()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"gcms_sqlcfg_{Guid.NewGuid():N}");
            string tempConfigPath = Path.Combine(tempDir, "db_config.json");
            string? originalEnv = Environment.GetEnvironmentVariable(Database.EnvVarName);

            try
            {
                Environment.SetEnvironmentVariable(Database.EnvVarName, null);

                Assert.Null(Database.LoadSavedConnectionString(tempConfigPath));
                Assert.Equal(Database.DefaultConnectionString, Database.GetConnectionString(tempConfigPath));

                string customConn = Database.BuildConnectionString(@"(localdb)\MSSQLLocalDB", "GamingCenterDB", true, timeoutSeconds: 3);
                Database.SaveConnectionString(customConn, tempConfigPath);

                Assert.True(File.Exists(tempConfigPath));
                Assert.Equal(customConn, Database.LoadSavedConnectionString(tempConfigPath));
                Assert.Equal(customConn, Database.GetConnectionString(tempConfigPath));

                // Environment variable must override saved JSON config.
                string envConn = Database.BuildConnectionString(".", "EnvOverrideDB", true, timeoutSeconds: 2);
                Environment.SetEnvironmentVariable(Database.EnvVarName, envConn);
                Assert.Equal(envConn, Database.GetConnectionString(tempConfigPath));

                Environment.SetEnvironmentVariable(Database.EnvVarName, null);
                Database.ResetToDefaultConnectionString(tempConfigPath);

                Assert.False(File.Exists(tempConfigPath));
                Assert.Null(Database.LoadSavedConnectionString(tempConfigPath));
                Assert.Equal(Database.DefaultConnectionString, Database.GetConnectionString(tempConfigPath));
            }
            finally
            {
                Environment.SetEnvironmentVariable(Database.EnvVarName, originalEnv);
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
        }

        [Fact]
        public void FormSqlConfigDialog_InstantiatesOnStaThread_PresetsAuthToggleAndZeroOverlap()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"gcms_dlg_{Guid.NewGuid():N}");
            string tempConfigPath = Path.Combine(tempDir, "db_config.json");

            try
            {
                RunOnStaThread(() =>
                {
                    using var dlg = new FormSqlConfigDialog(tempConfigPath)
                    {
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        Location = new System.Drawing.Point(-2000, -2000)
                    };

                    dlg.Show();
                    Application.DoEvents();

                    var txtServer = Assert.IsType<TextBox>(dlg.Controls.Find("txtServer", true).First());
                    var txtDatabase = Assert.IsType<TextBox>(dlg.Controls.Find("txtDatabase", true).First());
                    var chkIntegrated = Assert.IsType<CheckBox>(dlg.Controls.Find("chkIntegratedSecurity", true).First());
                    var txtUserId = Assert.IsType<TextBox>(dlg.Controls.Find("txtUserId", true).First());
                    var txtPassword = Assert.IsType<TextBox>(dlg.Controls.Find("txtPassword", true).First());
                    var lblStatus = Assert.IsType<Label>(dlg.Controls.Find("lblStatus", true).First());
                    var btnSqlExpress = Assert.IsType<Button>(dlg.Controls.Find("btnPresetSqlExpress", true).First());
                    var btnLocalDot = Assert.IsType<Button>(dlg.Controls.Find("btnPresetLocalDot", true).First());
                    var btnLocalDb = Assert.IsType<Button>(dlg.Controls.Find("btnPresetLocalDb", true).First());
                    var btnTest = Assert.IsType<Button>(dlg.Controls.Find("btnTestConnection", true).First());
                    var btnSave = Assert.IsType<Button>(dlg.Controls.Find("btnSave", true).First());
                    var btnReset = Assert.IsType<Button>(dlg.Controls.Find("btnResetDefault", true).First());
                    var btnClose = Assert.IsType<Button>(dlg.Controls.Find("btnClose", true).First());
                    var pnlHeader = Assert.IsType<Panel>(dlg.Controls.Find("pnlHeader", true).First());
                    var pnlCard = Assert.IsType<Panel>(dlg.Controls.Find("pnlCard", true).First());

                    AssertNoEmojisRecursive(dlg);

                    // Quick presets fill server name cleanly
                    btnLocalDb.PerformClick();
                    Assert.Equal(@"(localdb)\MSSQLLocalDB", txtServer.Text);
                    btnLocalDot.PerformClick();
                    Assert.Equal(".", txtServer.Text);
                    btnSqlExpress.PerformClick();
                    Assert.Equal(@".\SQLEXPRESS", txtServer.Text);

                    // Windows Auth checkbox toggles SQL credential fields
                    chkIntegrated.Checked = true;
                    Assert.False(txtUserId.Enabled);
                    Assert.False(txtPassword.Enabled);

                    chkIntegrated.Checked = false;
                    Assert.True(txtUserId.Enabled);
                    Assert.True(txtPassword.Enabled);

                    // Save & reset in isolated config file
                    chkIntegrated.Checked = true;
                    txtServer.Text = @"(localdb)\MSSQLLocalDB";
                    txtDatabase.Text = "GamingCenterDB";
                    btnSave.PerformClick();
                    Assert.True(dlg.ConfigurationChanged);
                    Assert.True(File.Exists(tempConfigPath));

                    btnReset.PerformClick();
                    Assert.Equal(@".\SQLEXPRESS", txtServer.Text);
                    Assert.Equal("GamingCenterDB", txtDatabase.Text);
                    Assert.False(File.Exists(tempConfigPath));

                    // Layout: zero overlap and zero clipping
                    Assert.True(pnlHeader.Bottom < pnlCard.Top);
                    Assert.True(pnlCard.Bottom < btnTest.Top);
                    Assert.True(btnSqlExpress.Right < btnLocalDot.Left);
                    Assert.True(btnLocalDot.Right < btnLocalDb.Left);
                    Assert.True(btnLocalDb.Right <= pnlCard.ClientSize.Width);
                    Assert.True(lblStatus.Bottom <= pnlCard.ClientSize.Height);

                    Assert.True(btnTest.Right < btnSave.Left);
                    Assert.True(btnSave.Right < btnReset.Left);
                    Assert.True(btnReset.Right < btnClose.Left);
                    Assert.True(btnClose.Right <= dlg.ClientSize.Width);
                    Assert.True(btnClose.Bottom <= dlg.ClientSize.Height);

                    dlg.Close();
                });
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
        }

        [Fact]
        public void FormLogin_HasSqlConfigFooterAndZeroOverlapAtDefaultSize()
        {
            RunOnStaThread(() =>
            {
                using var loginForm = new FormLogin
                {
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Location = new System.Drawing.Point(-2000, -2000)
                };

                loginForm.Show();
                Application.DoEvents();

                Assert.Contains("Cyber Matrix", loginForm.Text);
                AssertNoEmojisRecursive(loginForm);

                var pnlBanner = Assert.IsType<Panel>(loginForm.Controls.Find("pnlBanner", true).First());
                var pnlCard = Assert.IsType<Panel>(loginForm.Controls.Find("pnlCard", true).First());
                var pnlFooter = Assert.IsType<Panel>(loginForm.Controls.Find("pnlFooter", true).First());
                var lblSqlStatus = Assert.IsType<Label>(loginForm.Controls.Find("lblSqlStatus", true).First());
                var lnkSqlConfig = Assert.IsType<LinkLabel>(loginForm.Controls.Find("lnkSqlConfig", true).First());
                var btnLogin = Assert.IsType<Button>(loginForm.Controls.Find("btnLogin", true).First());
                var btnExit = Assert.IsType<Button>(loginForm.Controls.Find("btnExit", true).First());
                var lblRoleHint = Assert.IsType<Label>(loginForm.Controls.Find("lblRoleHint", true).First());
                var btnAdmin = Assert.IsType<Button>(loginForm.Controls.Find("btnQuickAdmin", true).First());
                var btnStaff = Assert.IsType<Button>(loginForm.Controls.Find("btnQuickStaff", true).First());
                var btnMember = Assert.IsType<Button>(loginForm.Controls.Find("btnQuickMember", true).First());

                Assert.Equal("Cấu hình SQL", lnkSqlConfig.Text);
                Assert.False(string.IsNullOrWhiteSpace(lblSqlStatus.Text));

                // Top-level vertical separation
                Assert.True(pnlBanner.Bottom < pnlCard.Top);
                Assert.True(pnlCard.Bottom < pnlFooter.Top);
                Assert.True(pnlFooter.Bottom <= loginForm.ClientSize.Height);

                // Footer strip horizontal & vertical bounds
                Assert.True(lblSqlStatus.Right < lnkSqlConfig.Left);
                Assert.True(lnkSqlConfig.Right <= pnlFooter.ClientSize.Width);
                Assert.True(lblSqlStatus.Bottom <= pnlFooter.ClientSize.Height);
                Assert.True(lnkSqlConfig.Bottom <= pnlFooter.ClientSize.Height);

                // Card buttons & role presets
                Assert.True(btnLogin.Right < btnExit.Left);
                Assert.True(btnExit.Right <= pnlCard.ClientSize.Width);
                Assert.True(lblRoleHint.Bottom < btnAdmin.Top);
                Assert.True(btnAdmin.Right < btnStaff.Left);
                Assert.True(btnStaff.Right < btnMember.Left);
                Assert.True(btnMember.Right <= pnlCard.ClientSize.Width);
                Assert.True(btnMember.Bottom <= pnlCard.ClientSize.Height);

                loginForm.Close();
            });
        }
    }
}
