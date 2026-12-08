using System;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormLogin : Form
    {
        private readonly DBUser _dbUser;

        public AppUser? AuthenticatedUser { get; private set; }

        public FormLogin() : this(new DBUser())
        {
        }

        public FormLogin(DBUser dbUser)
        {
            ArgumentNullException.ThrowIfNull(dbUser);
            _dbUser = dbUser;
            InitializeComponent();
            UiThemeHelper.ApplyAppIcon(this);
            ApplyCenterBranding();
            SetupEvents();
        }

        private void ApplyCenterBranding()
        {
            var profile = CenterProfileService.Current;
            lblBrand.Text = profile.DisplayCenterName.ToUpperInvariant();
            lblSubtitle.Text = $"GAMING CENTER POS • {profile.DisplayBranchName.ToUpperInvariant()}";
            Text = $"Sign In — {profile.DisplayCenterName} | CyberPOS";
        }

        private void SetupEvents()
        {
            pnlCard.Paint += (s, e) =>
            {
                using var pen = new System.Drawing.Pen(UiThemeHelper.BorderLight, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, pnlCard.Width - 1, pnlCard.Height - 1);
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

            Shown += (s, e) => txtUsername.Focus();
        }

        /// <summary>
        /// Hidden admin shortcut (Ctrl+Shift+S) to configure SQL Server connection on new workstation deployments.
        /// Intentionally not exposed on the public sign-in screen.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Shift | Keys.S))
            {
                using var dlg = new FormSqlConfigDialog();
                dlg.ShowDialog(this);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void AddQuickDemoRoleButtons()
        {
            var roles = new (string Name, string Label, string User, string Pass)[]
            {
                ("btnQuickAdmin", "Admin", "admin", "123456"),
                ("btnQuickStaff", "Staff", "staff01", "123456"),
                ("btnQuickMember", "Member", "gamer01", "123456")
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
                errorMessage = $"System authentication error: {ex.Message}";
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
