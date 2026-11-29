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
    /// Hộp thoại Trợ lý AI quản trị phòng máy Master Game (tích hợp Google Gemini REST API + Fallback cục bộ).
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
            Text = "🤖 Trợ Lý AI Quản Trị Phòng Máy — Master Game (Gemini API)";
            ClientSize = new Size(1060, 690);
            MinimumSize = new Size(920, 620);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiThemeHelper.CanvasLight;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);

            _snapshot = CyberAiAdvisorService.CaptureLiveSnapshot(_dbStation, _dbBilling, _dbUser, _dbTournament);

            BuildLayout();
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
                Text = "🤖 TRỢ LÝ AI QUẢN TRỊ PHÒNG MÁY — MASTER GAME",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(18, 10)
            };

            var lblSub = new Label
            {
                Text = "Tích hợp Google Gemini REST API • Phân tích doanh thu, công suất dàn máy, Happy Hours & tồn kho F&B",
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
                Text = "📊 Số liệu thực tế từ SQL Server",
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

            _btnRefreshSnapshot.Text = "🔄 Cập nhật số liệu mới nhất";
            _btnRefreshSnapshot.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnRefreshSnapshot.BackColor = Color.FromArgb(241, 245, 249);
            _btnRefreshSnapshot.ForeColor = UiThemeHelper.TextPrimary;
            _btnRefreshSnapshot.FlatStyle = FlatStyle.Flat;
            _btnRefreshSnapshot.FlatAppearance.BorderColor = UiThemeHelper.BorderSubtle;
            _btnRefreshSnapshot.Cursor = Cursors.Hand;
            _btnRefreshSnapshot.Location = new Point(10, 144);
            _btnRefreshSnapshot.Size = new Size(275, 28);
            _btnRefreshSnapshot.Click += (s, e) => RefreshSnapshot();

            grpSnapshot.Controls.Add(_lblSnapshotSummary);
            grpSnapshot.Controls.Add(_btnRefreshSnapshot);

            // 2b. Quick Prompts Group
            var grpQuick = new GroupBox
            {
                Text = "⚡ Gợi ý phân tích nhanh (1-Click)",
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
                var btnQuick = new Button
                {
                    Text = label,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                    BackColor = Color.FromArgb(248, 250, 252),
                    ForeColor = Color.FromArgb(30, 64, 175),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Location = new Point(10, qY),
                    Size = new Size(275, 32),
                    Padding = new Padding(6, 0, 4, 0)
                };
                btnQuick.FlatAppearance.BorderColor = Color.FromArgb(191, 219, 254);
                btnQuick.Click += async (s, e) => await SendPromptAsync(capturedPrompt);
                grpQuick.Controls.Add(btnQuick);
                _quickPromptButtons.Add(btnQuick);
                qY += 36;
            }

            // 2c. Gemini API Configuration Group
            var grpConfig = new GroupBox
            {
                Text = "🔑 Cấu hình Google Gemini API",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                BackColor = UiThemeHelper.SurfaceWhite,
                Location = new Point(12, 422),
                Size = new Size(295, 174)
            };

            var lblKey = new Label
            {
                Text = "Gemini API Key (để trống = chạy Offline):",
                Font = new Font("Segoe UI", 8.2F, FontStyle.Regular),
                ForeColor = UiThemeHelper.TextSecondary,
                Location = new Point(10, 22),
                AutoSize = true
            };

            _txtApiKey.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            _txtApiKey.UseSystemPasswordChar = true;
            _txtApiKey.PlaceholderText = "Dán khóa AIza... (lưu cục bộ %AppData%)";
            _txtApiKey.Location = new Point(10, 42);
            _txtApiKey.Size = new Size(275, 23);

            var lblModel = new Label
            {
                Text = "Model Gemini:",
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

            _btnSaveConfig.Text = "💾 Lưu Key";
            _btnSaveConfig.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnSaveConfig.BackColor = UiThemeHelper.AccentBlue;
            _btnSaveConfig.ForeColor = Color.White;
            _btnSaveConfig.FlatStyle = FlatStyle.Flat;
            _btnSaveConfig.FlatAppearance.BorderSize = 0;
            _btnSaveConfig.Cursor = Cursors.Hand;
            _btnSaveConfig.Location = new Point(186, 89);
            _btnSaveConfig.Size = new Size(99, 27);
            _btnSaveConfig.Click += (s, e) => SaveConfigFromUi();

            var lblKeyHint = new Label
            {
                Text = "Lấy Key miễn phí tại aistudio.google.com.\nKey chỉ lưu trên máy cá nhân, không đẩy lên Git.",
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
                Text = "💬 Hội thoại Tư vấn Vận hành & Kinh doanh",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = UiThemeHelper.TextPrimary,
                AutoSize = true,
                Location = new Point(0, 6)
            };

            _btnExport.Text = "💾 Xuất báo cáo (.txt)";
            _btnExport.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnExport.BackColor = Color.FromArgb(241, 245, 249);
            _btnExport.ForeColor = UiThemeHelper.TextPrimary;
            _btnExport.FlatStyle = FlatStyle.Flat;
            _btnExport.FlatAppearance.BorderColor = UiThemeHelper.BorderSubtle;
            _btnExport.Cursor = Cursors.Hand;
            _btnExport.Dock = DockStyle.Right;
            _btnExport.Width = 148;
            _btnExport.Click += (s, e) => ExportConversation();

            _btnClear.Text = "🧹 Xóa chat";
            _btnClear.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnClear.BackColor = Color.FromArgb(254, 242, 242);
            _btnClear.ForeColor = Color.FromArgb(185, 28, 28);
            _btnClear.FlatStyle = FlatStyle.Flat;
            _btnClear.FlatAppearance.BorderColor = Color.FromArgb(254, 202, 202);
            _btnClear.Cursor = Cursors.Hand;
            _btnClear.Dock = DockStyle.Right;
            _btnClear.Width = 96;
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
            _lblStatus.Text = "Sẵn sàng nhận câu hỏi (Nhấn Enter để gửi, Shift+Enter để xuống dòng).";

            var pnlPromptRow = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 4, 0, 0)
            };

            _txtPrompt.Dock = DockStyle.Fill;
            _txtPrompt.Multiline = true;
            _txtPrompt.ScrollBars = ScrollBars.Vertical;
            _txtPrompt.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            _txtPrompt.PlaceholderText = "Hỏi Trợ lý AI về doanh thu, tỷ lệ lấp đầy máy, Happy Hours, tồn kho F&B, hoặc kế hoạch giải đấu...";
            _txtPrompt.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true;
                    await SendPromptAsync(_txtPrompt.Text);
                }
            };

            _btnSend.Dock = DockStyle.Right;
            _btnSend.Width = 128;
            _btnSend.Text = "🚀 Gửi AI";
            _btnSend.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            _btnSend.BackColor = Color.FromArgb(79, 70, 229);
            _btnSend.ForeColor = Color.White;
            _btnSend.FlatStyle = FlatStyle.Flat;
            _btnSend.FlatAppearance.BorderSize = 0;
            _btnSend.Cursor = Cursors.Hand;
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
                ? "Đã xóa API Key — chuyển sang chế độ phân tích cục bộ (Offline Fallback)."
                : $"Đã lưu Gemini API Key & model {model} thành công!";
        }

        private void UpdateModeBadge()
        {
            string effectiveKey = _aiService.ResolveEffectiveApiKey(_txtApiKey.Text);
            if (!string.IsNullOrWhiteSpace(effectiveKey))
            {
                _lblModeBadge.Text = $"☁️ LIVE GEMINI API ({_cboModel.SelectedItem ?? CyberAiAdvisorService.DefaultModel})";
                _lblModeBadge.BackColor = Color.FromArgb(22, 163, 74);
            }
            else
            {
                _lblModeBadge.Text = "⚡ CHẾ ĐỘ OFFLINE THÔNG MINH";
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
            _lblStatus.Text = $"Đã làm mới số liệu thực tế lúc {_snapshot.CapturedAt:HH:mm:ss}.";
        }

        private void RenderSnapshotSummary()
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            string lowStockText = _snapshot.LowStockItems.Count > 0
                ? $"⚠️ {_snapshot.LowStockItems.Count} món sắp hết"
                : "✅ Tồn kho F&B ổn định";

            _lblSnapshotSummary.Text =
                $"• Công suất: {_snapshot.InUseStations}/{_snapshot.TotalStations} máy ({_snapshot.OccupancyRatePercent:0.#}%)\n" +
                $"• Trống: {_snapshot.AvailableStations} | Bảo trì: {_snapshot.MaintenanceStations} | Giải: {_snapshot.TournamentLockedStations}\n" +
                $"• Doanh thu hôm nay: {_snapshot.TodayRevenue.ToString("N0", vi)} đ\n" +
                $"• Quỹ ví hội viên ({_snapshot.TotalMembers} HV): {_snapshot.TotalWalletBalance.ToString("N0", vi)} đ\n" +
                $"• Happy Hours: {(_snapshot.IsHappyHourActive ? "⚡ Đang giảm 40%" : "☀️ Giờ chuẩn")}\n" +
                $"• Kho F&B: {lowStockText}";
        }

        private void AppendWelcomeMessage()
        {
            AppendMessage(
                "🤖 TRỢ LÝ AI MASTER GAME",
                "Xin chào Quản trị viên! Tôi đã đọc xong số liệu thời gian thực từ SQL Server của phòng máy Master Game (165 Hoàng Công Chất).\n" +
                "• Bạn có thể bấm nhanh 1 trong 5 nút gợi ý bên trái hoặc gõ câu hỏi bất kỳ bên dưới.\n" +
                "• Dán khóa Google Gemini API ở góc trái dưới để bật trả lời AI trực tuyến; nếu chưa nhập key hoặc mất mạng, hệ thống sẽ tự chuyển mượt sang Bộ phân tích cục bộ.",
                Color.FromArgb(79, 70, 229));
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

                string userName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.FullName : "Quản trị viên";
                AppendMessage($"👤 {userName} ({DateTime.Now:HH:mm:ss})", trimmed, Color.FromArgb(15, 23, 42));

                string model = _cboModel.SelectedItem?.ToString() ?? CyberAiAdvisorService.DefaultModel;
                var result = await _aiService.AskAsync(trimmed, _snapshot, _txtApiKey.Text, model, _history);

                _history.Add(("user", trimmed));
                _history.Add(("model", result.Content));

                Color headerColor = result.UsedLiveApi ? Color.FromArgb(22, 163, 74) : Color.FromArgb(180, 83, 9);
                AppendMessage($"{result.SourceLabel} ({result.RespondedAt:HH:mm:ss})", result.Content, headerColor);

                _lblStatus.Text = result.UsedLiveApi
                    ? $"Đã nhận phản hồi trực tuyến từ {model}."
                    : (result.DiagnosticNote ?? "Đã phân tích bằng bộ phân tích cục bộ.");
            }
            catch (Exception ex)
            {
                AppendMessage("⚠️ Lỗi hệ thống", ex.Message, Color.FromArgb(220, 38, 38));
                _lblStatus.Text = "Có lỗi khi xử lý yêu cầu AI.";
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
            _btnSend.Text = busy ? "⏳ Đang xử lý..." : "🚀 Gửi AI";
            _txtPrompt.Enabled = !busy;
            foreach (var btn in _quickPromptButtons)
            {
                btn.Enabled = !busy;
            }
            if (busy)
            {
                _lblStatus.Text = "⏳ Trợ lý AI đang tổng hợp dữ liệu phòng máy và tạo đề xuất...";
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
                FileName = $"BaoCao_AI_MasterGame_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                File.WriteAllText(sfd.FileName, _rtbConversation.Text, Encoding.UTF8);
                _lblStatus.Text = $"Đã xuất báo cáo AI ra file: {Path.GetFileName(sfd.FileName)}";
                MessageBox.Show(this, $"Đã xuất báo cáo phân tích AI tới:\n{sfd.FileName}", "Xuất báo cáo thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
