using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem
{
    public class FormSqlConfigDialog : Form
    {
        private readonly string? _customConfigPath;

        private Panel pnlHeader = null!;
        private Label lblTitle = null!;
        private Label lblSubtitle = null!;

        private Panel pnlCard = null!;
        private Label lblServer = null!;
        private TextBox txtServer = null!;
        private Label lblPresets = null!;
        private Button btnPresetSqlExpress = null!;
        private Button btnPresetLocalDot = null!;
        private Button btnPresetLocalDb = null!;

        private Label lblDatabase = null!;
        private TextBox txtDatabase = null!;

        private CheckBox chkIntegratedSecurity = null!;
        private Label lblUserId = null!;
        private TextBox txtUserId = null!;
        private Label lblPassword = null!;
        private TextBox txtPassword = null!;

        private Label lblStatus = null!;

        private Button btnTestConnection = null!;
        private Button btnSave = null!;
        private Button btnResetDefault = null!;
        private Button btnClose = null!;

        public bool ConfigurationChanged { get; private set; }
        public string? SavedConnectionString { get; private set; }

        public FormSqlConfigDialog() : this(null)
        {
        }

        public FormSqlConfigDialog(string? customConfigPath)
        {
            _customConfigPath = customConfigPath;
            InitializeUi();
            WireEvents();
            LoadCurrentSettings();
        }

        private void InitializeUi()
        {
            SuspendLayout();

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = UiThemeHelper.CanvasLight;
            ClientSize = new Size(520, 445);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FormSqlConfigDialog";
            StartPosition = FormStartPosition.CenterParent;
            Text = "Cấu hình kết nối SQL Server - Master Game";

            // Top dark header
            pnlHeader = new Panel
            {
                Name = "pnlHeader",
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = UiThemeHelper.HeaderDark
            };

            lblTitle = new Label
            {
                Name = "lblTitle",
                Text = "CẤU HÌNH KẾT NỐI SQL SERVER",
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(20, 12)
            };

            lblSubtitle = new Label
            {
                Name = "lblSubtitle",
                Text = "Tùy chỉnh máy chủ SQL phòng máy hoặc chạy ở chế độ Demo Offline",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = UiThemeHelper.AccentSky,
                AutoSize = true,
                Location = new Point(20, 40)
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);

            // Main white card
            pnlCard = new Panel
            {
                Name = "pnlCard",
                BackColor = UiThemeHelper.SurfaceWhite,
                Location = new Point(20, 84),
                Size = new Size(480, 290)
            };
            pnlCard.Paint += (s, e) =>
            {
                using var pen = new Pen(UiThemeHelper.BorderLight, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, pnlCard.Width - 1, pnlCard.Height - 1);
            };

            lblServer = new Label
            {
                Name = "lblServer",
                Text = "Máy chủ SQL (Server Name):",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = UiThemeHelper.TextPrimary,
                AutoSize = true,
                Location = new Point(20, 14)
            };

            txtServer = new TextBox
            {
                Name = "txtServer",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point),
                BackColor = UiThemeHelper.SurfaceMuted,
                ForeColor = UiThemeHelper.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(20, 35),
                Size = new Size(440, 25),
                PlaceholderText = @"Ví dụ: .\SQLEXPRESS hoặc (localdb)\MSSQLLocalDB",
                TabIndex = 0
            };

            lblPresets = new Label
            {
                Name = "lblPresets",
                Text = "Chọn nhanh:",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = UiThemeHelper.TextSecondary,
                AutoSize = true,
                Location = new Point(20, 69)
            };

            btnPresetSqlExpress = new Button
            {
                Name = "btnPresetSqlExpress",
                Text = @".\SQLEXPRESS",
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(100, 64),
                Size = new Size(110, 26),
                TabIndex = 1
            };
            UiThemeHelper.StyleSecondaryButton(btnPresetSqlExpress);

            btnPresetLocalDot = new Button
            {
                Name = "btnPresetLocalDot",
                Text = ".",
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(218, 64),
                Size = new Size(52, 26),
                TabIndex = 2
            };
            UiThemeHelper.StyleSecondaryButton(btnPresetLocalDot);

            btnPresetLocalDb = new Button
            {
                Name = "btnPresetLocalDb",
                Text = @"(localdb)\MSSQLLocalDB",
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(278, 64),
                Size = new Size(182, 26),
                TabIndex = 3
            };
            UiThemeHelper.StyleSecondaryButton(btnPresetLocalDb);

            lblDatabase = new Label
            {
                Name = "lblDatabase",
                Text = "Cơ sở dữ liệu (Database):",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = UiThemeHelper.TextPrimary,
                AutoSize = true,
                Location = new Point(20, 102)
            };

            txtDatabase = new TextBox
            {
                Name = "txtDatabase",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point),
                BackColor = UiThemeHelper.SurfaceMuted,
                ForeColor = UiThemeHelper.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(20, 123),
                Size = new Size(440, 25),
                PlaceholderText = "GamingCenterDB",
                TabIndex = 4
            };

            chkIntegratedSecurity = new CheckBox
            {
                Name = "chkIntegratedSecurity",
                Text = "Sử dụng Windows Authentication (Integrated Security)",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = UiThemeHelper.TextPrimary,
                AutoSize = true,
                Location = new Point(20, 158),
                Checked = true,
                TabIndex = 5
            };

            lblUserId = new Label
            {
                Name = "lblUserId",
                Text = "Tài khoản SQL (User ID):",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = UiThemeHelper.TextSecondary,
                AutoSize = true,
                Location = new Point(20, 186)
            };

            txtUserId = new TextBox
            {
                Name = "txtUserId",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point),
                BackColor = UiThemeHelper.SurfaceMuted,
                ForeColor = UiThemeHelper.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(20, 205),
                Size = new Size(212, 25),
                PlaceholderText = "Ví dụ: sa",
                TabIndex = 6
            };

            lblPassword = new Label
            {
                Name = "lblPassword",
                Text = "Mật khẩu SQL (Password):",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = UiThemeHelper.TextSecondary,
                AutoSize = true,
                Location = new Point(248, 186)
            };

            txtPassword = new TextBox
            {
                Name = "txtPassword",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point),
                BackColor = UiThemeHelper.SurfaceMuted,
                ForeColor = UiThemeHelper.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(248, 205),
                Size = new Size(212, 25),
                UseSystemPasswordChar = true,
                PlaceholderText = "Nhập mật khẩu SQL...",
                TabIndex = 7
            };

            lblStatus = new Label
            {
                Name = "lblStatus",
                Text = "Nhấn 'Kiểm tra kết nối' để xác nhận máy chủ SQL trước khi lưu.",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = UiThemeHelper.TextSecondary,
                BackColor = UiThemeHelper.SurfaceMuted,
                BorderStyle = BorderStyle.FixedSingle,
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 2, 8, 2),
                Location = new Point(20, 240),
                Size = new Size(440, 38)
            };

            pnlCard.Controls.Add(lblServer);
            pnlCard.Controls.Add(txtServer);
            pnlCard.Controls.Add(lblPresets);
            pnlCard.Controls.Add(btnPresetSqlExpress);
            pnlCard.Controls.Add(btnPresetLocalDot);
            pnlCard.Controls.Add(btnPresetLocalDb);
            pnlCard.Controls.Add(lblDatabase);
            pnlCard.Controls.Add(txtDatabase);
            pnlCard.Controls.Add(chkIntegratedSecurity);
            pnlCard.Controls.Add(lblUserId);
            pnlCard.Controls.Add(txtUserId);
            pnlCard.Controls.Add(lblPassword);
            pnlCard.Controls.Add(txtPassword);
            pnlCard.Controls.Add(lblStatus);

            // Bottom action buttons
            btnTestConnection = new Button
            {
                Name = "btnTestConnection",
                Text = "Kiểm tra kết nối",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(20, 390),
                Size = new Size(128, 36),
                TabIndex = 8
            };
            UiThemeHelper.StyleSecondaryButton(btnTestConnection);

            btnSave = new Button
            {
                Name = "btnSave",
                Text = "Lưu cấu hình",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(156, 390),
                Size = new Size(114, 36),
                TabIndex = 9
            };
            UiThemeHelper.StylePrimaryButton(btnSave);

            btnResetDefault = new Button
            {
                Name = "btnResetDefault",
                Text = "Khôi phục mặc định",
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(278, 390),
                Size = new Size(138, 36),
                TabIndex = 10
            };
            UiThemeHelper.StyleSecondaryButton(btnResetDefault);

            btnClose = new Button
            {
                Name = "btnClose",
                Text = "Đóng",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(424, 390),
                Size = new Size(76, 36),
                TabIndex = 11
            };
            UiThemeHelper.StyleSecondaryButton(btnClose);

            Controls.Add(btnClose);
            Controls.Add(btnResetDefault);
            Controls.Add(btnSave);
            Controls.Add(btnTestConnection);
            Controls.Add(pnlCard);
            Controls.Add(pnlHeader);

            AcceptButton = btnSave;
            CancelButton = btnClose;

            ResumeLayout(false);
        }

        private void WireEvents()
        {
            btnPresetSqlExpress.Click += (s, e) => ApplyServerPreset(@".\SQLEXPRESS");
            btnPresetLocalDot.Click += (s, e) => ApplyServerPreset(".");
            btnPresetLocalDb.Click += (s, e) => ApplyServerPreset(@"(localdb)\MSSQLLocalDB");

            chkIntegratedSecurity.CheckedChanged += (s, e) => UpdateAuthFieldsState();

            btnTestConnection.Click += async (s, e) => await TestConnectionAsync();
            btnSave.Click += (s, e) => SaveSettings();
            btnResetDefault.Click += (s, e) => ResetToDefaults();
            btnClose.Click += (s, e) =>
            {
                DialogResult = ConfigurationChanged ? DialogResult.OK : DialogResult.Cancel;
                Close();
            };
        }

        private void ApplyServerPreset(string serverName)
        {
            txtServer.Text = serverName;
            SetStatus($"Đã chọn máy chủ '{serverName}'. Nhấn 'Kiểm tra kết nối' hoặc 'Lưu cấu hình'.", isError: false, isSuccess: false);
            txtServer.Focus();
            txtServer.SelectionStart = txtServer.Text.Length;
        }

        private void LoadCurrentSettings()
        {
            string activeConnStr = Database.LoadSavedConnectionString(_customConfigPath)
                ?? (_customConfigPath == null ? Database.GetConnectionString() : Database.DefaultConnectionString);

            PopulateFieldsFromConnectionString(activeConnStr);

            string? envOverride = Environment.GetEnvironmentVariable(Database.EnvVarName);
            if (_customConfigPath == null && !string.IsNullOrWhiteSpace(envOverride))
            {
                SetStatus($"Đang ưu tiên biến môi trường {Database.EnvVarName}.", isError: false, isSuccess: false);
            }
            else
            {
                SetStatus("Nhấn 'Kiểm tra kết nối' để xác nhận máy chủ SQL trước khi lưu.", isError: false, isSuccess: false);
            }
        }

        private void PopulateFieldsFromConnectionString(string connStr)
        {
            try
            {
                var builder = new SqlConnectionStringBuilder(connStr);
                txtServer.Text = string.IsNullOrWhiteSpace(builder.DataSource) ? Database.DefaultServer : builder.DataSource;
                txtDatabase.Text = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? Database.DefaultDatabase : builder.InitialCatalog;
                chkIntegratedSecurity.Checked = builder.IntegratedSecurity;
                txtUserId.Text = builder.UserID ?? string.Empty;
                txtPassword.Text = builder.Password ?? string.Empty;
            }
            catch
            {
                txtServer.Text = Database.DefaultServer;
                txtDatabase.Text = Database.DefaultDatabase;
                chkIntegratedSecurity.Checked = true;
                txtUserId.Text = string.Empty;
                txtPassword.Text = string.Empty;
            }

            UpdateAuthFieldsState();
        }

        private void UpdateAuthFieldsState()
        {
            bool useSqlAuth = !chkIntegratedSecurity.Checked;
            txtUserId.Enabled = useSqlAuth;
            txtPassword.Enabled = useSqlAuth;
            lblUserId.ForeColor = useSqlAuth ? UiThemeHelper.TextPrimary : UiThemeHelper.TextMuted;
            lblPassword.ForeColor = useSqlAuth ? UiThemeHelper.TextPrimary : UiThemeHelper.TextMuted;
        }

        public string BuildCurrentConnectionString()
        {
            return Database.BuildConnectionString(
                txtServer.Text,
                txtDatabase.Text,
                chkIntegratedSecurity.Checked,
                txtUserId.Text,
                txtPassword.Text,
                Database.DefaultTimeoutSeconds);
        }

        private async Task TestConnectionAsync()
        {
            string connStr;
            try
            {
                connStr = BuildCurrentConnectionString();
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message, isError: true, isSuccess: false);
                return;
            }

            SetActionButtonsEnabled(false);
            SetStatus("Đang kiểm tra kết nối tới máy chủ SQL...", isError: false, isSuccess: false);

            try
            {
                (bool ok, string msg) = await Task.Run(() =>
                {
                    bool connected = Database.TestConnection(connStr, out string detail);
                    return (connected, detail);
                });

                if (!IsDisposed)
                {
                    SetStatus(msg, isError: !ok, isSuccess: ok);
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    SetStatus($"Lỗi kiểm tra kết nối: {ex.Message}", isError: true, isSuccess: false);
                }
            }
            finally
            {
                if (!IsDisposed)
                {
                    SetActionButtonsEnabled(true);
                }
            }
        }

        private void SaveSettings()
        {
            try
            {
                string connStr = BuildCurrentConnectionString();
                Database.SaveConnectionString(connStr, _customConfigPath);
                SavedConnectionString = connStr;
                ConfigurationChanged = true;
                SetStatus("Đã lưu cấu hình kết nối SQL thành công.", isError: false, isSuccess: true);
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message, isError: true, isSuccess: false);
            }
        }

        private void ResetToDefaults()
        {
            try
            {
                Database.ResetToDefaultConnectionString(_customConfigPath);
                PopulateFieldsFromConnectionString(Database.DefaultConnectionString);
                SavedConnectionString = Database.DefaultConnectionString;
                ConfigurationChanged = true;
                SetStatus(@"Đã khôi phục cấu hình mặc định (.\SQLEXPRESS / GamingCenterDB).", isError: false, isSuccess: true);
            }
            catch (Exception ex)
            {
                SetStatus($"Không thể khôi phục mặc định: {ex.Message}", isError: true, isSuccess: false);
            }
        }

        private void SetActionButtonsEnabled(bool enabled)
        {
            btnTestConnection.Enabled = enabled;
            btnSave.Enabled = enabled;
            btnResetDefault.Enabled = enabled;
            btnPresetSqlExpress.Enabled = enabled;
            btnPresetLocalDot.Enabled = enabled;
            btnPresetLocalDb.Enabled = enabled;
        }

        private void SetStatus(string message, bool isError, bool isSuccess)
        {
            lblStatus.Text = message;
            if (isError)
            {
                lblStatus.ForeColor = UiThemeHelper.StatusMaintenance;
                lblStatus.BackColor = Color.FromArgb(254, 242, 242);
            }
            else if (isSuccess)
            {
                lblStatus.ForeColor = UiThemeHelper.StatusAvailable;
                lblStatus.BackColor = Color.FromArgb(240, 253, 244);
            }
            else
            {
                lblStatus.ForeColor = UiThemeHelper.TextSecondary;
                lblStatus.BackColor = UiThemeHelper.SurfaceMuted;
            }
        }
    }
}
