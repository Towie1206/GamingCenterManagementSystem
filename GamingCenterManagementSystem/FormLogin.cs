using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormLogin : Form
    {
        private readonly DBUser _dbUser;
        private ToolTip? _statusToolTip;
        private int _sqlProbeVersion;

        public AppUser? AuthenticatedUser { get; private set; }

        public FormLogin() : this(new DBUser())
        {
        }

        public FormLogin(DBUser dbUser)
        {
            ArgumentNullException.ThrowIfNull(dbUser);
            _dbUser = dbUser;
            InitializeComponent();
            SetupEvents();
        }

        private void SetupEvents()
        {
            _statusToolTip = new ToolTip();

            pnlCard.Paint += (s, e) =>
            {
                using var pen = new System.Drawing.Pen(UiThemeHelper.BorderLight, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, pnlCard.Width - 1, pnlCard.Height - 1);
            };

            pnlFooter.Paint += (s, e) =>
            {
                using var pen = new System.Drawing.Pen(UiThemeHelper.BorderLight, 1);
                e.Graphics.DrawLine(pen, 0, 0, pnlFooter.Width - 1, 0);
            };

            AddQuickDemoRoleButtons();

            chkShowPassword.CheckedChanged += (s, e) =>
            {
                txtPassword.UseSystemPasswordChar = !chkShowPassword.Checked;
            };

            txtUsername.TextChanged += (s, e) => ClearError();
            txtPassword.TextChanged += (s, e) => ClearError();

            btnLogin.Click += BtnLogin_Click;
            btnExit.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            lnkForgotPassword.LinkClicked += (s, e) =>
            {
                using var dlg = new FormAccountRecoveryDialog(_dbUser);
                dlg.ShowDialog(this);
            };

            lnkSqlConfig.LinkClicked += (s, e) =>
            {
                using var dlg = new FormSqlConfigDialog();
                dlg.ShowDialog(this);
                StartSqlStatusProbe();
            };

            Shown += (s, e) =>
            {
                txtUsername.Focus();
                StartSqlStatusProbe();
            };

            FormClosed += (s, e) =>
            {
                Interlocked.Increment(ref _sqlProbeVersion);
                _statusToolTip?.Dispose();
                _statusToolTip = null;
            };
        }

        private void StartSqlStatusProbe()
        {
            int probeVersion = Interlocked.Increment(ref _sqlProbeVersion);
            if (!IsDisposed && lblSqlStatus != null)
            {
                lblSqlStatus.Text = "SQL: Đang kiểm tra...";
                lblSqlStatus.ForeColor = UiThemeHelper.TextMuted;
            }

            _ = Task.Run(() =>
            {
                bool isReady = false;
                string detail = "Chế độ Demo Offline";
                try
                {
                    isReady = Database.CheckCurrentStatus(out detail);
                }
                catch
                {
                    isReady = false;
                    detail = "Chế độ Demo Offline";
                }

                if (IsDisposed || Disposing || probeVersion != Volatile.Read(ref _sqlProbeVersion))
                {
                    return;
                }

                try
                {
                    if (IsHandleCreated)
                    {
                        BeginInvoke(new Action(() =>
                        {
                            if (IsDisposed || Disposing || probeVersion != Volatile.Read(ref _sqlProbeVersion))
                            {
                                return;
                            }

                            ApplySqlStatus(isReady, detail);
                        }));
                    }
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            });
        }

        private void ApplySqlStatus(bool isReady, string detail)
        {
            if (isReady)
            {
                lblSqlStatus.Text = "SQL: Sẵn sàng";
                lblSqlStatus.ForeColor = UiThemeHelper.StatusAvailable;
            }
            else
            {
                lblSqlStatus.Text = "Chế độ Demo Offline";
                lblSqlStatus.ForeColor = UiThemeHelper.StatusInUse;
            }

            _statusToolTip?.SetToolTip(lblSqlStatus, detail);
        }

        private void AddQuickDemoRoleButtons()
        {
            var roles = new (string Name, string Label, string User, string Pass)[]
            {
                ("btnQuickAdmin", "Admin", "admin", "123456"),
                ("btnQuickStaff", "Nhân viên", "staff01", "123456"),
                ("btnQuickMember", "Hội viên", "gamer01", "123456")
            };

            double scale = DeviceDpi > 0 ? DeviceDpi / 96.0 : 1.0;
            int leftMargin = lblRoleHint.Left;
            int rightEdge = Math.Max(btnExit.Right, pnlCard.ClientSize.Width - leftMargin);
            int gap = Math.Max(8, (int)Math.Round(10 * scale));
            int btnWidth = Math.Max(80, (rightEdge - leftMargin - (gap * (roles.Length - 1))) / roles.Length);
            int btnHeight = Math.Max(28, (int)Math.Round(28 * scale));
            int hintBottom = Math.Max(lblRoleHint.Bottom, lblRoleHint.Top + lblRoleHint.PreferredHeight);
            int topY = hintBottom + Math.Max(6, (int)Math.Round(6 * scale));

            for (int i = 0; i < roles.Length; i++)
            {
                var r = roles[i];
                int btnLeft = leftMargin + (i * (btnWidth + gap));
                var btn = new Button
                {
                    Name = r.Name,
                    Text = r.Label,
                    Location = new System.Drawing.Point(btnLeft, topY),
                    Size = new System.Drawing.Size(btnWidth, btnHeight),
                    Font = new System.Drawing.Font("Segoe UI", 8.5F, System.Drawing.FontStyle.Bold)
                };
                UiThemeHelper.StyleSecondaryButton(btn);
                string u = r.User;
                string p = r.Pass;
                btn.Click += (s, e) =>
                {
                    txtUsername.Text = u;
                    txtPassword.Text = p;
                    ClearError();
                    btnLogin.Focus();
                };
                pnlCard.Controls.Add(btn);
            }
        }

        private void ClearError()
        {
            if (lblError.Visible)
            {
                lblError.Visible = false;
                lblError.Text = string.Empty;
            }
        }

        public bool TryPerformLogin(out string errorMessage)
        {
            AuthenticatedUser = null;
            try
            {
                if (_dbUser.TryAuthenticate(txtUsername.Text, txtPassword.Text, out AppUser? user, out errorMessage)
                    && user != null)
                {
                    AuthenticatedUser = user;
                    CurrentUserSession.SetUser(user);
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                errorMessage = $"Lỗi xác thực hệ thống: {ex.Message}";
                return false;
            }
        }

        private void BtnLogin_Click(object? sender, EventArgs e)
        {
            btnLogin.Enabled = false;
            try
            {
                if (TryPerformLogin(out string errorMessage))
                {
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }

                lblError.Text = errorMessage;
                lblError.Visible = true;
                txtPassword.SelectAll();
                txtPassword.Focus();
            }
            finally
            {
                if (!IsDisposed)
                {
                    btnLogin.Enabled = true;
                }
            }
        }
    }
}
