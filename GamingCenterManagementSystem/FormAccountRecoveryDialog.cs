using System;
using System.Drawing;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormAccountRecoveryDialog : Form
    {
        private readonly DBUser _dbUser;
        private readonly AccountRecoveryService _recoveryService;

        public AppUser? FoundUser { get; private set; }

        /// <summary>
        /// true = display OTP on the form for demo/testing (no live SMS gateway). Set false in production.
        /// </summary>
        public static bool ShowDemoOtp { get; set; } = true;

        public string? GeneratedOtpForDemo { get; private set; }

        public FormAccountRecoveryDialog() : this(new DBUser(), new AccountRecoveryService())
        {
        }

        public FormAccountRecoveryDialog(DBUser dbUser) : this(dbUser, new AccountRecoveryService())
        {
        }

        public FormAccountRecoveryDialog(DBUser dbUser, AccountRecoveryService recoveryService)
        {
            ArgumentNullException.ThrowIfNull(dbUser);
            ArgumentNullException.ThrowIfNull(recoveryService);

            _dbUser = dbUser;
            _recoveryService = recoveryService;

            InitializeComponent();
            UiThemeHelper.ApplyAppIcon(this);
            SetupEvents();
        }

        private void SetupEvents()
        {
            btnLookup.Click += (s, e) => PerformLookup();
            btnSendOtp.Click += (s, e) => PerformSendOtp();
            btnResetPassword.Click += (s, e) => PerformResetPassword();
            btnClose.Click += (s, e) => Close();

            txtIdentifier.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    PerformLookup();
                }
            };
        }

        public AppUser? LookupUser(string? identifier)
        {
            if (string.IsNullOrWhiteSpace(identifier))
            {
                SetStatus("Please enter a username, phone number, or Citizen ID.", isError: true);
                ClearFoundUserInfo();
                return null;
            }

            string clean = identifier.Trim();
            AppUser? user = _dbUser.GetByUsernameOrPhone(clean);

            if (user == null)
            {
                SetStatus($"No account found matching '{clean}'.", isError: true);
                ClearFoundUserInfo();
                return null;
            }

            if (!IsSelfRecoveryAllowed(user))
            {
                SetStatus("Admin/Staff accounts cannot self-reset here. Contact an Administrator.", isError: true);
                ClearFoundUserInfo();
                return null;
            }

            FoundUser = user;
            DisplayFoundUser(user);
            SetStatus($"Member account found: '{user.Username}' ({user.FullName}).", isError: false);
            return user;
        }

        public static bool IsSelfRecoveryAllowed(AppUser user) =>
            user != null && string.Equals(user.Role, "Member", StringComparison.OrdinalIgnoreCase);

        public static string MaskSensitiveValue(string? value, int visiblePrefix = 3, int visibleSuffix = 3)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            string trimmed = value.Trim();
            if (trimmed.Length <= visiblePrefix + visibleSuffix)
                return new string('*', trimmed.Length);

            return trimmed[..visiblePrefix]
                   + new string('*', trimmed.Length - visiblePrefix - visibleSuffix)
                   + trimmed[^visibleSuffix..];
        }

        private void PerformLookup()
        {
            LookupUser(txtIdentifier.Text);
        }

        private void DisplayFoundUser(AppUser user)
        {
            txtFoundUsername.Text = user.Username;
            txtFoundFullName.Text = user.FullName;
            txtFoundPhone.Text = string.IsNullOrWhiteSpace(user.PhoneNumber) ? "Not registered" : MaskSensitiveValue(user.PhoneNumber, 3, 3);
            txtFoundCccd.Text = string.IsNullOrWhiteSpace(user.CitizenId) ? "Not registered" : MaskSensitiveValue(user.CitizenId, 3, 3);
            txtFoundStatus.Text = user.IsActive ? "Active" : "Locked";
            txtFoundStatus.ForeColor = user.IsActive ? UiThemeHelper.StatusAvailable : UiThemeHelper.StatusMaintenance;

            grpReset.Enabled = true;
            btnSendOtp.Focus();
        }

        private void ClearFoundUserInfo()
        {
            FoundUser = null;
            GeneratedOtpForDemo = null;
            txtFoundUsername.Clear();
            txtFoundFullName.Clear();
            txtFoundPhone.Clear();
            txtFoundCccd.Clear();
            txtFoundStatus.Clear();
            grpReset.Enabled = false;
            txtOtp.Clear();
            txtNewPassword.Clear();
            txtConfirmPassword.Clear();
        }

        public string GenerateOtpForUser(int userId)
        {
            return _recoveryService.GenerateOtp(userId);
        }

        private void PerformSendOtp()
        {
            if (FoundUser == null)
            {
                SetStatus("Please look up an account before sending OTP.", isError: true);
                return;
            }

            string otp = GenerateOtpForUser(FoundUser.UserId);
            GeneratedOtpForDemo = otp;
            string statusText = ShowDemoOtp
                ? $"Verification OTP generated (Demo Mode - OTP: {otp}), valid for 5 minutes."
                : "Verification OTP has been generated and sent to the member (valid for 5 minutes).";
            SetStatus(statusText, isError: false);
            txtOtp.Focus();
        }

        public bool TryResetPassword(string identifier, string otp, string newPassword, out string errorMessage)
        {
            errorMessage = string.Empty;
            AppUser? user = FoundUser;
            if (user == null || (!string.IsNullOrWhiteSpace(identifier) &&
                !user.Username.Equals(identifier.Trim(), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(user.PhoneNumber, identifier.Trim(), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(user.CitizenId, identifier.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                user = LookupUser(identifier);
            }

            if (user == null)
            {
                errorMessage = "Account not found for password reset.";
                return false;
            }

            if (!IsSelfRecoveryAllowed(user))
            {
                errorMessage = "Admin and Staff accounts cannot self-reset on the login screen.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(otp))
            {
                errorMessage = "Please enter the OTP verification code.";
                return false;
            }

            if (!_recoveryService.ValidateOtp(user.UserId, otp, out string otpError))
            {
                errorMessage = otpError;
                return false;
            }

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            {
                errorMessage = "New password must be at least 6 characters.";
                return false;
            }

            return _dbUser.ResetPassword(user.UserId, newPassword, out errorMessage);
        }

        private void PerformResetPassword()
        {
            if (FoundUser == null)
            {
                SetStatus("Please look up an account first.", isError: true);
                return;
            }

            string otp = txtOtp.Text.Trim();
            string newPass = txtNewPassword.Text;
            string confirmPass = txtConfirmPassword.Text;

            if (string.IsNullOrWhiteSpace(otp))
            {
                SetStatus("Please enter the OTP code.", isError: true);
                txtOtp.Focus();
                return;
            }

            if (string.IsNullOrEmpty(newPass) || newPass.Length < 6)
            {
                SetStatus("New password must be at least 6 characters.", isError: true);
                txtNewPassword.Focus();
                return;
            }

            if (!string.Equals(newPass, confirmPass, StringComparison.Ordinal))
            {
                SetStatus("Password confirmation does not match.", isError: true);
                txtConfirmPassword.Focus();
                return;
            }

            if (TryResetPassword(FoundUser.Username, otp, newPass, out string resetErr))
            {
                SetStatus("Password reset successful! You can now sign in with your new password.", isError: false);
                MessageBox.Show(
                    "Password reset successful! You can now sign in using your new password.",
                    "Success",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                SetStatus(resetErr, isError: true);
            }
        }

        private void SetStatus(string message, bool isError)
        {
            lblStatus.Text = message;
            lblStatus.ForeColor = isError ? UiThemeHelper.StatusMaintenance : UiThemeHelper.StatusAvailable;
        }
    }
}
