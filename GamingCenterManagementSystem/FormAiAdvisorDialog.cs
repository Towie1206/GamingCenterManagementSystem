using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// AI Operations Advisor dialog integrating Google Gemini REST API with a built-in Local Analytics Engine fallback.
    /// </summary>
    public sealed class FormAiAdvisorDialog : Form
    {
        private readonly CyberAiAdvisorService _aiService;
        private readonly DBStation _dbStation;
        private readonly DBBilling _dbBilling;
        private readonly DBUser _dbUser;
        private readonly DBTournament _dbTournament;
        private readonly List<(string Role, string Text)> _history = new();
        private CyberCenterSnapshot _snapshot;
        private bool _isBusy;

        private readonly Label _lblModeBadge = new();
        private readonly Label _lblSnapshotSummary = new();
        private readonly TextBox _txtApiKey = new();
        private readonly ComboBox _cboModel = new();
        private readonly Button _btnSaveConfig = new();
        private readonly Button _btnRefreshSnapshot = new();
        private readonly RichTextBox _rtbConversation = new();
        private readonly TextBox _txtPrompt = new();
        private readonly Button _btnSend = new();
        private readonly Button _btnExport = new();
        private readonly Button _btnClear = new();
        private readonly Label _lblStatus = new();
        private readonly List<Button> _quickPromptButtons = new();

        public FormAiAdvisorDialog()
            : this(new CyberAiAdvisorService(), new DBStation(), new DBBilling(), new DBUser(), new DBTournament())
        {
        }

        public FormAiAdvisorDialog(
            CyberAiAdvisorService aiService,
            DBStation dbStation,
            DBBilling dbBilling,
            DBUser dbUser,
            DBTournament dbTournament)
        {
            _aiService = aiService ?? throw new ArgumentNullException(nameof(aiService));
            _dbStation = dbStation ?? throw new ArgumentNullException(nameof(dbStation));
            _dbBilling = dbBilling ?? throw new ArgumentNullException(nameof(dbBilling));
            _dbUser = dbUser ?? throw new ArgumentNullException(nameof(dbUser));
            _dbTournament = dbTournament ?? throw new ArgumentNullException(nameof(dbTournament));

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Text = $"AI Operations Advisor - {CenterProfileService.Current.DisplayCenterName} (Gemini API)";
            ClientSize = new Size(1060, 690);
            MinimumSize = new Size(920, 620);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiThemeHelper.CanvasLight;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);

            _snapshot = CyberAiAdvisorService.CaptureLiveSnapshot(_dbStation, _dbBilling, _dbUser, _dbTournament);

            BuildLayout();
            UiThemeHelper.ApplyAppIcon(this);
            UiThemeHelper.DisableMnemonics(this);
            LoadSavedSettings();
            RenderSnapshotSummary();
            AppendWelcomeMessage();
        }

        private void BuildLayout()
        {
            // 1. Header
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = UiThemeHelper.HeaderDark,
                Padding = new Padding(18, 10, 18, 10)
            };

            var lblTitle = new Label
            {
                Text = $"AI OPERATIONS ADVISOR - {CenterProfileService.Current.DisplayCenterName.ToUpperInvariant()}",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(18, 10)
            };

            var lblSub = new Label
            {
                Text = "Google Gemini REST API  |  Revenue analytics, station occupancy, Happy Hours & F&B stock",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(18, 38)
            };

            _lblModeBadge.AutoSize = true;
            _lblModeBadge.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _lblModeBadge.ForeColor = Color.White;
            _lblModeBadge.Padding = new Padding(10, 5, 10, 5);
            _lblModeBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _lblModeBadge.Location = new Point(pnlHeader.Width - 230, 20);

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);
            pnlHeader.Controls.Add(_lblModeBadge);

            // 2. Left Sidebar (Snapshot + Quick Prompts + API Settings)
            var pnlLeft = new Panel
            {
                Dock = DockStyle.Left,
                Width = 325,
                BackColor = UiThemeHelper.CanvasLight,
                Padding = new Padding(12, 10, 8, 12),
                AutoScroll = true
            };

            // 2a. Live Snapshot Group
            var grpSnapshot = new GroupBox
            {
                Text = "Live SQL Server Snapshot",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                BackColor = UiThemeHelper.SurfaceWhite,
                Location = new Point(12, 10),
                Size = new Size(295, 182)
            };

            _lblSnapshotSummary.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            _lblSnapshotSummary.ForeColor = UiThemeHelper.TextPrimary;
            _lblSnapshotSummary.Location = new Point(10, 22);
            _lblSnapshotSummary.Size = new Size(275, 118);

            _btnRefreshSnapshot.Text = "Refresh Live Metrics";
            _btnRefreshSnapshot.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            UiThemeHelper.StyleSecondaryButton(_btnRefreshSnapshot);
            _btnRefreshSnapshot.Location = new Point(10, 144);
            _btnRefreshSnapshot.Size = new Size(275, 28);
            _btnRefreshSnapshot.Click += (s, e) => RefreshSnapshot();

            grpSnapshot.Controls.Add(_lblSnapshotSummary);
            grpSnapshot.Controls.Add(_btnRefreshSnapshot);

            // 2b. Quick Prompts Group
            var grpQuick = new GroupBox
            {
                Text = "Quick Analysis Prompts (1-Click)",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                BackColor = UiThemeHelper.SurfaceWhite,
                Location = new Point(12, 200),
                Size = new Size(295, 214)
            };

            int qY = 24;
            foreach (var (label, prompt) in CyberAiAdvisorService.QuickPrompts)
            {
                string capturedPrompt = prompt;
                string cleanLabel = label.Length > 2 && !char.IsLetterOrDigit(label[0]) ? label.Substring(label.IndexOf(' ') + 1) : label;
                var btnQuick = new Button
                {
                    Text = cleanLabel,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                    BackColor = UiThemeHelper.SurfaceMuted,
                    ForeColor = UiThemeHelper.AccentBlue,
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Location = new Point(10, qY),
                    Size = new Size(275, 32),
                    Padding = new Padding(8, 0, 4, 0)
                };
                btnQuick.FlatAppearance.BorderColor = UiThemeHelper.BorderLight;
                btnQuick.Click += async (s, e) => await SendPromptAsync(capturedPrompt);
                grpQuick.Controls.Add(btnQuick);
                _quickPromptButtons.Add(btnQuick);
                qY += 36;
            }

            // 2c. Gemini API Configuration Group
            var grpConfig = new GroupBox
            {
                Text = "Google Gemini API Settings",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                BackColor = UiThemeHelper.SurfaceWhite,
                Location = new Point(12, 422),
                Size = new Size(295, 174)
            };

            var lblKey = new Label
            {
                Text = "Gemini API Key (blank = Offline Mode):",
                Font = new Font("Segoe UI", 8.2F, FontStyle.Regular),
                ForeColor = UiThemeHelper.TextSecondary,
                Location = new Point(10, 22),
                AutoSize = true
            };

            _txtApiKey.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            _txtApiKey.UseSystemPasswordChar = true;
            _txtApiKey.PlaceholderText = "Paste AIza... key (saved locally in %AppData%)";
            _txtApiKey.Location = new Point(10, 42);
            _txtApiKey.Size = new Size(275, 23);

            var lblModel = new Label
            {
                Text = "Gemini Model:",
                Font = new Font("Segoe UI", 8.2F, FontStyle.Regular),
                ForeColor = UiThemeHelper.TextSecondary,
                Location = new Point(10, 72),
                AutoSize = true
            };

            _cboModel.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboModel.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            _cboModel.Location = new Point(10, 91);
            _cboModel.Size = new Size(168, 23);
            foreach (var m in CyberAiAdvisorService.SupportedModels)
            {
                _cboModel.Items.Add(m);
            }
            _cboModel.SelectedIndex = 0;

            _btnSaveConfig.Text = "Save Key";
            _btnSaveConfig.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            UiThemeHelper.StylePrimaryButton(_btnSaveConfig);
            _btnSaveConfig.Location = new Point(186, 89);
            _btnSaveConfig.Size = new Size(99, 27);
            _btnSaveConfig.Click += (s, e) => SaveConfigFromUi();

            var lblKeyHint = new Label
            {
                Text = "Get a free key at aistudio.google.com.\nSaved locally on this PC only; never pushed to Git.",
                Font = new Font("Segoe UI", 7.8F, FontStyle.Italic),
                ForeColor = UiThemeHelper.TextSecondary,
                Location = new Point(10, 124),
                Size = new Size(275, 38)
            };

            grpConfig.Controls.Add(lblKey);
            grpConfig.Controls.Add(_txtApiKey);
            grpConfig.Controls.Add(lblModel);
            grpConfig.Controls.Add(_cboModel);
            grpConfig.Controls.Add(_btnSaveConfig);
            grpConfig.Controls.Add(lblKeyHint);

            pnlLeft.Controls.Add(grpSnapshot);
            pnlLeft.Controls.Add(grpQuick);
            pnlLeft.Controls.Add(grpConfig);

            // 3. Main Right Chat Panel
            var pnlMain = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(6, 10, 12, 12),
                BackColor = UiThemeHelper.CanvasLight
            };

            var pnlCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(12)
            };

            var pnlTopActions = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = UiThemeHelper.SurfaceWhite
            };

            var lblChatHeader = new Label
            {
                Text = "Operations & Business Advisory Chat",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                AutoSize = true,
                Location = new Point(0, 6)
            };

            _btnExport.Text = "Export Report (.txt)";
            _btnExport.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            UiThemeHelper.StyleSecondaryButton(_btnExport);
            _btnExport.Dock = DockStyle.Right;
            _btnExport.Width = 138;
            _btnExport.Click += (s, e) => ExportConversation();

            _btnClear.Text = "Clear Chat";
            _btnClear.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            UiThemeHelper.StyleSecondaryButton(_btnClear);
            _btnClear.ForeColor = UiThemeHelper.StatusMaintenance;
            _btnClear.Dock = DockStyle.Right;
            _btnClear.Width = 86;
            _btnClear.Click += (s, e) =>
            {
                _history.Clear();
                _rtbConversation.Clear();
                AppendWelcomeMessage();
            };

            pnlTopActions.Controls.Add(lblChatHeader);
            pnlTopActions.Controls.Add(_btnClear);
            pnlTopActions.Controls.Add(_btnExport);

            _rtbConversation.Dock = DockStyle.Fill;
            _rtbConversation.ReadOnly = true;
            _rtbConversation.BackColor = Color.FromArgb(248, 250, 252);
            _rtbConversation.BorderStyle = BorderStyle.FixedSingle;
            _rtbConversation.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            _rtbConversation.ForeColor = UiThemeHelper.TextPrimary;
            _rtbConversation.ScrollBars = RichTextBoxScrollBars.Vertical;

            var pnlInput = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 96,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(0, 8, 0, 0)
            };

            _lblStatus.Dock = DockStyle.Top;
            _lblStatus.Height = 20;
            _lblStatus.Font = new Font("Segoe UI", 8.2F, FontStyle.Italic);
            _lblStatus.ForeColor = UiThemeHelper.TextSecondary;
            _lblStatus.Text = "Ready for your question (Enter to send, Shift+Enter for new line).";

            var pnlPromptRow = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 4, 0, 0)
            };

            _txtPrompt.Dock = DockStyle.Fill;
            _txtPrompt.Multiline = true;
            _txtPrompt.ScrollBars = ScrollBars.Vertical;
            _txtPrompt.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            _txtPrompt.PlaceholderText = "Ask the AI Advisor about revenue, occupancy, Happy Hours, F&B stock, or tournament plans...";
            _txtPrompt.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true;
                    await SendPromptAsync(_txtPrompt.Text);
                }
            };

            _btnSend.Dock = DockStyle.Right;
            _btnSend.Width = 118;
            _btnSend.Text = "Ask AI";
            _btnSend.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            UiThemeHelper.StylePrimaryButton(_btnSend);
            _btnSend.Click += async (s, e) => await SendPromptAsync(_txtPrompt.Text);

            pnlPromptRow.Controls.Add(_txtPrompt);
            pnlPromptRow.Controls.Add(_btnSend);

            pnlInput.Controls.Add(pnlPromptRow);
            pnlInput.Controls.Add(_lblStatus);

            pnlCard.Controls.Add(_rtbConversation);
            pnlCard.Controls.Add(pnlTopActions);
            pnlCard.Controls.Add(pnlInput);
            pnlMain.Controls.Add(pnlCard);

            Controls.Add(pnlMain);
            Controls.Add(pnlLeft);
            Controls.Add(pnlHeader);

            pnlHeader.SizeChanged += (s, e) => PositionModeBadge(pnlHeader);
            PositionModeBadge(pnlHeader);
        }

        private void PositionModeBadge(Panel pnlHeader)
        {
            _lblModeBadge.Location = new Point(
                Math.Max(460, pnlHeader.ClientSize.Width - _lblModeBadge.Width - 18),
                20);
        }

        private void LoadSavedSettings()
        {
            string savedKey = _aiService.LoadSavedApiKey();
            if (!string.IsNullOrWhiteSpace(savedKey))
            {
                _txtApiKey.Text = savedKey;
            }

            string savedModel = _aiService.LoadSavedModel();
            int idx = _cboModel.Items.IndexOf(savedModel);
            _cboModel.SelectedIndex = idx >= 0 ? idx : 0;

            UpdateModeBadge();
        }

        private void SaveConfigFromUi()
        {
            string key = _txtApiKey.Text.Trim();
            string model = _cboModel.SelectedItem?.ToString() ?? CyberAiAdvisorService.DefaultModel;
            _aiService.SaveSettings(key, model);
            UpdateModeBadge();
            _lblStatus.Text = string.IsNullOrWhiteSpace(key)
                ? "API key cleared - switched to Local Offline Analytics mode."
                : $"Saved Gemini API key & model {model} successfully!";
        }

        private void UpdateModeBadge()
        {
            string effectiveKey = _aiService.ResolveEffectiveApiKey(_txtApiKey.Text);
            if (!string.IsNullOrWhiteSpace(effectiveKey))
            {
                _lblModeBadge.Text = $"GEMINI API ONLINE ({_cboModel.SelectedItem ?? CyberAiAdvisorService.DefaultModel})";
                _lblModeBadge.BackColor = Color.FromArgb(22, 163, 74);
            }
            else
            {
                _lblModeBadge.Text = "OFFLINE ANALYTICS MODE";
                _lblModeBadge.BackColor = Color.FromArgb(217, 119, 6);
            }

            if (_lblModeBadge.Parent is Panel pnlHeader)
            {
                PositionModeBadge(pnlHeader);
            }
        }

        private void RefreshSnapshot()
        {
            _snapshot = CyberAiAdvisorService.CaptureLiveSnapshot(_dbStation, _dbBilling, _dbUser, _dbTournament);
            RenderSnapshotSummary();
            _lblStatus.Text = $"Refreshed live metrics at {_snapshot.CapturedAt:HH:mm:ss}.";
        }

        private void RenderSnapshotSummary()
        {
            var ci = CultureInfo.InvariantCulture;
            string lowStockText = _snapshot.LowStockItems.Count > 0
                ? $"Alert: {_snapshot.LowStockItems.Count} low-stock items"
                : "F&B stock healthy";

            _lblSnapshotSummary.Text =
                $"- Occupancy: {_snapshot.InUseStations}/{_snapshot.TotalStations} PCs ({_snapshot.OccupancyRatePercent:0.#}%)\n" +
                $"- Ready: {_snapshot.AvailableStations} | Maint.: {_snapshot.MaintenanceStations} | Tourn.: {_snapshot.TournamentLockedStations}\n" +
                $"- Today's Revenue: {_snapshot.TodayRevenue.ToString("N0", ci)} VND\n" +
                $"- Member Float ({_snapshot.TotalMembers} accts): {_snapshot.TotalWalletBalance.ToString("N0", ci)} VND\n" +
                $"- Happy Hours: {(_snapshot.IsHappyHourActive ? "40% Off Active" : "Standard Rate")}\n" +
                $"- F&B Inventory: {lowStockText}";
        }

        private void AppendWelcomeMessage()
        {
            var profile = CenterProfileService.Current;
            AppendMessage(
                $"AI ADVISOR - {profile.DisplayCenterName.ToUpperInvariant()}",
                $"Welcome, Administrator! Live metrics have been loaded from SQL Server for {profile.FullVenueLabel}.\n" +
                "- Click any of the 5 quick prompts on the left or type your own question below.\n" +
                "- Paste your Google Gemini API key in the bottom-left panel for live online AI responses; if no key is configured or offline, the built-in Local Analytics Engine answers automatically.",
                UiThemeHelper.AccentBlue);
        }

        public async Task SendPromptAsync(string prompt)
        {
            string trimmed = (prompt ?? string.Empty).Trim();
            if (_isBusy || string.IsNullOrWhiteSpace(trimmed))
                return;

            SetBusyState(true);
            _txtPrompt.Clear();

            try
            {
                _snapshot = CyberAiAdvisorService.CaptureLiveSnapshot(_dbStation, _dbBilling, _dbUser, _dbTournament);
                RenderSnapshotSummary();

                string userName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.FullName : "Administrator";
                AppendMessage($"{userName} ({DateTime.Now:HH:mm:ss})", trimmed, UiThemeHelper.TextPrimary);

                string model = _cboModel.SelectedItem?.ToString() ?? CyberAiAdvisorService.DefaultModel;
                var result = await _aiService.AskAsync(trimmed, _snapshot, _txtApiKey.Text, model, _history);

                _history.Add(("user", trimmed));
                _history.Add(("model", result.Content));

                Color headerColor = result.UsedLiveApi ? Color.FromArgb(22, 163, 74) : Color.FromArgb(180, 83, 9);
                AppendMessage($"{result.SourceLabel} ({result.RespondedAt:HH:mm:ss})", result.Content, headerColor);

                _lblStatus.Text = result.UsedLiveApi
                    ? $"Received live response from {model}."
                    : (result.DiagnosticNote ?? "Generated report via Local Analytics Engine.");
            }
            catch (Exception ex)
            {
                AppendMessage("System Error", ex.Message, Color.FromArgb(220, 38, 38));
                _lblStatus.Text = "Error processing AI request.";
            }
            finally
            {
                SetBusyState(false);
            }
        }

        private void SetBusyState(bool busy)
        {
            _isBusy = busy;
            _btnSend.Enabled = !busy;
            _btnSend.Text = busy ? "Thinking..." : "Ask AI";
            _txtPrompt.Enabled = !busy;
            foreach (var btn in _quickPromptButtons)
            {
                btn.Enabled = !busy;
            }
            if (busy)
            {
                _lblStatus.Text = "AI Advisor is analyzing center data and generating recommendations...";
            }
        }

        private void AppendMessage(string header, string body, Color headerColor)
        {
            if (_rtbConversation.TextLength > 0)
            {
                _rtbConversation.AppendText(Environment.NewLine + Environment.NewLine);
            }

            _rtbConversation.SelectionStart = _rtbConversation.TextLength;
            _rtbConversation.SelectionLength = 0;
            _rtbConversation.SelectionFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            _rtbConversation.SelectionColor = headerColor;
            _rtbConversation.AppendText(header + Environment.NewLine);

            _rtbConversation.SelectionStart = _rtbConversation.TextLength;
            _rtbConversation.SelectionLength = 0;
            _rtbConversation.SelectionFont = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            _rtbConversation.SelectionColor = UiThemeHelper.TextPrimary;
            _rtbConversation.AppendText(body);

            _rtbConversation.SelectionStart = _rtbConversation.TextLength;
            _rtbConversation.ScrollToCaret();
        }

        private void ExportConversation()
        {
            if (string.IsNullOrWhiteSpace(_rtbConversation.Text))
                return;

            using var sfd = new SaveFileDialog
            {
                Filter = "Text Report (*.txt)|*.txt",
                FileName = $"AI_Advisor_Report_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                File.WriteAllText(sfd.FileName, _rtbConversation.Text, Encoding.UTF8);
                _lblStatus.Text = $"Exported AI report to file: {Path.GetFileName(sfd.FileName)}";
                MessageBox.Show(this, $"AI analysis report exported to:\n{sfd.FileName}", "Export Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
