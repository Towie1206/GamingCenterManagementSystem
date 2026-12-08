using System;
using System.Drawing;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;

namespace GamingCenterManagementSystem
{
    public partial class FormChangePasswordDialog : Form
    {
        private readonly DBUser _dbUser;
        private readonly string _username;

        public FormChangePasswordDialog() : this(new DBUser(), CurrentUserSession.Username)
        {
        }

        public FormChangePasswordDialog(DBUser dbUser, string username)
        {
            ArgumentNullException.ThrowIfNull(dbUser);
            _dbUser = dbUser;
            _username = string.IsNullOrWhiteSpace(username) ? CurrentUserSession.Username : username.Trim();

            InitializeComponent();
            UiThemeHelper.ApplyAppIcon(this);
            SetupForm();
        }

        private void SetupForm()
        {
            lblAccount.Text = $"Account: {_username}";

            chkShowPassword.CheckedChanged += (s, e) =>
            {
                bool hide = !chkShowPassword.Checked;
                txtOldPassword.UseSystemPasswordChar = hide;
                txtNewPassword.UseSystemPasswordChar = hide;
                txtConfirmPassword.UseSystemPasswordChar = hide;
            };

            txtOldPassword.TextChanged += (s, e) => ClearError();
            txtNewPassword.TextChanged += (s, e) => ClearError();
            txtConfirmPassword.TextChanged += (s, e) => ClearError();

            AcceptButton = btnConfirm;
            CancelButton = btnCancel;

            btnConfirm.Click += BtnConfirm_Click;
            btnCancel.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Shown += (s, e) => txtOldPassword.Focus();
        }

        private void ClearError()
        {
            if (lblError.Visible)
            {
                lblError.Visible = false;
                lblError.Text = string.Empty;
            }
        }

        public bool TryChangePassword(out string errorMessage)
        {
            string oldPass = txtOldPassword.Text;
            string newPass = txtNewPassword.Text;
            string confirmPass = txtConfirmPassword.Text;

            if (string.IsNullOrWhiteSpace(oldPass))
            {
                errorMessage = "Please enter your current password.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(newPass))
            {
                errorMessage = "Please enter a new password.";
                return false;
            }

            if (newPass.Length < 6)
            {
                errorMessage = "New password must be at least 6 characters long.";
                return false;
            }

            if (!string.Equals(newPass, confirmPass, StringComparison.Ordinal))
            {
                errorMessage = "Password confirmation does not match.";
                return false;
            }

            if (string.Equals(oldPass, newPass, StringComparison.Ordinal))
            {
                errorMessage = "New password cannot be the same as the current password.";
                return false;
            }

            try
            {
                bool success = _dbUser.ChangePassword(_username, oldPass, newPass, out errorMessage);
                return success;
            }
            catch (Exception ex)
            {
                errorMessage = $"Error changing password: {ex.Message}";
                return false;
            }
        }

        private void BtnConfirm_Click(object? sender, EventArgs e)
        {
            btnConfirm.Enabled = false;
            try
            {
                if (TryChangePassword(out string errorMessage))
                {
                    MessageBox.Show(
                        "Password updated successfully!\nPlease remember your new password for future logins.",
                        "Password Updated",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);

                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }

                lblError.Text = errorMessage;
                lblError.Visible = true;
                txtOldPassword.Focus();
            }
            finally
            {
                if (!IsDisposed)
                {
                    btnConfirm.Enabled = true;
                }
            }
        }
    }
}
