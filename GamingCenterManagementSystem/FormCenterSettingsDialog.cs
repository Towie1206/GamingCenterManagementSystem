using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Hộp thoại Cài đặt Quán Net & Thương hiệu (White-Label Configuration) dành riêng cho Quản trị viên (Admin).
    /// Giúp chủ quán tùy chỉnh tên quán, cơ sở, địa chỉ, tài khoản ngân hàng VietQR, QR cộng đồng và chính sách Happy Hours/VAT.
    /// </summary>
    public sealed class FormCenterSettingsDialog : Form
    {
        private readonly TextBox _txtCenterName = new();
        private readonly TextBox _txtBranchName = new();
        private readonly TextBox _txtAddress = new();
        private readonly TextBox _txtHotline = new();

        private readonly ComboBox _cboBank = new();
        private readonly TextBox _txtBankBin = new();
        private readonly TextBox _txtBankAccount = new();
        private readonly TextBox _txtBankAccountName = new();
        private readonly TextBox _txtZaloUrl = new();
        private readonly TextBox _txtFanpageUrl = new();

        private readonly NumericUpDown _nudVat = new();
        private readonly CheckBox _chkHappyHour = new();
        private readonly NumericUpDown _nudStartHour = new();
        private readonly NumericUpDown _nudEndHour = new();
        private readonly NumericUpDown _nudDiscount = new();

        private readonly Label _lblPreview = new();
        private readonly Button _btnSave = new();
        private readonly Button _btnReset = new();
        private readonly Button _btnClose = new();

        public bool IsSaved { get; private set; }

        public FormCenterSettingsDialog()
        {
            InitializeLayout();
            UiThemeHelper.StyleSecondaryForm(this);
            UiThemeHelper.StylePrimaryButton(_btnSave);
            UiThemeHelper.StyleSecondaryButton(_btnReset);
            UiThemeHelper.StyleSecondaryButton(_btnClose);
            BindProfile(CenterProfileService.Current);

            Load += (_, _) =>
            {
                if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
                {
                    MessageBox.Show(
                        this,
                        "Chỉ Quản trị viên (Admin) mới có quyền cấu hình thương hiệu quán và tài khoản ngân hàng VietQR!",
                        "Giới hạn phân quyền",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
        }

        private void InitializeLayout()
        {
            Text = "Cài Đặt Quán Net & Thương Hiệu (White-Label)";
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(720, 625);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiThemeHelper.CanvasLight;
            Font = new Font("Segoe UI", 9F);

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = UiThemeHelper.HeaderDark
            };
            var lblTitle = new Label
            {
                Text = "CÀI ĐẶT THƯƠNG HIỆU QUÁN NET & THANH TOÁN",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(18, 10)
            };
            var lblSub = new Label
            {
                Text = "Tùy biến hoàn toàn tên quán, chi nhánh, tài khoản nhận tiền VietQR, QR cộng đồng và chính sách vận hành",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(19, 36)
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);
            Controls.Add(pnlHeader);

            // Group 1: Brand & Location
            var grpBrand = new GroupBox
            {
                Text = "1. Thông Tin Phòng Máy / Chi Nhánh",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(16, 76),
                Size = new Size(688, 142)
            };

            AddField(grpBrand, "Tên phòng máy (*):", _txtCenterName, "txtCenterName", 16, 28, 300);
            AddField(grpBrand, "Tên cơ sở / Chi nhánh:", _txtBranchName, "txtBranchName", 344, 28, 326);
            AddField(grpBrand, "Địa chỉ phòng máy:", _txtAddress, "txtAddress", 16, 82, 460);
            AddField(grpBrand, "Hotline:", _txtHotline, "txtHotline", 494, 82, 176);

            // Group 2: VietQR & Community Links
            var grpPayment = new GroupBox
            {
                Text = "2. Tài Khoản VietQR & Liên Kết Cộng Đồng",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(16, 226),
                Size = new Size(688, 196)
            };

            var lblBank = new Label { Text = "Ngân hàng:", Location = new Point(16, 28), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _cboBank.Name = "cboBank";
            _cboBank.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboBank.Location = new Point(16, 48);
            _cboBank.Size = new Size(210, 25);
            _cboBank.Font = new Font("Segoe UI", 9F);
            foreach (var bank in CenterProfileService.VietnamBanks)
                _cboBank.Items.Add(bank);
            _cboBank.SelectedIndexChanged += (_, _) =>
            {
                if (_cboBank.SelectedItem is VietnamBankOption opt)
                {
                    _txtBankBin.Text = opt.Bin;
                    UpdatePreview();
                }
            };
            grpPayment.Controls.Add(lblBank);
            grpPayment.Controls.Add(_cboBank);

            AddField(grpPayment, "Mã BIN (6 số):", _txtBankBin, "txtBankBin", 238, 28, 108);
            AddField(grpPayment, "Số tài khoản:", _txtBankAccount, "txtBankAccount", 358, 28, 152);
            AddField(grpPayment, "Chủ tài khoản:", _txtBankAccountName, "txtBankAccountName", 522, 28, 148);
            AddField(grpPayment, "Link nhóm Zalo (QR Cộng đồng):", _txtZaloUrl, "txtZaloUrl", 16, 84, 320);
            AddField(grpPayment, "Link Fanpage Facebook:", _txtFanpageUrl, "txtFanpageUrl", 352, 84, 318);

            var lblBankHint = new Label
            {
                Text = "Mọi mã VietQR nạp ví tại máy khách & quầy thu ngân sẽ tự động sinh theo ngân hàng và số tài khoản trên.",
                Font = new Font("Segoe UI", 8.25F, FontStyle.Italic),
                ForeColor = UiThemeHelper.TextSecondary,
                Location = new Point(16, 146),
                Size = new Size(656, 36)
            };
            grpPayment.Controls.Add(lblBankHint);

            // Group 3: VAT & Happy Hours
            var grpPolicy = new GroupBox
            {
                Text = "3. Chính Sách Hóa Đơn VAT & Khung Giờ Happy Hours",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(16, 430),
                Size = new Size(688, 92)
            };

            var lblVat = new Label { Text = "Thuế VAT POS (%):", Location = new Point(16, 30), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _nudVat.Name = "nudVat";
            _nudVat.Location = new Point(16, 52);
            _nudVat.Size = new Size(80, 24);
            _nudVat.DecimalPlaces = 1;
            _nudVat.Minimum = 0;
            _nudVat.Maximum = 20;
            _nudVat.Font = new Font("Segoe UI", 9F);

            _chkHappyHour.Name = "chkHappyHour";
            _chkHappyHour.Text = "Áp dụng Happy Hours";
            _chkHappyHour.Location = new Point(130, 53);
            _chkHappyHour.AutoSize = true;
            _chkHappyHour.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _chkHappyHour.CheckedChanged += (_, _) =>
            {
                bool en = _chkHappyHour.Checked;
                _nudStartHour.Enabled = en;
                _nudEndHour.Enabled = en;
                _nudDiscount.Enabled = en;
                UpdatePreview();
            };

            var lblStart = new Label { Text = "Từ (giờ):", Location = new Point(315, 30), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _nudStartHour.Name = "nudStartHour";
            _nudStartHour.Location = new Point(315, 52);
            _nudStartHour.Size = new Size(76, 24);
            _nudStartHour.Minimum = 0;
            _nudStartHour.Maximum = 23;
            _nudStartHour.Font = new Font("Segoe UI", 9F);

            var lblEnd = new Label { Text = "Đến (giờ):", Location = new Point(415, 30), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _nudEndHour.Name = "nudEndHour";
            _nudEndHour.Location = new Point(415, 52);
            _nudEndHour.Size = new Size(76, 24);
            _nudEndHour.Minimum = 0;
            _nudEndHour.Maximum = 23;
            _nudEndHour.Font = new Font("Segoe UI", 9F);

            var lblDisc = new Label { Text = "Giảm giá (%):", Location = new Point(520, 30), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _nudDiscount.Name = "nudDiscount";
            _nudDiscount.Location = new Point(520, 52);
            _nudDiscount.Size = new Size(84, 24);
            _nudDiscount.Minimum = 0;
            _nudDiscount.Maximum = 90;
            _nudDiscount.Font = new Font("Segoe UI", 9F);

            grpPolicy.Controls.AddRange(new Control[]
            {
                lblVat, _nudVat, _chkHappyHour, lblStart, _nudStartHour, lblEnd, _nudEndHour, lblDisc, _nudDiscount
            });

            // Preview bar
            _lblPreview.Name = "lblPreview";
            _lblPreview.Location = new Point(16, 528);
            _lblPreview.Size = new Size(688, 34);
            _lblPreview.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);
            _lblPreview.ForeColor = UiThemeHelper.AccentBlue;

            // Buttons
            _btnSave.Name = "btnSaveSettings";
            _btnSave.Text = "Lưu Cấu Hình Quán";
            _btnSave.Location = new Point(16, 570);
            _btnSave.Size = new Size(180, 38);
            _btnSave.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            _btnSave.Click += (_, _) => SaveProfile();

            _btnReset.Name = "btnResetSettings";
            _btnReset.Text = "Khôi phục mặc định";
            _btnReset.Location = new Point(208, 570);
            _btnReset.Size = new Size(165, 38);
            _btnReset.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnReset.Click += (_, _) => BindProfile(CenterProfile.CreateDefault());

            _btnClose.Name = "btnCloseSettings";
            _btnClose.Text = "Đóng";
            _btnClose.Location = new Point(594, 570);
            _btnClose.Size = new Size(110, 38);
            _btnClose.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnClose.DialogResult = DialogResult.Cancel;
            _btnClose.Click += (_, _) => Close();

            Controls.AddRange(new Control[] { grpBrand, grpPayment, grpPolicy, _lblPreview, _btnSave, _btnReset, _btnClose });

            _txtCenterName.TextChanged += (_, _) => UpdatePreview();
            _txtBranchName.TextChanged += (_, _) => UpdatePreview();
            _txtBankAccount.TextChanged += (_, _) => UpdatePreview();
            _nudStartHour.ValueChanged += (_, _) => UpdatePreview();
            _nudEndHour.ValueChanged += (_, _) => UpdatePreview();
            _nudDiscount.ValueChanged += (_, _) => UpdatePreview();

            AcceptButton = _btnSave;
            CancelButton = _btnClose;
        }

        private static void AddField(GroupBox parent, string labelText, TextBox tb, string name, int x, int y, int width)
        {
            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(x, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F)
            };
            tb.Name = name;
            tb.Location = new Point(x, y + 20);
            tb.Size = new Size(width, 24);
            tb.Font = new Font("Segoe UI", 9F);
            parent.Controls.Add(lbl);
            parent.Controls.Add(tb);
        }

        private void BindProfile(CenterProfile profile)
        {
            _txtCenterName.Text = profile.CenterName;
            _txtBranchName.Text = profile.BranchName;
            _txtAddress.Text = profile.Address;
            _txtHotline.Text = profile.Hotline;

            int bankIndex = -1;
            for (int i = 0; i < _cboBank.Items.Count; i++)
            {
                if (_cboBank.Items[i] is VietnamBankOption opt &&
                    string.Equals(opt.Bin, profile.BankBin, StringComparison.Ordinal))
                {
                    bankIndex = i;
                    break;
                }
            }
            if (bankIndex >= 0) _cboBank.SelectedIndex = bankIndex;
            else if (_cboBank.Items.Count > 0) _cboBank.SelectedIndex = 0;

            _txtBankBin.Text = profile.BankBin;
            _txtBankAccount.Text = profile.BankAccountNumber;
            _txtBankAccountName.Text = profile.BankAccountName;
            _txtZaloUrl.Text = profile.ZaloGroupUrl;
            _txtFanpageUrl.Text = profile.FanpageUrl;

            _nudVat.Value = Math.Clamp(profile.DefaultVatPercent, _nudVat.Minimum, _nudVat.Maximum);
            _chkHappyHour.Checked = profile.HappyHourEnabled;
            _nudStartHour.Value = Math.Clamp(profile.HappyHourStartHour, 0, 23);
            _nudEndHour.Value = Math.Clamp(profile.HappyHourEndHour, 0, 23);
            _nudDiscount.Value = Math.Clamp(profile.HappyHourDiscountPercent, 0, 90);

            _nudStartHour.Enabled = _chkHappyHour.Checked;
            _nudEndHour.Enabled = _chkHappyHour.Checked;
            _nudDiscount.Enabled = _chkHappyHour.Checked;

            UpdatePreview();
        }

        private CenterProfile BuildProfileFromInputs()
        {
            string selectedBankName = _cboBank.SelectedItem is VietnamBankOption opt
                ? opt.ShortName
                : CenterProfileService.VietnamBanks.FirstOrDefault(b => b.Bin == _txtBankBin.Text.Trim())?.ShortName ?? "Ngân hàng";

            return new CenterProfile
            {
                CenterName = _txtCenterName.Text.Trim(),
                BranchName = _txtBranchName.Text.Trim(),
                Address = _txtAddress.Text.Trim(),
                Hotline = _txtHotline.Text.Trim(),
                BankBin = _txtBankBin.Text.Trim(),
                BankName = selectedBankName,
                BankAccountNumber = _txtBankAccount.Text.Trim(),
                BankAccountName = _txtBankAccountName.Text.Trim(),
                ZaloGroupUrl = _txtZaloUrl.Text.Trim(),
                FanpageUrl = _txtFanpageUrl.Text.Trim(),
                DefaultVatPercent = _nudVat.Value,
                HappyHourEnabled = _chkHappyHour.Checked,
                HappyHourStartHour = (int)_nudStartHour.Value,
                HappyHourEndHour = (int)_nudEndHour.Value,
                HappyHourDiscountPercent = _nudDiscount.Value
            };
        }

        private void UpdatePreview()
        {
            var p = BuildProfileFromInputs();
            string bankText = string.IsNullOrWhiteSpace(p.BankAccountNumber)
                ? "Chưa cấu hình STK"
                : $"{p.BankName} {p.BankAccountNumber}";
            _lblPreview.Text = $"Xem trước tiêu đề hóa đơn: {p.ReceiptHeader}  |  VietQR: {bankText}  |  {p.HappyHourSummary}";
        }

        public bool TrySaveFromUi(out string message)
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                message = "Chỉ Quản trị viên (Admin) mới có quyền lưu cấu hình quán.";
                return false;
            }

            var profile = BuildProfileFromInputs();
            if (!CenterProfileService.Save(profile, out message))
                return false;

            IsSaved = true;
            return true;
        }

        private void SaveProfile()
        {
            if (!TrySaveFromUi(out string note))
            {
                MessageBox.Show(this, note, "Kiểm tra cấu hình", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string info = string.IsNullOrWhiteSpace(note)
                ? "Đã lưu cấu hình phòng máy vào SQL Server! Toàn bộ giao diện, hóa đơn, VietQR và Trợ lý AI đã được cập nhật."
                : note;

            MessageBox.Show(this, info, "Lưu cấu hình thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
