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
            SetupEvents();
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

        private void AddQuickDemoRoleButtons()
        {
            var roles = new (string Name, string Label, string User, string Pass, int Left)[]
            {
                ("btnQuickAdmin", "Admin", "admin", "123456", 24),
                ("btnQuickStaff", "Nhân viên", "staff01", "123456", 146),
                ("btnQuickMember", "Hội viên", "gamer01", "123456", 268)
            };

            foreach (var r in roles)
            {
                var btn = new Button
                {
                    Name = r.Name,
                    Text = r.Label,
                    Location = new System.Drawing.Point(r.Left, 314),
                    Size = new System.Drawing.Size(112, 28),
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
