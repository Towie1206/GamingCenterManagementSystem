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
        /// true = hiện OTP trên form để demo/bảo vệ đồ án (không có SMS thật). Đặt false khi triển khai thật.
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
                SetStatus("Vui lòng nhập tên đăng nhập, số điện thoại hoặc CCCD.", isError: true);
                ClearFoundUserInfo();
                return null;
            }

            string clean = identifier.Trim();
            AppUser? user = _dbUser.GetByUsernameOrPhone(clean);

            if (user == null)
            {
                SetStatus($"Không tìm thấy tài khoản phù hợp với '{clean}'.", isError: true);
                ClearFoundUserInfo();
                return null;
            }

            if (!IsSelfRecoveryAllowed(user))
            {
                SetStatus("Tài khoản Quản trị (Admin) và Nhân viên (Staff) không được tự đặt lại mật khẩu tại màn hình đăng nhập. Vui lòng liên hệ Quản trị viên.", isError: true);
                ClearFoundUserInfo();
                return null;
            }

            FoundUser = user;
            DisplayFoundUser(user);
            SetStatus($"Đã tìm thấy tài khoản hội viên '{user.Username}' ({user.FullName}).", isError: false);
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
            txtFoundPhone.Text = string.IsNullOrWhiteSpace(user.PhoneNumber) ? "Chưa đăng ký SĐT" : MaskSensitiveValue(user.PhoneNumber, 3, 3);
            txtFoundCccd.Text = string.IsNullOrWhiteSpace(user.CitizenId) ? "Chưa đăng ký CCCD" : MaskSensitiveValue(user.CitizenId, 3, 3);
            txtFoundStatus.Text = user.IsActive ? "Hoạt động" : "Đã khóa";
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
                SetStatus("Vui lòng tra cứu tài khoản trước khi gửi OTP.", isError: true);
                return;
            }

            string otp = GenerateOtpForUser(FoundUser.UserId);
            GeneratedOtpForDemo = otp;
            string statusText = ShowDemoOtp
                ? $"Mã OTP xác thực đã được tạo (Chế độ Demo - OTP: {otp}), hiệu lực 5 phút."
                : "Mã OTP xác thực đã được tạo và gửi tới hội viên (hiệu lực 5 phút).";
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
                errorMessage = "Không tìm thấy tài khoản để đặt lại mật khẩu.";
                return false;
            }

            if (!IsSelfRecoveryAllowed(user))
            {
                errorMessage = "Tài khoản Quản trị (Admin) và Nhân viên (Staff) không được tự đặt lại mật khẩu tại màn hình đăng nhập.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(otp))
            {
                errorMessage = "Vui lòng nhập mã xác thực OTP.";
                return false;
            }

            if (!_recoveryService.ValidateOtp(user.UserId, otp, out string otpError))
            {
                errorMessage = otpError;
                return false;
            }

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            {
                errorMessage = "Mật khẩu mới phải có ít nhất 6 ký tự.";
                return false;
            }

            return _dbUser.ResetPassword(user.UserId, newPassword, out errorMessage);
        }

        private void PerformResetPassword()
        {
            if (FoundUser == null)
            {
                SetStatus("Vui lòng tra cứu tài khoản trước.", isError: true);
                return;
            }

            string otp = txtOtp.Text.Trim();
            string newPass = txtNewPassword.Text;
            string confirmPass = txtConfirmPassword.Text;

            if (string.IsNullOrWhiteSpace(otp))
            {
                SetStatus("Vui lòng nhập mã OTP.", isError: true);
                txtOtp.Focus();
                return;
            }

            if (string.IsNullOrEmpty(newPass) || newPass.Length < 6)
            {
                SetStatus("Mật khẩu mới phải có độ dài từ 6 ký tự trở lên.", isError: true);
                txtNewPassword.Focus();
                return;
            }

            if (!string.Equals(newPass, confirmPass, StringComparison.Ordinal))
            {
                SetStatus("Xác nhận mật khẩu mới không khớp.", isError: true);
                txtConfirmPassword.Focus();
                return;
            }

            if (TryResetPassword(FoundUser.Username, otp, newPass, out string resetErr))
            {
                SetStatus("Đặt lại mật khẩu thành công! Bạn có thể đăng nhập ngay bằng mật khẩu mới.", isError: false);
                MessageBox.Show(
                    "Đặt lại mật khẩu thành công! Bạn có thể dùng mật khẩu mới để đăng nhập ngay bây giờ.",
                    "Thành công",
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
