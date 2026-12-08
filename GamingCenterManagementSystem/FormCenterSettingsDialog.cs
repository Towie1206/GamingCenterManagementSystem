using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Admin Control Center &amp; Gaming Center Settings dialog (Admin only):
    /// Tab 1: Center branding, VietQR, community links, and VAT / Happy Hours policies.
    /// Tab 2: System &amp; Security Audit Log with filtering and Excel CSV export.
    /// Tab 3: Direct SQL Server Backup (.bak) and Restore (.bak) maintenance.
    /// </summary>
    public sealed class FormCenterSettingsDialog : Form
    {
        private sealed record AuditActionOption(string Value, string Display)
        {
            public override string ToString() => Display;
        }

        private readonly DBAuditLog _dbAudit;
        private readonly DatabaseMaintenanceService _dbMaintenance;

        private readonly TabControl _tabAdminCenter = new();
        private readonly TabPage _tabBranding = new();
        private readonly TabPage _tabAuditLog = new();
        private readonly TabPage _tabDatabaseBackup = new();

        // Tab 1: Branding & Policy (preserve exact control Names for automated tests)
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

        // Tab 2: Embedded Audit Log
        private readonly DateTimePicker _dtpAuditFrom = new();
        private readonly DateTimePicker _dtpAuditTo = new();
        private readonly TextBox _txtAuditActor = new();
        private readonly ComboBox _cboAuditAction = new();
        private readonly Button _btnAuditFilter = new();
        private readonly Button _btnAuditExport = new();
        private readonly Button _btnAuditFullScreen = new();
        private readonly Label _lblAuditCount = new();
        private readonly DataGridView _dgvAudit = new();
        private List<AuditLogEntry> _embeddedAuditLogs = new();

        // Tab 3: SQL Server Backup & Restore (.bak)
        private readonly Label _lblServerBackupInfo = new();
        private readonly TextBox _txtBackupPath = new();
        private readonly Button _btnBrowseBackup = new();
        private readonly Button _btnRunBackup = new();
        private readonly TextBox _txtRestorePath = new();
        private readonly Button _btnBrowseRestore = new();
        private readonly Button _btnVerifyBackup = new();
        private readonly Button _btnRunRestore = new();
        private readonly TextBox _txtMaintenanceLog = new();

        private string? _serverDefaultBackupDir;
        private bool _auditLoadedOnce;

        public bool IsSaved { get; private set; }

        public FormCenterSettingsDialog() : this(null, null)
        {
        }

        public FormCenterSettingsDialog(DBAuditLog? dbAudit, DatabaseMaintenanceService? dbMaintenance)
        {
            _dbAudit = dbAudit ?? new DBAuditLog();
            _dbMaintenance = dbMaintenance ?? new DatabaseMaintenanceService();

            InitializeLayout();
            UiThemeHelper.StyleSecondaryForm(this);
            UiThemeHelper.StylePrimaryButton(_btnSave);
            UiThemeHelper.StyleSecondaryButton(_btnReset);
            UiThemeHelper.StyleSecondaryButton(_btnClose);
            UiThemeHelper.StylePrimaryButton(_btnAuditFilter);
            UiThemeHelper.StylePrimaryButton(_btnAuditExport);
            UiThemeHelper.StyleSecondaryButton(_btnAuditFullScreen);
            UiThemeHelper.StyleSecondaryButton(_btnBrowseBackup);
            UiThemeHelper.StylePrimaryButton(_btnRunBackup);
            UiThemeHelper.StyleSecondaryButton(_btnBrowseRestore);
            UiThemeHelper.StyleSecondaryButton(_btnVerifyBackup);

            BindProfile(CenterProfileService.Current);
            InitializeBackupDefaults();

            Load += (_, _) =>
            {
                if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
                {
                    MessageBox.Show(
                        this,
                        "Only Administrators (Admin) can configure center branding, view Audit Logs, and run Database Backup/Restore.",
                        "Access Restricted",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
        }

        private void InitializeLayout()
        {
            Text = "System Administration, Branding & Database Backup (Admin)";
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 680);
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
                Text = "ADMIN CONTROL CENTER",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(18, 10)
            };
            var lblSub = new Label
            {
                Text = "Center Branding & VietQR / Happy Hours  |  Security Audit Log  |  SQL Server Backup & Restore (.bak)",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(19, 36)
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);
            Controls.Add(pnlHeader);

            _tabAdminCenter.Name = "tabAdminCenter";
            _tabAdminCenter.Location = new Point(12, 72);
            _tabAdminCenter.Size = new Size(776, 554);
            _tabAdminCenter.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

            _tabBranding.Name = "tabBrandingPolicy";
            _tabBranding.Text = "Branding & Policies";
            _tabBranding.BackColor = UiThemeHelper.CanvasLight;

            _tabAuditLog.Name = "tabAuditLog";
            _tabAuditLog.Text = "System Audit Log";
            _tabAuditLog.BackColor = UiThemeHelper.CanvasLight;

            _tabDatabaseBackup.Name = "tabDatabaseBackup";
            _tabDatabaseBackup.Text = "Database Backup & Restore (.bak)";
            _tabDatabaseBackup.BackColor = UiThemeHelper.CanvasLight;

            BuildBrandingTab();
            BuildAuditLogTab();
            BuildDatabaseBackupTab();

            _tabAdminCenter.TabPages.AddRange(new[] { _tabBranding, _tabAuditLog, _tabDatabaseBackup });
            _tabAdminCenter.SelectedIndexChanged += (_, _) =>
            {
                if (_tabAdminCenter.SelectedTab == _tabAuditLog && !_auditLoadedOnce)
                {
                    _auditLoadedOnce = true;
                    ReloadEmbeddedAuditLogs();
                }
            };
            Controls.Add(_tabAdminCenter);

            // Bottom global action bar
            _btnSave.Name = "btnSaveSettings";
            _btnSave.Text = "Save Center Settings";
            _btnSave.Location = new Point(12, 634);
            _btnSave.Size = new Size(185, 36);
            _btnSave.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            _btnSave.Click += (_, _) => SaveProfile();

            _btnReset.Name = "btnResetSettings";
            _btnReset.Text = "Restore Defaults";
            _btnReset.Location = new Point(208, 634);
            _btnReset.Size = new Size(165, 36);
            _btnReset.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnReset.Click += (_, _) => BindProfile(CenterProfile.CreateDefault());

            _btnClose.Name = "btnCloseSettings";
            _btnClose.Text = "Close";
            _btnClose.Location = new Point(678, 634);
            _btnClose.Size = new Size(110, 36);
            _btnClose.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnClose.DialogResult = DialogResult.Cancel;
            _btnClose.Click += (_, _) => Close();

            Controls.AddRange(new Control[] { _btnSave, _btnReset, _btnClose });

            AcceptButton = _btnSave;
            CancelButton = _btnClose;
        }

        private void BuildBrandingTab()
        {
            // Group 1: Brand & Location
            var grpBrand = new GroupBox
            {
                Text = "1. Gaming Center & Branch Information",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(12, 10),
                Size = new Size(744, 142)
            };

            AddField(grpBrand, "Center Name (*):", _txtCenterName, "txtCenterName", 16, 28, 330);
            AddField(grpBrand, "Branch / Location Name:", _txtBranchName, "txtBranchName", 368, 28, 358);
            AddField(grpBrand, "Center Address:", _txtAddress, "txtAddress", 16, 82, 505);
            AddField(grpBrand, "Hotline:", _txtHotline, "txtHotline", 538, 82, 188);

            // Group 2: VietQR & Community Links
            var grpPayment = new GroupBox
            {
                Text = "2. VietQR Payment Account & Community Links",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(12, 160),
                Size = new Size(744, 196)
            };

            var lblBank = new Label { Text = "Bank:", Location = new Point(16, 28), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _cboBank.Name = "cboBank";
            _cboBank.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboBank.Location = new Point(16, 48);
            _cboBank.Size = new Size(216, 25);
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

            AddField(grpPayment, "BIN (6 digits):", _txtBankBin, "txtBankBin", 244, 28, 114);
            AddField(grpPayment, "Account Number:", _txtBankAccount, "txtBankAccount", 370, 28, 166);
            AddField(grpPayment, "Account Holder:", _txtBankAccountName, "txtBankAccountName", 548, 28, 178);
            AddField(grpPayment, "Zalo Group URL (Community QR):", _txtZaloUrl, "txtZaloUrl", 16, 84, 346);
            AddField(grpPayment, "Facebook Fanpage URL:", _txtFanpageUrl, "txtFanpageUrl", 378, 84, 348);

            var lblBankHint = new Label
            {
                Text = "All wallet top-up VietQR codes on client workstations and the cashier POS will be generated using the bank account above.",
                Font = new Font("Segoe UI", 8.25F, FontStyle.Italic),
                ForeColor = UiThemeHelper.TextSecondary,
                Location = new Point(16, 146),
                Size = new Size(710, 36)
            };
            grpPayment.Controls.Add(lblBankHint);

            // Group 3: VAT & Happy Hours
            var grpPolicy = new GroupBox
            {
                Text = "3. POS VAT Invoice & Dynamic Happy Hours Policy (System-Wide)",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(12, 364),
                Size = new Size(744, 96)
            };

            var lblVat = new Label { Text = "POS VAT (%):", Location = new Point(16, 30), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _nudVat.Name = "nudVat";
            _nudVat.Location = new Point(16, 52);
            _nudVat.Size = new Size(80, 24);
            _nudVat.DecimalPlaces = 1;
            _nudVat.Minimum = 0;
            _nudVat.Maximum = 20;
            _nudVat.Font = new Font("Segoe UI", 9F);

            _chkHappyHour.Name = "chkHappyHour";
            _chkHappyHour.Text = "Enable Happy Hours";
            _chkHappyHour.Location = new Point(132, 53);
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

            var lblStart = new Label { Text = "From (hour):", Location = new Point(325, 30), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _nudStartHour.Name = "nudStartHour";
            _nudStartHour.Location = new Point(325, 52);
            _nudStartHour.Size = new Size(80, 24);
            _nudStartHour.Minimum = 0;
            _nudStartHour.Maximum = 23;
            _nudStartHour.Font = new Font("Segoe UI", 9F);

            var lblEnd = new Label { Text = "To (hour):", Location = new Point(430, 30), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _nudEndHour.Name = "nudEndHour";
            _nudEndHour.Location = new Point(430, 52);
            _nudEndHour.Size = new Size(80, 24);
            _nudEndHour.Minimum = 0;
            _nudEndHour.Maximum = 23;
            _nudEndHour.Font = new Font("Segoe UI", 9F);

            var lblDisc = new Label { Text = "Discount (%):", Location = new Point(538, 30), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            _nudDiscount.Name = "nudDiscount";
            _nudDiscount.Location = new Point(538, 52);
            _nudDiscount.Size = new Size(88, 24);
            _nudDiscount.Minimum = 0;
            _nudDiscount.Maximum = 90;
            _nudDiscount.Font = new Font("Segoe UI", 9F);

            grpPolicy.Controls.AddRange(new Control[]
            {
                lblVat, _nudVat, _chkHappyHour, lblStart, _nudStartHour, lblEnd, _nudEndHour, lblDisc, _nudDiscount
            });

            _lblPreview.Name = "lblPreview";
            _lblPreview.Location = new Point(12, 468);
            _lblPreview.Size = new Size(744, 42);
            _lblPreview.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);
            _lblPreview.ForeColor = UiThemeHelper.AccentBlue;

            _tabBranding.Controls.AddRange(new Control[] { grpBrand, grpPayment, grpPolicy, _lblPreview });

            _txtCenterName.TextChanged += (_, _) => UpdatePreview();
            _txtBranchName.TextChanged += (_, _) => UpdatePreview();
            _txtBankAccount.TextChanged += (_, _) => UpdatePreview();
            _nudStartHour.ValueChanged += (_, _) => UpdatePreview();
            _nudEndHour.ValueChanged += (_, _) => UpdatePreview();
            _nudDiscount.ValueChanged += (_, _) => UpdatePreview();
        }

        private void BuildAuditLogTab()
        {
            var pnlFilter = new Panel
            {
                Dock = DockStyle.Top,
                Height = 96,
                BackColor = Color.White,
                Padding = new Padding(8)
            };

            var lblFrom = new Label { Text = "From:", Location = new Point(10, 14), AutoSize = true, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };
            _dtpAuditFrom.Name = "dtpAuditFrom";
            _dtpAuditFrom.Format = DateTimePickerFormat.Short;
            _dtpAuditFrom.Location = new Point(70, 10);
            _dtpAuditFrom.Size = new Size(108, 24);
            _dtpAuditFrom.Font = new Font("Segoe UI", 8.5F);
            _dtpAuditFrom.Value = DateTime.Today.AddDays(-7);

            var lblTo = new Label { Text = "To:", Location = new Point(188, 14), AutoSize = true, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };
            _dtpAuditTo.Name = "dtpAuditTo";
            _dtpAuditTo.Format = DateTimePickerFormat.Short;
            _dtpAuditTo.Location = new Point(224, 10);
            _dtpAuditTo.Size = new Size(108, 24);
            _dtpAuditTo.Font = new Font("Segoe UI", 8.5F);
            _dtpAuditTo.Value = DateTime.Today;

            var lblActor = new Label { Text = "Keyword:", Location = new Point(342, 14), AutoSize = true, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };
            _txtAuditActor.Name = "txtAuditActor";
            _txtAuditActor.Location = new Point(402, 10);
            _txtAuditActor.Size = new Size(146, 24);
            _txtAuditActor.Font = new Font("Segoe UI", 8.5F);
            _txtAuditActor.PlaceholderText = "staff / details...";

            var lblAction = new Label { Text = "Action:", Location = new Point(10, 48), AutoSize = true, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };
            _cboAuditAction.Name = "cboAuditAction";
            _cboAuditAction.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboAuditAction.Location = new Point(84, 44);
            _cboAuditAction.Size = new Size(216, 24);
            _cboAuditAction.Font = new Font("Segoe UI", 8.5F);
            _cboAuditAction.Items.Add(new AuditActionOption("All", "All actions"));
            foreach (string action in AuditActionType.All)
                _cboAuditAction.Items.Add(new AuditActionOption(action, AuditActionType.GetDisplayLabel(action)));
            _cboAuditAction.SelectedIndex = 0;

            _btnAuditFilter.Name = "btnAuditFilter";
            _btnAuditFilter.Text = "Filter Logs";
            _btnAuditFilter.Location = new Point(312, 42);
            _btnAuditFilter.Size = new Size(108, 28);
            _btnAuditFilter.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnAuditFilter.Click += (_, _) => ReloadEmbeddedAuditLogs();

            _btnAuditExport.Name = "btnAuditExport";
            _btnAuditExport.Text = "Export CSV";
            _btnAuditExport.Location = new Point(428, 42);
            _btnAuditExport.Size = new Size(104, 28);
            _btnAuditExport.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnAuditExport.Click += (_, _) => ExportEmbeddedAuditCsv();

            _btnAuditFullScreen.Name = "btnAuditFullScreen";
            _btnAuditFullScreen.Text = "Full Window";
            _btnAuditFullScreen.Location = new Point(540, 42);
            _btnAuditFullScreen.Size = new Size(124, 28);
            _btnAuditFullScreen.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnAuditFullScreen.Click += (_, _) =>
            {
                using var fullDlg = new FormAuditLogDialog(_dbAudit);
                fullDlg.ShowDialog(this);
                ReloadEmbeddedAuditLogs();
            };

            _lblAuditCount.Name = "lblAuditCount";
            _lblAuditCount.Location = new Point(10, 74);
            _lblAuditCount.Size = new Size(740, 18);
            _lblAuditCount.Font = new Font("Segoe UI", 8.25F, FontStyle.Italic);
            _lblAuditCount.ForeColor = UiThemeHelper.TextSecondary;
            _lblAuditCount.Text = "Click 'Filter Logs' to search sensitive system operations.";

            pnlFilter.Controls.AddRange(new Control[]
            {
                lblFrom, _dtpAuditFrom, lblTo, _dtpAuditTo, lblActor, _txtAuditActor,
                lblAction, _cboAuditAction, _btnAuditFilter, _btnAuditExport, _btnAuditFullScreen, _lblAuditCount
            });

            _dgvAudit.Name = "dgvEmbeddedAuditLog";
            _dgvAudit.Dock = DockStyle.Fill;
            _dgvAudit.ReadOnly = true;
            _dgvAudit.AllowUserToAddRows = false;
            _dgvAudit.AllowUserToDeleteRows = false;
            _dgvAudit.RowHeadersVisible = false;
            _dgvAudit.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvAudit.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _dgvAudit.BackgroundColor = Color.White;
            _dgvAudit.Font = new Font("Segoe UI", 8.5F);

            _tabAuditLog.Controls.Add(_dgvAudit);
            _tabAuditLog.Controls.Add(pnlFilter);
        }

        private void BuildDatabaseBackupTab()
        {
            _lblServerBackupInfo.Name = "lblServerBackupInfo";
            _lblServerBackupInfo.Location = new Point(12, 12);
            _lblServerBackupInfo.Size = new Size(744, 42);
            _lblServerBackupInfo.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            _lblServerBackupInfo.ForeColor = Color.FromArgb(15, 23, 42);

            // Group Backup
            var grpBackup = new GroupBox
            {
                Text = "1. SQL Server Database Backup (.bak)",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(12, 60),
                Size = new Size(744, 124)
            };

            var lblBakPath = new Label
            {
                Text = "Backup file path (.bak):",
                Location = new Point(14, 28),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F)
            };

            _txtBackupPath.Name = "txtBackupPath";
            _txtBackupPath.Location = new Point(14, 48);
            _txtBackupPath.Size = new Size(588, 24);
            _txtBackupPath.Font = new Font("Segoe UI", 9F);

            _btnBrowseBackup.Name = "btnBrowseBackup";
            _btnBrowseBackup.Text = "Browse...";
            _btnBrowseBackup.Location = new Point(610, 46);
            _btnBrowseBackup.Size = new Size(118, 28);
            _btnBrowseBackup.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnBrowseBackup.Click += (_, _) => BrowseBackupFile();

            _btnRunBackup.Name = "btnBackupDb";
            _btnRunBackup.Text = "Backup Database Now (.bak)";
            _btnRunBackup.Location = new Point(14, 82);
            _btnRunBackup.Size = new Size(216, 32);
            _btnRunBackup.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnRunBackup.Click += (_, _) => RunBackup();

            var lblBackupHint = new Label
            {
                Text = "Recommended: save to SQL Server's default Backup folder to avoid write permission errors (Error 3201).",
                Location = new Point(242, 86),
                Size = new Size(486, 28),
                Font = new Font("Segoe UI", 8.25F, FontStyle.Italic),
                ForeColor = UiThemeHelper.TextSecondary
            };

            grpBackup.Controls.AddRange(new Control[] { lblBakPath, _txtBackupPath, _btnBrowseBackup, _btnRunBackup, lblBackupHint });

            // Group Restore
            var grpRestore = new GroupBox
            {
                Text = "2. Verify & Restore Database (.bak)",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(12, 194),
                Size = new Size(744, 144)
            };

            var lblResPath = new Label
            {
                Text = "Backup file (.bak) to restore:",
                Location = new Point(14, 28),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F)
            };

            _txtRestorePath.Name = "txtRestorePath";
            _txtRestorePath.Location = new Point(14, 48);
            _txtRestorePath.Size = new Size(588, 24);
            _txtRestorePath.Font = new Font("Segoe UI", 9F);

            _btnBrowseRestore.Name = "btnBrowseRestore";
            _btnBrowseRestore.Text = "Select .bak...";
            _btnBrowseRestore.Location = new Point(610, 46);
            _btnBrowseRestore.Size = new Size(118, 28);
            _btnBrowseRestore.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnBrowseRestore.Click += (_, _) => BrowseRestoreFile();

            _btnVerifyBackup.Name = "btnVerifyBak";
            _btnVerifyBackup.Text = "Verify Integrity (.bak)";
            _btnVerifyBackup.Location = new Point(14, 82);
            _btnVerifyBackup.Size = new Size(192, 32);
            _btnVerifyBackup.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnVerifyBackup.Click += (_, _) => VerifyBackup();

            _btnRunRestore.Name = "btnRestoreDb";
            _btnRunRestore.Text = "Restore DB (Overwrite)";
            _btnRunRestore.Location = new Point(218, 82);
            _btnRunRestore.Size = new Size(204, 32);
            _btnRunRestore.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnRunRestore.BackColor = Color.FromArgb(185, 28, 28);
            _btnRunRestore.ForeColor = Color.White;
            _btnRunRestore.FlatStyle = FlatStyle.Flat;
            _btnRunRestore.FlatAppearance.BorderSize = 0;
            _btnRunRestore.UseVisualStyleBackColor = false;
            _btnRunRestore.Click += (_, _) => RunRestore();

            var lblRestoreWarn = new Label
            {
                Text = "Warning: Restoring will disconnect active sessions and overwrite all SQL Server data with the backup.",
                Location = new Point(14, 118),
                Size = new Size(714, 20),
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                ForeColor = Color.FromArgb(185, 28, 28)
            };

            grpRestore.Controls.AddRange(new Control[]
            {
                lblResPath, _txtRestorePath, _btnBrowseRestore, _btnVerifyBackup, _btnRunRestore, lblRestoreWarn
            });

            // Log output
            var lblLog = new Label
            {
                Text = "Database maintenance log:",
                Location = new Point(12, 346),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };

            _txtMaintenanceLog.Name = "txtMaintenanceLog";
            _txtMaintenanceLog.Location = new Point(12, 368);
            _txtMaintenanceLog.Size = new Size(744, 142);
            _txtMaintenanceLog.Multiline = true;
            _txtMaintenanceLog.ReadOnly = true;
            _txtMaintenanceLog.ScrollBars = ScrollBars.Vertical;
            _txtMaintenanceLog.BackColor = Color.FromArgb(15, 23, 42);
            _txtMaintenanceLog.ForeColor = Color.FromArgb(226, 232, 240);
            _txtMaintenanceLog.Font = new Font("Consolas", 9F);

            _tabDatabaseBackup.Controls.AddRange(new Control[]
            {
                _lblServerBackupInfo, grpBackup, grpRestore, lblLog, _txtMaintenanceLog
            });
        }

        private void InitializeBackupDefaults()
        {
            _serverDefaultBackupDir = _dbMaintenance.TryGetServerDefaultBackupDirectory();
            string defaultDir = !string.IsNullOrWhiteSpace(_serverDefaultBackupDir)
                ? _serverDefaultBackupDir
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "GamingCenterBackups");

            string fileName = $"{Database.DefaultDatabase}_{DateTime.Now:yyyyMMdd_HHmm}.bak";
            _txtBackupPath.Text = Path.Combine(defaultDir, fileName);

            _lblServerBackupInfo.Text = !string.IsNullOrWhiteSpace(_serverDefaultBackupDir)
                ? $"Connected DB: {Database.DefaultDatabase} | SQL Server Default Backup Folder:\n{_serverDefaultBackupDir}"
                : $"Target DB: {Database.DefaultDatabase} | Could not query SQL Server backup folder (check SQL service).";
        }

        private void AppendMaintenanceLog(string message)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
            _txtMaintenanceLog.AppendText(line);
        }

        private void BrowseBackupFile()
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Select destination for Database Backup (.bak)",
                Filter = "SQL Server Backup (*.bak)|*.bak",
                FileName = $"{Database.DefaultDatabase}_{DateTime.Now:yyyyMMdd_HHmm}.bak"
            };
            if (!string.IsNullOrWhiteSpace(_serverDefaultBackupDir) && Directory.Exists(_serverDefaultBackupDir))
                sfd.InitialDirectory = _serverDefaultBackupDir;

            if (sfd.ShowDialog(this) == DialogResult.OK)
                _txtBackupPath.Text = sfd.FileName;
        }

        private void BrowseRestoreFile()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select Database Backup (.bak) to restore",
                Filter = "SQL Server Backup (*.bak)|*.bak"
            };
            if (!string.IsNullOrWhiteSpace(_serverDefaultBackupDir) && Directory.Exists(_serverDefaultBackupDir))
                ofd.InitialDirectory = _serverDefaultBackupDir;

            if (ofd.ShowDialog(this) == DialogResult.OK)
                _txtRestorePath.Text = ofd.FileName;
        }

        private void RunBackup()
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                MessageBox.Show(this, "Only Admin can back up the database.", "Access Restricted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Cursor = Cursors.WaitCursor;
            try
            {
                bool ok = _dbMaintenance.BackupDatabase(_txtBackupPath.Text, out string msg);
                AppendMaintenanceLog(ok ? $"[OK] {msg.Replace("\n", " ")}" : $"[ERROR] {msg.Replace("\n", " ")}");
                MessageBox.Show(this, msg, ok ? "Database Backup Succeeded" : "Backup Failed",
                    MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                if (ok)
                {
                    _txtRestorePath.Text = _txtBackupPath.Text;
                    if (_auditLoadedOnce) ReloadEmbeddedAuditLogs();
                }
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void VerifyBackup()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                bool ok = _dbMaintenance.VerifyBackupFile(_txtRestorePath.Text, out string msg);
                AppendMaintenanceLog(ok ? $"[VERIFY OK] {msg}" : $"[VERIFY ERROR] {msg}");
                MessageBox.Show(this, msg, ok ? "Valid Backup File" : "Invalid Backup File",
                    MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void RunRestore()
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                MessageBox.Show(this, "Only Admin can restore the database.", "Access Restricted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string path = _txtRestorePath.Text.Trim();
            if (string.IsNullOrWhiteSpace(path))
            {
                MessageBox.Show(this, "Please select a backup file (.bak) to restore.", "Missing Backup File", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var confirm1 = MessageBox.Show(
                this,
                $"YOU ARE ABOUT TO RESTORE THE ENTIRE DATABASE FROM:\n{path}\n\n" +
                "All data created after this backup will be permanently overwritten. Are you sure you want to continue?",
                "Confirm Database Restore (Step 1/2)",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm1 != DialogResult.Yes)
                return;

            var confirm2 = MessageBox.Show(
                this,
                "Final confirmation: Close all active SQL connections and overwrite the database now?",
                "Confirm Database Restore (Step 2/2)",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Exclamation);
            if (confirm2 != DialogResult.Yes)
                return;

            Cursor = Cursors.WaitCursor;
            try
            {
                bool ok = _dbMaintenance.RestoreDatabase(path, out string msg);
                AppendMaintenanceLog(ok ? $"[RESTORE OK] {msg.Replace("\n", " ")}" : $"[RESTORE ERROR] {msg.Replace("\n", " ")}");
                MessageBox.Show(this, msg, ok ? "Database Restore Succeeded" : "Restore Failed",
                    MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                if (ok && _auditLoadedOnce)
                    ReloadEmbeddedAuditLogs();
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        public void ReloadEmbeddedAuditLogs()
        {
            try
            {
                DateTime from = _dtpAuditFrom.Value.Date;
                DateTime to = _dtpAuditTo.Value.Date;
                if (from > to)
                {
                    MessageBox.Show(this, "Start date cannot be later than end date.", "Invalid Date Filter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string? action = _cboAuditAction.SelectedItem is AuditActionOption opt && opt.Value != "All" ? opt.Value : null;
                _embeddedAuditLogs = _dbAudit.QueryLogs(from, to, _txtAuditActor.Text.Trim(), action, null, maxRows: 300);

                _dgvAudit.DataSource = _embeddedAuditLogs.Select(x => new
                {
                    ThoiGian = x.CreatedAt.ToString("dd/MM/yyyy HH:mm:ss"),
                    NhanVien = $"{x.ActorUsername} ({x.ActorRole})",
                    HanhDong = AuditActionType.GetDisplayLabel(x.ActionType),
                    MucDo = x.Severity,
                    ChiTiet = x.Details
                }).ToList();

                if (_dgvAudit.Columns["ThoiGian"] is DataGridViewColumn cTime) { cTime.HeaderText = "Timestamp"; cTime.FillWeight = 95; }
                if (_dgvAudit.Columns["NhanVien"] is DataGridViewColumn cActor) { cActor.HeaderText = "Actor"; cActor.FillWeight = 95; }
                if (_dgvAudit.Columns["HanhDong"] is DataGridViewColumn cAct) { cAct.HeaderText = "Action"; cAct.FillWeight = 115; }
                if (_dgvAudit.Columns["MucDo"] is DataGridViewColumn cSev) { cSev.HeaderText = "Severity"; cSev.FillWeight = 55; }
                if (_dgvAudit.Columns["ChiTiet"] is DataGridViewColumn cDet) { cDet.HeaderText = "Details"; cDet.FillWeight = 220; }

                int criticals = _embeddedAuditLogs.Count(x => string.Equals(x.Severity, "Critical", StringComparison.OrdinalIgnoreCase));
                int warnings = _embeddedAuditLogs.Count(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase));
                _lblAuditCount.Text = $"Found {_embeddedAuditLogs.Count:N0} records | Critical: {criticals} | Warning: {warnings}";
            }
            catch (Exception ex)
            {
                _lblAuditCount.Text = $"Error loading audit logs: {ex.Message}";
            }
        }

        private void ExportEmbeddedAuditCsv()
        {
            if (_embeddedAuditLogs.Count == 0)
            {
                ReloadEmbeddedAuditLogs();
                if (_embeddedAuditLogs.Count == 0)
                {
                    MessageBox.Show(this, "No audit log records available to export.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }

            using var sfd = new SaveFileDialog
            {
                Title = "Export System Audit Log to Excel CSV",
                Filter = "Excel CSV (UTF-8) (*.csv)|*.csv",
                FileName = $"AuditLog_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK)
                return;

            string csv = DBAuditLog.ExportToCsv(_embeddedAuditLogs);
            File.WriteAllText(sfd.FileName, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            MessageBox.Show(this, $"Exported {_embeddedAuditLogs.Count:N0} audit log records to:\n{sfd.FileName}", "CSV Export Succeeded", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                : CenterProfileService.VietnamBanks.FirstOrDefault(b => b.Bin == _txtBankBin.Text.Trim())?.ShortName ?? "Bank";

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
                ? "Not configured"
                : $"{p.BankName} {p.BankAccountNumber}";
            _lblPreview.Text = $"Receipt header preview: {p.ReceiptHeader}  |  VietQR: {bankText}  |  {p.HappyHourSummary}";
        }

        public bool TrySaveFromUi(out string message)
        {
            if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.IsAdmin)
            {
                message = "Only Administrators (Admin) can save center settings.";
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
                MessageBox.Show(this, note, "Settings Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string info = string.IsNullOrWhiteSpace(note)
                ? "Center settings saved to SQL Server! Branding, receipts, VietQR, Happy Hours, and AI Advisor have been updated."
                : note;

            MessageBox.Show(this, info, "Settings Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
