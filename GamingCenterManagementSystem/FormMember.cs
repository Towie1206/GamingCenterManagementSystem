using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormMember : Form
    {
        private readonly DBUser _dbUser;
        private readonly ToolTip _memberToolTip = new();
        private List<AppUser> _userList = new();
        private AppUser? _selectedUser = null;
        private bool _skipInitialLoadEvent = false;
        private bool _isBindingGrid = false;
        private Func<string, string, MessageBoxButtons, MessageBoxIcon, DialogResult> _messageBox = MessageBox.Show;
        private Label? _lblWalletTotals;
        private Button? _btnCapLaiMatKhau;
        private GroupBox? _grpDiemThuong;
        private Label? _lblDiemHienCo;
        private NumericUpDown? _nudDiemDoi;
        private Label? _lblQuyDoiPreview;
        private Button? _btnDoiDiem;

        internal void SetPromptHandler(Func<string, string, MessageBoxButtons, MessageBoxIcon, DialogResult>? handler)
        {
            _messageBox = handler ?? MessageBox.Show;
        }

        // Delegate / Action notifications for parent Dashboard sync
        public Action<string, decimal>? OnBalanceTopUpSuccess;
        public Action<string>? OnMemberChanged;

        public FormMember() : this(null)
        {
        }

        public FormMember(DBUser? dbUser)
        {
            _dbUser = dbUser ?? new DBUser();
            InitializeComponent();
            BuildPhase2Tabs();
            UiThemeHelper.StyleSecondaryForm(this);
            InitDefaults();
            SetupEvents();
            UpdateDepositPromotionPreview();
            LoadData();
            _skipInitialLoadEvent = true;
        }

        private void InitDefaults()
        {
            cboLocHangThe.SelectedIndex = 0;
            cboLocVaiTro.SelectedIndex = 0;
            cboHinhThucNap.SelectedIndex = 0;
            cboRole.SelectedItem = "Member";
            cboMemberTier.SelectedItem = "Standard";
        }

        private void SetupEvents()
        {
            // Tooltips for member management operations.
            _memberToolTip.SetToolTip(txtTimKiem, "Search members by username, full name, phone, Citizen ID, role, or tier");
            _memberToolTip.SetToolTip(btnNapTien, "Top up member wallet and record transaction");
            _memberToolTip.SetToolTip(btnXoaHoiVien, "Lock or unlock the selected member account");
            _memberToolTip.SetToolTip(btnThemHoiVien, "Create a new member account");
            _memberToolTip.SetToolTip(tabTopHoiVien, "View top member rankings by balance and total top-ups");
            _memberToolTip.SetToolTip(btnTimKiem, "Filter the member list using current search and filters");
            _memberToolTip.SetToolTip(btnSuaHoiVien, "Update the selected member's profile");
            _memberToolTip.SetToolTip(btnLamMoi, "Clear filters and reload the member list (Ctrl+R)");
            _memberToolTip.SetToolTip(btnDatLaiTimKiem, "Reset search box and filters to default");
            _memberToolTip.SetToolTip(btnDoiMatKhau, "Change password for the selected account");
            if (_btnCapLaiMatKhau != null)
                _memberToolTip.SetToolTip(_btnCapLaiMatKhau, "Admin/Staff counter password reset for forgotten passwords (no old password required, logged to Audit Log)");
            if (_btnDoiDiem != null)
                _memberToolTip.SetToolTip(_btnDoiDiem, "Redeem loyalty points directly into member wallet balance (minimum 50 pts)");
            _memberToolTip.SetToolTip(btnTaiLaiLichSu, "Reload wallet transaction history for the selected member");
            _memberToolTip.SetToolTip(btnCong20k, "Quick add 20,000 VND");
            _memberToolTip.SetToolTip(btnCong50k, "Quick add 50,000 VND");
            _memberToolTip.SetToolTip(btnCong100k, "Quick add 100,000 VND");
            _memberToolTip.SetToolTip(btnCong200k, "Quick add 200,000 VND");
            _memberToolTip.SetToolTip(btnCong500k, "Set top-up to 500,000 VND (+20% bonus)");
            _memberToolTip.SetToolTip(btnCong1M, "Set top-up to 1,000,000 VND (+50% bonus)");
            _memberToolTip.SetToolTip(btnCong2M, "Set top-up to 2,000,000 VND (+100% bonus)");
            _memberToolTip.SetToolTip(btnCongDong, "Show community Zalo group & Fanpage QR codes for members");
            _memberToolTip.SetToolTip(txtSoTienNap, "500K+ gets +20% bonus | 1M+ gets +50% | 2M+ gets +100%");

            // Shortcuts: Ctrl+F search, Ctrl+N new member, Ctrl+R reload list,
            // Ctrl+D/Ctrl+M Member List tab, Ctrl+H Wallet History tab, Ctrl+T Top Members tab.
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.F)
                {
                    tabMain.SelectedTab = tabDanhSach;
                    txtTimKiem.Focus();
                    txtTimKiem.SelectAll();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.Control && e.KeyCode == Keys.N)
                {
                    tabMain.SelectedTab = tabDanhSach;
                    ResetEditorToCreateMode();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.Control && e.KeyCode == Keys.R)
                {
                    btnLamMoi.PerformClick();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.Control && (e.KeyCode == Keys.D || e.KeyCode == Keys.M))
                {
                    tabMain.SelectedTab = tabDanhSach;
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.Control && e.KeyCode == Keys.H)
                {
                    tabMain.SelectedTab = tabLichSuVi;
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.Control && e.KeyCode == Keys.T)
                {
                    tabMain.SelectedTab = tabTopHoiVien;
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };
            Load += async (s, e) =>
            {
                if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.CanManageOperations)
                {
                    _messageBox(
                        "Member accounts do not have permission to access Member Management.",
                        "Access Denied",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    Close();
                    return;
                }
                if (_skipInitialLoadEvent)
                {
                    _skipInitialLoadEvent = false;
                    if (tabMain.SelectedTab == tabTopHoiVien)
                        await LoadTopMembersAsync();
                    return;
                }
                await LoadDataAsync();
                if (tabMain.SelectedTab == tabTopHoiVien)
                    await LoadTopMembersAsync();
            };

            btnThemHoiVien.Click += async (s, e) => await BtnThemHoiVien_ClickAsync();
            btnSuaHoiVien.Click += async (s, e) => await BtnSuaHoiVien_ClickAsync();
            btnXoaHoiVien.Click += async (s, e) => await BtnKhoaMoKhoa_ClickAsync();
            btnLamMoi.Click += async (s, e) =>
            {
                txtTimKiem.Clear();
                cboLocHangThe.SelectedIndex = 0;
                cboLocVaiTro.SelectedIndex = 0;
                await LoadDataAsync();
                ResetEditorToCreateMode();
            };

            // Logic 2 (Nam): Instant LINQ search on cached _userList + tier filter
            txtTimKiem.TextChanged += (s, e) => SearchUsers();
            cboLocHangThe.SelectedIndexChanged += (s, e) => SearchUsers();
            cboLocVaiTro.SelectedIndexChanged += (s, e) => SearchUsers();
            btnTimKiem.Click += (s, e) => SearchUsers();
            btnDatLaiTimKiem.Click += async (s, e) =>
            {
                txtTimKiem.Clear();
                cboLocHangThe.SelectedIndex = 0;
                cboLocVaiTro.SelectedIndex = 0;
                await LoadDataAsync();
            };
            txtTimKiem.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    SearchUsers();
                }
            };

            dgvHoiVien.SelectionChanged += DgvHoiVien_SelectionChanged;

            // Quick amount buttons
            btnCong20k.Click += (s, e) => SetQuickAmount(20000);
            btnCong50k.Click += (s, e) => SetQuickAmount(50000);
            btnCong100k.Click += (s, e) => SetQuickAmount(100000);
            btnCong200k.Click += (s, e) => SetQuickAmount(200000);
            btnCong500k.Click += (s, e) => SetPromoAmount(500000m);
            btnCong1M.Click += (s, e) => SetPromoAmount(1000000m);
            btnCong2M.Click += (s, e) => SetPromoAmount(2000000m);

            // Preview khuyến mãi nạp ví: cập nhật mỗi khi đổi số tiền (gõ tay hoặc bấm nút +20k/+50k...)
            txtSoTienNap.TextChanged += (s, e) => UpdateDepositPromotionPreview();

            // QR cộng đồng Master Game (Zalo + Fanpage)
            btnCongDong.Click += (s, e) =>
            {
                using var dlg = new FormCommunityQrDialog();
                dlg.ShowDialog(this);
            };

            btnNapTien.Click += async (s, e) => await BtnNapTien_ClickAsync();
            btnDoiMatKhau.Click += async (s, e) => await BtnDoiMatKhau_ClickAsync();
            if (_btnCapLaiMatKhau != null)
                _btnCapLaiMatKhau.Click += async (s, e) => await BtnCapLaiMatKhau_ClickAsync();
            if (_btnDoiDiem != null)
                _btnDoiDiem.Click += async (s, e) => await BtnDoiDiem_ClickAsync();
            if (_nudDiemDoi != null)
                _nudDiemDoi.ValueChanged += (s, e) => UpdateLoyaltyPreview();
            btnTaiLaiLichSu.Click += async (s, e) => await LoadWalletTransactionsForSelectedUserAsync();
            tabMain.SelectedIndexChanged += async (s, e) =>
            {
                if (tabMain.SelectedTab == tabLichSuVi)
                    await LoadWalletTransactionsForSelectedUserAsync();
                else if (tabMain.SelectedTab == tabTopHoiVien)
                    await LoadTopMembersAsync();
            };
        }

        private void BuildPhase2Tabs()
        {
            pnlSearch.SuspendLayout();
            pnlSearch.Controls.Clear();
            pnlSearch.Size = new Size(770, 78);

            lblTimKiem.Location = new Point(10, 14);
            txtTimKiem.Location = new Point(135, 10);
            txtTimKiem.Size = new Size(240, 24);
            btnTimKiem.Location = new Point(385, 8);
            btnTimKiem.Size = new Size(95, 28);
            btnDatLaiTimKiem.Location = new Point(488, 8);
            btnDatLaiTimKiem.Size = new Size(88, 28);

            lblLocHangThe = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Location = new Point(10, 47),
                Text = "Tier:"
            };
            cboLocHangThe.Location = new Point(82, 44);
            cboLocHangThe.Size = new Size(130, 23);
            lblLocVaiTro = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Location = new Point(230, 47),
                Text = "Role:"
            };
            cboLocVaiTro = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F),
                Location = new Point(285, 44),
                Size = new Size(130, 23)
            };
            cboLocVaiTro.Items.AddRange(new object[] { "All roles", "Member", "Staff", "Admin" });
            cboLocRole = cboLocVaiTro;

            btnTopHoiVien = new Button
            {
                Name = "btnTopHoiVien",
                Text = "Top 5",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = Color.FromArgb(41, 128, 185),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(425, 42),
                Size = new Size(130, 26),
                UseVisualStyleBackColor = false
            };
            btnTopHoiVien.FlatAppearance.BorderSize = 0;
            btnTopHoiVien.Click += async (s, e) =>
            {
                tabMain.SelectedTab = tabTopHoiVien;
                await LoadTopMembersAsync();
            };

            pnlSearch.Controls.AddRange(new Control[]
            {
                lblTimKiem, txtTimKiem, btnTimKiem, btnDatLaiTimKiem,
                lblLocHangThe, cboLocHangThe, lblLocVaiTro, cboLocVaiTro, btnTopHoiVien
            });
            pnlSearch.ResumeLayout(true);

            tabMain = new TabControl { Dock = DockStyle.Fill, Name = "tabMain" };
            tabDanhSach = new TabPage("Member List") { Name = "tabDanhSach" };
            tabLichSuVi = new TabPage("Wallet History") { Name = "tabLichSuVi" };
            tabTopHoiVien = new TabPage("Top 5 Members") { Name = "tabTopHoiVien" };
            tabLichSuNap = tabLichSuVi;

            tabDanhSach.Controls.Add(dgvHoiVien);
            tabDanhSach.Controls.Add(pnlSearch);

            dgvLichSuVi = CreateReadOnlyGrid("dgvLichSuVi");
            pnlWalletHeader = new Panel { Dock = DockStyle.Top, Height = 70, Name = "pnlWalletHeader" };
            lblLichSuUser = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Location = new Point(10, 14),
                Text = "Wallet History: No member selected",
                Name = "lblLichSuUser"
            };
            btnTaiLaiLichSu = new Button
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(615, 8),
                Size = new Size(135, 28),
                Text = "Reload History",
                Name = "btnTaiLaiLichSu",
                BackColor = Color.FromArgb(0, 122, 204),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            pnlWalletHeader.Controls.Add(lblLichSuUser);
            pnlWalletHeader.Controls.Add(btnTaiLaiLichSu);
            _lblWalletTotals = new Label
            {
                Name = "lblWalletTotals",
                AutoSize = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Location = new Point(10, 40),
                Size = new Size(740, 24),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Text = "Total Top-Up: 0 VND  |  Total Promo Bonus: 0 VND  |  Total Credited: 0 VND"
            };
            pnlWalletHeader.Controls.Add(_lblWalletTotals);
            tabLichSuVi.Controls.Add(dgvLichSuVi);
            tabLichSuVi.Controls.Add(pnlWalletHeader);

            lblTopSummary = new Label
            {
                Dock = DockStyle.Top,
                Height = 42,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Padding = new Padding(10, 12, 0, 0),
                Text = "Top 5 Members Leaderboard",
                Name = "lblTopSummary"
            };
            splTopHoiVien = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                Size = new Size(760, 600),
                SplitterDistance = 280,
                Name = "splTopHoiVien"
            };
            grpTopSoDu = new GroupBox
            {
                Dock = DockStyle.Fill,
                Text = "Top 5 Members by Wallet Balance",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            grpTopNapTien = new GroupBox
            {
                Dock = DockStyle.Fill,
                Text = "Top 5 Members by Total Top-Ups",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            dgvTopSoDu = CreateReadOnlyGrid("dgvTopSoDu");
            dgvTopNapTien = CreateReadOnlyGrid("dgvTopNapTien");
            grpTopSoDu.Controls.Add(dgvTopSoDu);
            grpTopNapTien.Controls.Add(dgvTopNapTien);
            splTopHoiVien.Panel1.Controls.Add(grpTopSoDu);
            splTopHoiVien.Panel2.Controls.Add(grpTopNapTien);
            tabTopHoiVien.Controls.Add(splTopHoiVien);
            tabTopHoiVien.Controls.Add(lblTopSummary);

            tabMain.TabPages.AddRange(new[] { tabDanhSach, tabLichSuVi, tabTopHoiVien });
            pnlMain.Controls.Clear();
            pnlMain.Controls.Add(tabMain);
            btnXoaHoiVien.Text = "Lock / Unlock";
            btnKhoaThe = btnXoaHoiVien;
            btnMoThe = btnXoaHoiVien;

            BuildLoyaltyAndResetControls();
        }

        private void BuildLoyaltyAndResetControls()
        {
            // Expand Change Password group to add Counter Password Reset button (Admin/Staff)
            grpDoiMatKhau.Size = new Size(330, 214);
            _btnCapLaiMatKhau = new Button
            {
                Name = "btnCapLaiMatKhau",
                Text = "COUNTER PASSWORD RESET",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = Color.FromArgb(180, 83, 9),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(15, 166),
                Size = new Size(295, 34),
                UseVisualStyleBackColor = false,
                Enabled = false
            };
            _btnCapLaiMatKhau.FlatAppearance.BorderSize = 0;
            grpDoiMatKhau.Controls.Add(_btnCapLaiMatKhau);

            // Loyalty Points & Redemption section placed inside pnlLeft (AutoScroll = true)
            _grpDiemThuong = new GroupBox
            {
                Name = "grpDiemThuong",
                Text = "Loyalty Points & Redemption",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 76, 129),
                BackColor = Color.FromArgb(240, 249, 255),
                Location = new Point(10, 898),
                Size = new Size(330, 150),
                TabIndex = 3,
                TabStop = false
            };

            _lblDiemHienCo = new Label
            {
                Name = "lblDiemHienCo",
                AutoSize = false,
                Location = new Point(14, 26),
                Size = new Size(302, 34),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Text = "Available Points: 0 pts (No member selected)"
            };

            var lblDiemDoi = new Label
            {
                Name = "lblDiemDoi",
                AutoSize = true,
                Location = new Point(14, 68),
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                Text = "Redeem:"
            };

            _nudDiemDoi = new NumericUpDown
            {
                Name = "nudDiemDoi",
                Location = new Point(82, 65),
                Size = new Size(92, 24),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Minimum = LoyaltyReward.MinimumRedeemPoints,
                Maximum = 1000000,
                Increment = 50,
                Value = LoyaltyReward.MinimumRedeemPoints
            };

            _lblQuyDoiPreview = new Label
            {
                Name = "lblQuyDoiPreview",
                AutoSize = false,
                Location = new Point(180, 68),
                Size = new Size(138, 22),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 163, 74),
                Text = $"= +{LoyaltyReward.RedeemPointsToCash(LoyaltyReward.MinimumRedeemPoints):N0} VND"
            };

            _btnDoiDiem = new Button
            {
                Name = "btnDoiDiem",
                Text = "REDEEM POINTS TO WALLET",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(14, 116, 144),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(15, 100),
                Size = new Size(295, 36),
                UseVisualStyleBackColor = false,
                Enabled = false
            };
            _btnDoiDiem.FlatAppearance.BorderSize = 0;

            _grpDiemThuong.Controls.AddRange(new Control[]
            {
                _lblDiemHienCo, lblDiemDoi, _nudDiemDoi, _lblQuyDoiPreview, _btnDoiDiem
            });
            pnlLeft.Controls.Add(_grpDiemThuong);
        }

        private static DataGridView CreateReadOnlyGrid(string name)
        {
            return new DataGridView
            {
                Name = name,
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                BackgroundColor = Color.WhiteSmoke
            };
        }

        private void UpdateLockButtonState(AppUser? user)
        {
            if (user == null)
            {
                btnXoaHoiVien.Text = "Lock / Unlock";
                btnXoaHoiVien.BackColor = Color.FromArgb(178, 34, 34);
                return;
            }

            if (user.IsActive)
            {
                btnXoaHoiVien.Text = "Lock Account";
                btnXoaHoiVien.BackColor = Color.FromArgb(178, 34, 34);
            }
            else
            {
                btnXoaHoiVien.Text = "Unlock Account";
                btnXoaHoiVien.BackColor = Color.FromArgb(46, 125, 50);
            }
        }

        private void BindTopBalanceGrid()
        {
            if (IsDisposed || Disposing || !IsHandleCreated || tabMain == null || tabMain.IsDisposed ||
                tabMain.SelectedTab != tabTopHoiVien || dgvTopSoDu == null || dgvTopSoDu.IsDisposed)
                return;

            try
            {
                var top = DBUser.GetTopMembersByBalance(_userList, 5);
                dgvTopSoDu.DataSource = top.Select((u, index) => new
                {
                    Hang = $"#{index + 1}",
                    TenDangNhap = u.Username,
                    HoVaTen = u.FullName,
                    HangThe = u.MemberTier,
                    SoDuVi = $"{u.Balance:N0} VND",
                    TrangThai = u.IsActive ? "Active" : "Locked"
                }).ToList();
                ApplyTopBalanceGridStyle();
            }
            catch (Exception)
            {
                // Ignore transient GDI+ / DataGridView layout exceptions during resize/close
            }
        }

        private async Task LoadTopMembersAsync()
        {
            if (IsDisposed || Disposing || !IsHandleCreated || tabMain == null || tabMain.IsDisposed ||
                tabMain.SelectedTab != tabTopHoiVien)
                return;

            BindTopBalanceGrid();
            try
            {
                var topTopUp = await _dbUser.GetTopMembersByTopUpAsync(_userList, 5);
                if (IsDisposed || Disposing || !IsHandleCreated || tabMain == null || tabMain.IsDisposed ||
                    tabMain.SelectedTab != tabTopHoiVien || dgvTopNapTien == null || dgvTopNapTien.IsDisposed)
                    return;

                dgvTopNapTien.DataSource = topTopUp.Select((u, index) => new
                {
                    Hang = $"#{index + 1}",
                    TenDangNhap = u.Username,
                    HoVaTen = u.FullName,
                    SoLanNap = u.TopUpCount,
                    TongTienNap = $"{u.TotalTopUpAmount:N0} VND",
                    HangThe = u.MemberTier
                }).ToList();
                ApplyTopTopUpGridStyle();

                string topBalanceName = DBUser.GetTopMembersByBalance(_userList, 1)
                    .FirstOrDefault()?.Username ?? "N/A";
                string topTopUpName = topTopUp.FirstOrDefault()?.Username ?? "N/A";
                if (lblTopSummary != null && !lblTopSummary.IsDisposed)
                    lblTopSummary.Text = $"Top Balance: {topBalanceName}  |  Top Depositor: {topTopUpName}";
            }
            catch (Exception)
            {
                // Ignore transient GDI+ / DataGridView layout exceptions during resize/close
            }
        }

        private async Task LoadWalletTransactionsForSelectedUserAsync()
        {
            if (_selectedUser == null)
            {
                if (!IsDisposed && !Disposing)
                {
                    dgvLichSuVi.DataSource = null;
                    lblLichSuUser.Text = "Wallet History: No member selected";
                    UpdateWalletTotals(Array.Empty<WalletTransaction>());
                }
                return;
            }

            int requestedUserId = _selectedUser.UserId;
            string requestedUsername = _selectedUser.Username;
            try
            {
                var transactions = await _dbUser.GetWalletTransactionsByUserIdAsync(requestedUserId);
                if (IsDisposed || Disposing || _selectedUser == null || _selectedUser.UserId != requestedUserId)
                    return;

                lblLichSuUser.Text = $"Wallet History: {requestedUsername}";
                dgvLichSuVi.DataSource = transactions.Select(t =>
                {
                    bool isBonus = DBUser.IsPromoBonusTransaction(t.PaymentMethod);
                    string type = t.TransactionType switch
                    {
                        "TopUp" => isBonus ? "Promo Bonus" : "Wallet Top-Up",
                        "SessionPayment" => "Session Payment",
                        "Refund" => "Refund",
                        "Adjustment" => "Adjustment",
                        _ => t.TransactionType
                    };
                    bool positive = t.TransactionType == "TopUp" || t.TransactionType == "Refund";
                    string amount = $"{(positive ? "+" : "-")}{Math.Abs(t.Amount):N0}";
                    return new
                    {
                        MaGD = t.TransactionId,
                        LoaiGiaoDich = type,
                        SoTien = amount,
                        SoDuTruoc = $"{t.BalanceBefore:N0}",
                        SoDuSau = $"{t.BalanceAfter:N0}",
                        HinhThuc = t.PaymentMethod ?? "--",
                        MoTa = t.Description ?? string.Empty,
                        ThoiGian = t.CreatedAt.ToString("dd/MM/yyyy HH:mm")
                    };
                }).ToList();
                StyleWalletGrid();
                UpdateWalletTotals(transactions);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    _messageBox($"Unable to load wallet transaction history: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void ApplyGridHeaders(DataGridView grid, IReadOnlyDictionary<string, string> headers, params string[] rightAligned)
        {
            foreach (var pair in headers)
            {
                if (grid.Columns[pair.Key] is DataGridViewColumn column)
                    column.HeaderText = pair.Value;
            }

            foreach (string name in rightAligned)
            {
                if (grid.Columns[name] is DataGridViewColumn column)
                {
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
            }

            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = UiThemeHelper.CanvasLight;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = UiThemeHelper.TextPrimary;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = UiThemeHelper.CanvasLight;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = UiThemeHelper.TextPrimary;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            grid.BackgroundColor = UiThemeHelper.SurfaceWhite;
        }

        private void ApplyTopBalanceGridStyle()
        {
            if (dgvTopSoDu == null || dgvTopSoDu.IsDisposed)
                return;

            ApplyGridHeaders(dgvTopSoDu, new Dictionary<string, string>
            {
                ["Hang"] = "Rank",
                ["TenDangNhap"] = "Username",
                ["HoVaTen"] = "Full Name",
                ["HangThe"] = "Tier",
                ["SoDuVi"] = "Balance (VND)",
                ["TrangThai"] = "Status"
            }, "SoDuVi");
        }

        private void ApplyTopTopUpGridStyle()
        {
            if (dgvTopNapTien == null || dgvTopNapTien.IsDisposed)
                return;

            ApplyGridHeaders(dgvTopNapTien, new Dictionary<string, string>
            {
                ["Hang"] = "Rank",
                ["TenDangNhap"] = "Username",
                ["HoVaTen"] = "Full Name",
                ["SoLanNap"] = "Top-Ups",
                ["TongTienNap"] = "Real Top-Up Total (VND, excl. Bonus)",
                ["HangThe"] = "Tier"
            }, "SoLanNap", "TongTienNap");
        }

        private void StyleWalletGrid()
        {
            ApplyGridHeaders(dgvLichSuVi, new Dictionary<string, string>
            {
                ["MaGD"] = "Tx ID",
                ["LoaiGiaoDich"] = "Type",
                ["SoTien"] = "Amount (VND)",
                ["SoDuTruoc"] = "Balance Before (VND)",
                ["SoDuSau"] = "Balance After (VND)",
                ["HinhThuc"] = "Method",
                ["MoTa"] = "Description",
                ["ThoiGian"] = "Timestamp"
            }, "SoTien", "SoDuTruoc", "SoDuSau");

            if (dgvLichSuVi.Columns["MaGD"] is DataGridViewColumn idColumn)
                idColumn.FillWeight = 45;
            if (dgvLichSuVi.Columns["MoTa"] is DataGridViewColumn descColumn)
                descColumn.FillWeight = 160;

            foreach (DataGridViewRow row in dgvLichSuVi.Rows)
            {
                string type = row.Cells["LoaiGiaoDich"].Value?.ToString() ?? string.Empty;
                if (type == "Wallet Top-Up")
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(232, 245, 233);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(27, 94, 32);
                }
                else if (type == "Promo Bonus")
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(255, 243, 224);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(194, 65, 12);
                }
            }
        }

        private void UpdateWalletTotals(IEnumerable<WalletTransaction> transactions)
        {
            if (_lblWalletTotals == null || _lblWalletTotals.IsDisposed)
                return;

            var topUps = transactions.Where(t => string.Equals(t.TransactionType, "TopUp", StringComparison.OrdinalIgnoreCase)).ToList();
            decimal cash = topUps.Where(t => !DBUser.IsPromoBonusTransaction(t.PaymentMethod)).Sum(t => t.Amount);
            decimal bonus = topUps.Where(t => DBUser.IsPromoBonusTransaction(t.PaymentMethod)).Sum(t => t.Amount);
            _lblWalletTotals.Text = $"Total Top-Up: {cash:N0} VND  |  Total Promo Bonus: {bonus:N0} VND  |  Total Credited: {cash + bonus:N0} VND";
        }

        private static bool IsStaffSession => CurrentUserSession.IsLoggedIn && CurrentUserSession.IsStaff;

        private void SetPromoAmount(decimal amount)
        {
            txtSoTienNap.Text = amount.ToString("F0", CultureInfo.InvariantCulture);
        }

        private void SetQuickAmount(decimal amount)
        {
            if (DBUser.TryParseCurrencyAmount(txtSoTienNap.Text, out decimal current) && current >= 0)
            {
                txtSoTienNap.Text = (current + amount).ToString("F0", CultureInfo.InvariantCulture);
            }
            else
            {
                txtSoTienNap.Text = amount.ToString("F0", CultureInfo.InvariantCulture);
            }
        }

        private void UpdateDepositPromotionPreview()
        {
            if (lblKhuyenMaiPreview == null)
                return;

            if (!TryParseBalanceText(txtSoTienNap.Text, out decimal amount) || amount <= 0)
            {
                lblKhuyenMaiPreview.ForeColor = Color.Gray;
                lblKhuyenMaiPreview.Text = "Enter top-up amount to preview promo.";
                return;
            }

            var promo = DepositPromotionEngine.Calculate(amount);
            string tier = _selectedUser?.MemberTier ?? "Standard";
            int earnPoints = LoyaltyReward.CalculatePoints(amount, tier);
            lblKhuyenMaiPreview.ForeColor = promo.HasBonus
                ? Color.FromArgb(0, 128, 0)
                : Color.FromArgb(0, 51, 102);
            lblKhuyenMaiPreview.Text =
                DepositPromotionEngine.BuildPreviewText(amount) + Environment.NewLine +
                DepositPromotionEngine.BuildNextTierHint(amount) +
                $" | Earn +{earnPoints:N0} pts ({tier})";
        }

        private void LoadData(int? selectUserId = null)
        {
            try
            {
                _userList = _dbUser.GetAll();
                ApplyCurrentSearchAndStatistics(selectUserId);
            }
            catch (Exception ex)
            {
                _messageBox($"Failed to load member list: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task LoadDataAsync(int? selectUserId = null)
        {
            try
            {
                _userList = await _dbUser.GetAllAsync();
                ApplyCurrentSearchAndStatistics(selectUserId);
            }
            catch (Exception ex)
            {
                _messageBox($"Failed to load member list: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyCurrentSearchAndStatistics(int? selectUserId = null)
        {
            SearchUsers(selectUserId);
            UpdateStatistics();
            BindTopBalanceGrid();
        }

        private void BindGrid(List<AppUser> users, int? selectUserId = null)
        {
            _isBindingGrid = true;
            try
            {
                // LINQ Projection for DataGridView display
                var displayData = users.Select(u => new
                {
                    MaHoiVien = u.UserId,
                    TenDangNhap = u.Username,
                    HoVaTen = u.FullName,
                    SoDienThoai = string.IsNullOrWhiteSpace(u.PhoneNumber) ? "Not provided" : u.PhoneNumber,
                    SoCCCD = string.IsNullOrWhiteSpace(u.CitizenId) ? "Not provided" : u.CitizenId,
                    VaiTro = u.Role,
                    SoDuVi = $"{u.Balance:N0} VND",
                    HangThe = u.MemberTier,
                    DiemThuong = u.LoyaltyPoints,
                    NgayTao = u.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                    TrangThai = u.IsActive ? "Active" : "Locked"
                }).ToList();

                dgvHoiVien.DataSource = displayData;

                if (dgvHoiVien.Columns["MaHoiVien"] is DataGridViewColumn col1) col1.HeaderText = "ID";
                if (dgvHoiVien.Columns["TenDangNhap"] is DataGridViewColumn col2) col2.HeaderText = "Username";
                if (dgvHoiVien.Columns["HoVaTen"] is DataGridViewColumn col3) col3.HeaderText = "Full Name";
                if (dgvHoiVien.Columns["SoDienThoai"] is DataGridViewColumn colPhone) colPhone.HeaderText = "Phone";
                if (dgvHoiVien.Columns["SoCCCD"] is DataGridViewColumn colCccd) colCccd.HeaderText = "Citizen ID";
                if (dgvHoiVien.Columns["VaiTro"] is DataGridViewColumn col4) col4.HeaderText = "Role";
                if (dgvHoiVien.Columns["SoDuVi"] is DataGridViewColumn col5) col5.HeaderText = "Balance";
                if (dgvHoiVien.Columns["HangThe"] is DataGridViewColumn col6) col6.HeaderText = "Tier";
                if (dgvHoiVien.Columns["DiemThuong"] is DataGridViewColumn colPts)
                {
                    colPts.HeaderText = "Points";
                    colPts.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                if (dgvHoiVien.Columns["NgayTao"] is DataGridViewColumn col7) col7.HeaderText = "Registered";
                if (dgvHoiVien.Columns["TrangThai"] is DataGridViewColumn col8) col8.HeaderText = "Status";

                foreach (DataGridViewRow row in dgvHoiVien.Rows)
                {
                    if (string.Equals(row.Cells["TrangThai"].Value?.ToString(), "Locked", StringComparison.Ordinal))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 238);
                        row.DefaultCellStyle.ForeColor = Color.DarkRed;
                    }
                }

                if (selectUserId.HasValue && dgvHoiVien.Rows.Count > 0)
                {
                    foreach (DataGridViewRow row in dgvHoiVien.Rows)
                    {
                        if (row.Cells["MaHoiVien"].Value != null &&
                            Convert.ToInt32(row.Cells["MaHoiVien"].Value) == selectUserId.Value)
                        {
                            dgvHoiVien.CurrentCell = row.Cells[0];
                            row.Selected = true;
                            break;
                        }
                    }
                }
            }
            finally
            {
                _isBindingGrid = false;
            }

            DgvHoiVien_SelectionChanged(dgvHoiVien, EventArgs.Empty);
        }

        private void UpdateStatistics()
        {
            int total = _userList.Count;
            decimal totalBalance = _userList.Sum(u => u.Balance);
            int vipCount = _userList.Count(u =>
                u.MemberTier.Equals("Silver", StringComparison.OrdinalIgnoreCase) ||
                u.MemberTier.Equals("Gold", StringComparison.OrdinalIgnoreCase));

            lblTongHoiVien.Text = $"Total Members: {total}";
            lblTongSoDuVi.Text = $"Total Wallet Pool: {totalBalance:N0} VND";
            lblHoiVienVip.Text = $"VIP Members (Gold/Silver): {vipCount}";
        }

        private void SearchUsers(int? selectUserId = null)
        {
            string keyword = txtTimKiem.Text.Trim();
            string? roleFilter = cboLocVaiTro.SelectedItem?.ToString();
            string? tierFilter = cboLocHangThe.SelectedItem?.ToString();
            var filtered = DBUser.SearchUsers(_userList, keyword, roleFilter: roleFilter, tierFilter: tierFilter);
            BindGrid(filtered, selectUserId);
        }

        private void SetBalanceEditable(bool editable, string? text = null)
        {
            txtBalance.ReadOnly = !editable;
            txtBalance.BackColor = editable ? Color.White : Color.FromArgb(236, 240, 246);
            if (text != null)
            {
                txtBalance.Text = text;
            }
        }

        private void ClearSelectionEditorFields()
        {
            _selectedUser = null;
            txtUserId.Clear();
            txtUsername.Clear();
            txtPassword.Clear();
            txtPassword.PlaceholderText = "Min 6 characters";
            txtFullName.Clear();
            txtPhoneNumber.Clear();
            txtCccd.Clear();
            cboRole.SelectedItem = "Member";
            cboMemberTier.SelectedItem = "Standard";
            SetBalanceEditable(true, DBUser.MinimumMemberInitialBalance.ToString("F0", CultureInfo.InvariantCulture));
            txtDoiMatKhauUser.Clear();
            lblDangChon.Text = "Target Account: None selected";
            UpdateLockButtonState(null);
            UpdateLoyaltyAndResetControls(null);
            UpdateDepositPromotionPreview();
            dgvLichSuVi.DataSource = null;
            UpdateWalletTotals(Array.Empty<WalletTransaction>());
            lblLichSuUser.Text = "Wallet History: No member selected";
        }

        private void ResetEditorToCreateMode()
        {
            _isBindingGrid = true;
            try
            {
                if (dgvHoiVien.Rows.Count > 0)
                {
                    dgvHoiVien.CurrentCell = null;
                    dgvHoiVien.ClearSelection();
                }
            }
            finally
            {
                _isBindingGrid = false;
            }

            ClearSelectionEditorFields();
            txtUsername.Focus();
        }

        private void DgvHoiVien_SelectionChanged(object? sender, EventArgs e)
        {
            if (_isBindingGrid)
                return;

            if (dgvHoiVien.CurrentRow == null ||
                dgvHoiVien.CurrentRow.DataBoundItem == null ||
                !dgvHoiVien.Columns.Contains("MaHoiVien") ||
                dgvHoiVien.CurrentRow.Cells["MaHoiVien"].Value == null)
            {
                ClearSelectionEditorFields();
                return;
            }

            int userId = Convert.ToInt32(dgvHoiVien.CurrentRow.Cells["MaHoiVien"].Value);
            _selectedUser = _userList.FirstOrDefault(u => u.UserId == userId);
            if (_selectedUser != null)
            {
                txtUserId.Text = _selectedUser.UserId.ToString();
                txtUsername.Text = _selectedUser.Username;
                txtPassword.Clear();
                txtPassword.PlaceholderText = "Leave blank (use Change Password below)";
                txtFullName.Text = _selectedUser.FullName;
                txtPhoneNumber.Text = _selectedUser.PhoneNumber ?? string.Empty;
                txtCccd.Text = _selectedUser.CitizenId ?? string.Empty;
                cboMemberTier.SelectedItem = _selectedUser.MemberTier;
                cboRole.SelectedItem = _selectedUser.Role;
                SetBalanceEditable(false, $"{_selectedUser.Balance:N0} VND");

                txtDoiMatKhauUser.Text = _selectedUser.Username;
                lblDangChon.Text = $"Target Account: {_selectedUser.Username} ({_selectedUser.FullName})";
                UpdateLockButtonState(_selectedUser);
                UpdateLoyaltyAndResetControls(_selectedUser);
                UpdateDepositPromotionPreview();
                lblLichSuUser.Text = $"Wallet History: {_selectedUser.Username} ({_selectedUser.FullName})";
                if (IsHandleCreated && tabMain.SelectedTab == tabLichSuVi)
                    _ = LoadWalletTransactionsForSelectedUserAsync();
            }
            else
            {
                ClearSelectionEditorFields();
            }
        }

        internal static bool TryParseBalanceText(string? rawText, out decimal balance) =>
            DBUser.TryParseCurrencyAmount(rawText, out balance);

        private async Task BtnThemHoiVien_ClickAsync()
        {
            if (txtBalance.ReadOnly || _selectedUser != null || !string.IsNullOrEmpty(txtUserId.Text))
            {
                string previousUsername = _selectedUser?.Username ?? txtUsername.Text.Trim();
                bool sameUsername = _selectedUser != null &&
                    string.Equals(txtUsername.Text.Trim(), _selectedUser.Username, StringComparison.OrdinalIgnoreCase);

                _selectedUser = null;
                txtUserId.Clear();
                if (dgvHoiVien.Rows.Count > 0)
                {
                    _isBindingGrid = true;
                    try
                    {
                        dgvHoiVien.CurrentCell = null;
                        dgvHoiVien.ClearSelection();
                    }
                    finally
                    {
                        _isBindingGrid = false;
                    }
                }
                SetBalanceEditable(true, DBUser.MinimumMemberInitialBalance.ToString("F0", CultureInfo.InvariantCulture));
                lblDangChon.Text = "Target Account: None selected";

                string hint = sameUsername
                    ? $"Account '{previousUsername}' was selected. Switched to create mode — enter a new username, password, and initial balance, then click 'Add Member'."
                    : "Wallet balance was locked for the previously selected row. It has been unlocked to the default 10,000 VND — please verify the initial balance and click 'Add Member' again.";
                _messageBox(hint, "Create New Account Mode", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (sameUsername)
                    txtUsername.Focus();
                else
                {
                    txtBalance.Focus();
                    txtBalance.SelectAll();
                }
                return;
            }

            string role = cboRole.SelectedItem?.ToString() ?? "Member";
            if (IsStaffSession && string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                _messageBox("Staff accounts do not have permission to create Admin accounts.", "Permission Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string requestedTier = cboMemberTier.SelectedItem?.ToString() ?? "Standard";

            if (!TryParseBalanceText(txtBalance.Text, out decimal initialBalance))
            {
                _messageBox(
                    "Invalid initial balance. Please enter a valid amount (minimum 10,000 VND for members).",
                    "Validation Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                SetBalanceEditable(true);
                txtBalance.Focus();
                return;
            }

            string cccd = txtCccd.Text.Trim();
            if (string.IsNullOrWhiteSpace(cccd))
            {
                _messageBox(
                    "Citizen ID / National ID is required when registering a member account (per Decree 72/2013/ND-CP & 27/2018/ND-CP).",
                    "Missing Citizen ID",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtCccd.Focus();
                return;
            }

            if (!DBUser.IsValidCitizenId(cccd))
            {
                _messageBox(
                    "Invalid Citizen ID format. Please enter exactly 12 digits (CCCD) or 9 digits (legacy ID).",
                    "Invalid Citizen ID",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtCccd.Focus();
                txtCccd.SelectAll();
                return;
            }

            if (_dbUser.IsCitizenIdExists(cccd))
            {
                _messageBox(
                    "This Citizen ID is already registered to another account.",
                    "Duplicate Citizen ID",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtCccd.Focus();
                txtCccd.SelectAll();
                return;
            }

            string phone = txtPhoneNumber.Text.Trim();
            if (!string.IsNullOrWhiteSpace(phone))
            {
                if (!DBUser.IsValidPhoneNumber(phone))
                {
                    _messageBox(
                        "Invalid mobile phone number format (10 digits starting with 03, 05, 07, 08, or 09).",
                        "Invalid Phone Number",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtPhoneNumber.Focus();
                    txtPhoneNumber.SelectAll();
                    return;
                }

                if (_dbUser.IsPhoneNumberExists(phone))
                {
                    _messageBox(
                        "This phone number is already registered to another account.",
                        "Duplicate Phone Number",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtPhoneNumber.Focus();
                    txtPhoneNumber.SelectAll();
                    return;
                }
            }

            if (!DBUser.ValidateMemberInput(txtUsername.Text, txtFullName.Text, txtPassword.Text, initialBalance, role, cccd, phone, out string validationError, requireCitizenId: true))
            {
                _messageBox(validationError, "Cannot Create Account", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (validationError.Contains("balance", StringComparison.OrdinalIgnoreCase) ||
                    validationError.Contains("Số dư", StringComparison.OrdinalIgnoreCase))
                {
                    SetBalanceEditable(true, DBUser.MinimumMemberInitialBalance.ToString("F0", CultureInfo.InvariantCulture));
                    txtBalance.Focus();
                    txtBalance.SelectAll();
                }
                return;
            }

            var newUser = new AppUser
            {
                Username = txtUsername.Text.Trim(),
                FullName = txtFullName.Text.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone,
                CitizenId = cccd,
                Role = role,
                MemberTier = requestedTier,
                Balance = initialBalance
            };

            try
            {
                var (success, errorMessage) = await _dbUser.CreateMemberAsync(newUser, txtPassword.Text);
                if (!success)
                {
                    _messageBox(errorMessage, "Cannot Create Account", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _messageBox(
                    $"Account '{newUser.Username}' created successfully!\nTier: {newUser.MemberTier} | Balance: {newUser.Balance:N0} VND",
                    "Success",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                OnMemberChanged?.Invoke($"Added account: {newUser.Username}");
                await LoadDataAsync();
                ResetEditorToCreateMode();
            }
            catch (Exception ex)
            {
                _messageBox($"Failed to create account: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task BtnSuaHoiVien_ClickAsync()
        {
            if (_selectedUser == null || !int.TryParse(txtUserId.Text, out int id))
            {
                _messageBox("Please select a member from the table to update.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!string.IsNullOrEmpty(txtPassword.Text))
            {
                _messageBox(
                    "Use the 'Change Member Password' section below to change passwords. Clear the Password box to update profile info.",
                    "Security Notice",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtPassword.Clear();
                return;
            }

            if (IsStaffSession)
            {
                if (string.Equals(_selectedUser.Role, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    _messageBox("Staff accounts cannot edit Admin accounts.", "Permission Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (string.Equals(cboRole.SelectedItem?.ToString(), "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    _messageBox("Staff accounts cannot promote accounts to Admin.", "Permission Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    cboRole.SelectedItem = _selectedUser.Role;
                    return;
                }
            }

            string role = cboRole.SelectedItem?.ToString() ?? "Member";
            string cccd = txtCccd.Text.Trim();

            if (string.Equals(role, "Member", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(cccd))
            {
                _messageBox(
                    "Citizen ID / National ID is required for member accounts (per Decree 72/2013/ND-CP & 27/2018/ND-CP).",
                    "Missing Citizen ID",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtCccd.Focus();
                return;
            }

            if (!string.IsNullOrWhiteSpace(cccd))
            {
                if (!DBUser.IsValidCitizenId(cccd))
                {
                    _messageBox(
                        "Invalid Citizen ID format. Please enter exactly 12 digits (CCCD) or 9 digits (legacy ID).",
                        "Invalid Citizen ID",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtCccd.Focus();
                    return;
                }

                if (_dbUser.IsCitizenIdExists(cccd, id))
                {
                    _messageBox(
                        "This Citizen ID already belongs to another account.",
                        "Duplicate Citizen ID",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtCccd.Focus();
                    return;
                }
            }

            string phone = txtPhoneNumber.Text.Trim();
            if (!string.IsNullOrWhiteSpace(phone))
            {
                if (!DBUser.IsValidPhoneNumber(phone))
                {
                    _messageBox(
                        "Invalid mobile phone number format (10 digits starting with 03, 05, 07, 08, or 09).",
                        "Invalid Phone Number",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtPhoneNumber.Focus();
                    return;
                }

                if (_dbUser.IsPhoneNumberExists(phone, id))
                {
                    _messageBox(
                        "This phone number already belongs to another account.",
                        "Duplicate Phone Number",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtPhoneNumber.Focus();
                    return;
                }
            }

            var user = new AppUser
            {
                UserId = id,
                Username = txtUsername.Text.Trim(),
                FullName = txtFullName.Text.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone,
                CitizenId = string.IsNullOrWhiteSpace(cccd) ? null : cccd,
                Role = role,
                MemberTier = cboMemberTier.SelectedItem?.ToString() ?? "Standard"
            };

            try
            {
                bool updated = await _dbUser.UpdateUserAsync(user);
                if (updated)
                {
                    _messageBox($"Updated member '{user.Username}' successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnMemberChanged?.Invoke($"Updated account: {user.Username}");
                    await LoadDataAsync(id);
                }
                else
                {
                    _messageBox("Account not found (it may have been deleted).", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await LoadDataAsync();
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                _messageBox(ex.Message, "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                _messageBox($"Failed to update member: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task BtnKhoaMoKhoa_ClickAsync()
        {
            if (_selectedUser == null || !int.TryParse(txtUserId.Text, out int id))
            {
                _messageBox("Please select an account to lock or unlock.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedUser.IsActive && CurrentUserSession.IsLoggedIn && _selectedUser.UserId == CurrentUserSession.UserId)
            {
                _messageBox("You cannot lock the currently signed-in account.", "Action Not Allowed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedUser.IsActive &&
                string.Equals(_selectedUser.Username, "admin", StringComparison.OrdinalIgnoreCase))
            {
                _messageBox("You cannot lock the default administrator account (admin).", "Action Not Allowed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (CurrentUserSession.IsLoggedIn && CurrentUserSession.IsStaff &&
                string.Equals(_selectedUser.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                _messageBox("Staff accounts cannot lock or unlock Admin accounts.", "Permission Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int targetUserId = _selectedUser.UserId;
            string targetUsername = _selectedUser.Username;
            bool nextActiveState = !_selectedUser.IsActive;
            string action = nextActiveState ? "unlock" : "lock";
            string detail = nextActiveState
                ? "This account will be able to sign in and start sessions again."
                : "This account will be blocked from signing in or starting sessions until unlocked.";
            var confirm = _messageBox(
                $"Are you sure you want to {action} account '{targetUsername}'?\n{detail}",
                "Confirm Lock / Unlock",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
                return;

            try
            {
                bool ok = await _dbUser.SetUserActiveStatusAsync(targetUserId, nextActiveState);
                if (!ok)
                {
                    _messageBox("Unable to update account status. Please verify that the database includes the IsActive column.", "Update Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string resultMessage = nextActiveState ? "unlocked" : "locked";
                _messageBox($"Account '{targetUsername}' has been {resultMessage} successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                OnMemberChanged?.Invoke($"Account {targetUsername} {resultMessage}");
                await LoadDataAsync(targetUserId);
                await LoadTopMembersAsync();
            }
            catch (Exception ex)
            {
                _messageBox($"Failed to update account status: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task BtnNapTien_ClickAsync()
        {
            if (_selectedUser == null)
            {
                _messageBox("Please select a member account from the list to top up.", "No Account Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!_selectedUser.IsActive)
            {
                _messageBox("This account is locked. Please unlock it before topping up.", "Account Locked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!TryParseBalanceText(txtSoTienNap.Text, out decimal amount) ||
                amount <= 0 ||
                amount > DBUser.MaximumTopUpAmount ||
                decimal.Round(amount, 2) != amount)
            {
                _messageBox("Invalid top-up amount. Please enter an amount between 1 VND and 50,000,000 VND (up to 2 decimal places).", "Invalid Amount", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string hinhThuc = cboHinhThucNap.SelectedItem?.ToString() ?? "Cash at Counter";
            var promo = DepositPromotionEngine.Calculate(amount);

            string confirmText = $"Confirm top-up of {amount:N0} VND to member '{_selectedUser.Username}'?\nMethod: {hinhThuc}";
            if (promo.HasBonus)
            {
                confirmText += $"\nPromo Bonus: +{promo.BonusAmount:N0} VND ({promo.BonusPercent:0.##}%)" +
                               $"\nTotal Credited: {promo.TotalCredited:N0} VND";
            }

            var confirm = _messageBox(
                confirmText,
                "Confirm Wallet Top-Up",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm != DialogResult.Yes)
                return;

            string targetUsername = _selectedUser.Username;
            string targetFullName = _selectedUser.FullName;
            int targetUserId = _selectedUser.UserId;
            decimal balanceBefore = _selectedUser.Balance;

            try
            {
                if (await _dbUser.TopUpWithPromotionAsync(targetUserId, amount, hinhThuc))
                {
                    decimal bonusAmount = promo.HasBonus ? promo.BonusAmount : 0m;
                    decimal bonusPercent = promo.HasBonus ? (decimal)promo.BonusPercent : 0m;
                    if (_messageBox == MessageBox.Show)
                    {
                        using var receipt = new FormDepositReceiptDialog(
                            targetUsername,
                            targetFullName,
                            hinhThuc,
                            amount,
                            bonusAmount,
                            bonusPercent,
                            balanceBefore + amount + bonusAmount,
                            CurrentUserSession.IsLoggedIn ? $"#{CurrentUserSession.UserId}" : "--");
                        receipt.ShowDialog(this);
                    }
                    else
                    {
                        string successText = promo.HasBonus
                            ? $"Successfully topped up {amount:N0} VND (+{bonusAmount:N0} VND bonus) for {targetUsername}!"
                            : $"Successfully topped up {amount:N0} VND for {targetUsername}!";
                        _messageBox(successText, "Transaction Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    OnBalanceTopUpSuccess?.Invoke(targetUsername, promo.TotalCredited);
                    OnMemberChanged?.Invoke(promo.HasBonus
                        ? $"Topped up {amount:N0} VND (+{promo.BonusAmount:N0} VND bonus) for {targetUsername}"
                        : $"Topped up {amount:N0} VND for {targetUsername}");
                    await LoadDataAsync(targetUserId);
                    await LoadTopMembersAsync();
                    if (tabMain.SelectedTab == tabLichSuVi)
                        await LoadWalletTransactionsForSelectedUserAsync();
                }
                else
                {
                    _messageBox("Unable to top up this account (account not found or invalid amount).", "Top-Up Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                _messageBox($"Top-up error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task BtnDoiMatKhau_ClickAsync()
        {
            string username = txtDoiMatKhauUser.Text.Trim();
            string oldPassword = txtMatKhauCu.Text;
            string newPassword = txtMatKhauMoi.Text;

            try
            {
                var (success, errorMessage) = await _dbUser.ChangePasswordAsync(username, oldPassword, newPassword);
                if (success)
                {
                    _messageBox(
                        $"Password updated for '{username}' (secured with PBKDF2).",
                        "Success",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    txtMatKhauCu.Clear();
                    txtMatKhauMoi.Clear();
                    int? targetId = _userList.FirstOrDefault(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase))?.UserId;
                    await LoadDataAsync(targetId);
                }
                else
                {
                    _messageBox(errorMessage, "Password Change Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                _messageBox($"Password change error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateLoyaltyPreview()
        {
            if (_nudDiemDoi == null || _lblQuyDoiPreview == null)
                return;

            int pts = (int)_nudDiemDoi.Value;
            decimal cash = LoyaltyReward.RedeemPointsToCash(pts);
            _lblQuyDoiPreview.Text = $"= +{cash:N0} VND";
        }

        private void UpdateLoyaltyAndResetControls(AppUser? user)
        {
            if (_lblDiemHienCo != null && _nudDiemDoi != null && _btnDoiDiem != null)
            {
                if (user == null)
                {
                    _lblDiemHienCo.Text = "Available Points: 0 pts (No member selected)";
                    _btnDoiDiem.Enabled = false;
                }
                else
                {
                    double mult = LoyaltyReward.GetTierMultiplier(user.MemberTier);
                    decimal cashEquivalent = LoyaltyReward.RedeemPointsToCash(user.LoyaltyPoints);
                    _lblDiemHienCo.Text = $"Points: {user.LoyaltyPoints:N0} pts (~{cashEquivalent:N0} VND)\n{user.MemberTier} tier (earn rate x{mult:0.#})";
                    _btnDoiDiem.Enabled = user.IsActive && user.LoyaltyPoints >= LoyaltyReward.MinimumRedeemPoints;
                    if (user.LoyaltyPoints >= LoyaltyReward.MinimumRedeemPoints)
                    {
                        decimal suggested = Math.Min(user.LoyaltyPoints, Math.Max(LoyaltyReward.MinimumRedeemPoints, (int)_nudDiemDoi.Value));
                        _nudDiemDoi.Value = Math.Clamp(suggested, _nudDiemDoi.Minimum, _nudDiemDoi.Maximum);
                    }
                    else
                    {
                        _nudDiemDoi.Value = LoyaltyReward.MinimumRedeemPoints;
                    }
                }
                UpdateLoyaltyPreview();
            }

            if (_btnCapLaiMatKhau != null)
            {
                if (user == null)
                {
                    _btnCapLaiMatKhau.Enabled = false;
                }
                else
                {
                    string actorRole = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Role : "Admin";
                    _btnCapLaiMatKhau.Enabled = DBUser.CanResetTargetPassword(actorRole, user.Role, out _);
                }
            }
        }

        private async Task BtnDoiDiem_ClickAsync()
        {
            if (_selectedUser == null || _nudDiemDoi == null)
            {
                _messageBox("Please select a member account to redeem loyalty points.", "No Account Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!_selectedUser.IsActive)
            {
                _messageBox("This account is locked and cannot redeem loyalty points.", "Account Locked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int points = (int)_nudDiemDoi.Value;
            if (points < LoyaltyReward.MinimumRedeemPoints)
            {
                _messageBox($"Minimum redemption is {LoyaltyReward.MinimumRedeemPoints} points.", "Minimum Not Met", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedUser.LoyaltyPoints < points)
            {
                _messageBox($"Member '{_selectedUser.Username}' only has {_selectedUser.LoyaltyPoints:N0} pts, not enough to redeem {points:N0} pts.", "Insufficient Points", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            decimal cashPreview = LoyaltyReward.RedeemPointsToCash(points);
            var confirm = _messageBox(
                $"Redeem {points:N0} loyalty points for '{_selectedUser.Username}' to credit +{cashPreview:N0} VND to their wallet?",
                "Confirm Points Redemption",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
                return;

            int targetUserId = _selectedUser.UserId;
            string targetUsername = _selectedUser.Username;
            try
            {
                var (ok, cashCredited, err) = await _dbUser.RedeemLoyaltyPointsAsync(targetUserId, points);
                if (!ok)
                {
                    _messageBox(err, "Redemption Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _messageBox(
                    $"Redeemed {points:N0} points for +{cashCredited:N0} VND into '{targetUsername}' wallet!",
                    "Redemption Successful",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                OnBalanceTopUpSuccess?.Invoke(targetUsername, cashCredited);
                OnMemberChanged?.Invoke($"Redeemed {points:N0} pts (+{cashCredited:N0} VND) for {targetUsername}");
                await LoadDataAsync(targetUserId);
                if (tabMain.SelectedTab == tabLichSuVi)
                    await LoadWalletTransactionsForSelectedUserAsync();
            }
            catch (Exception ex)
            {
                _messageBox($"Points redemption error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        internal async Task<bool> ResetSelectedPasswordAtCounterAsync(string newPassword)
        {
            AppUser? target = _selectedUser;
            if (target == null && !string.IsNullOrWhiteSpace(txtDoiMatKhauUser.Text))
            {
                string uname = txtDoiMatKhauUser.Text.Trim();
                target = _userList.FirstOrDefault(u => u.Username.Equals(uname, StringComparison.OrdinalIgnoreCase));
            }

            if (target == null)
            {
                _messageBox("Please select an account from the member table to reset its password.", "No Account Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            {
                _messageBox("Please enter a new password (at least 6 characters) in the 'New Password' field before resetting.", "Invalid New Password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtMatKhauMoi.Focus();
                return false;
            }

            string actorRole = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Role : "Admin";
            string actorUsername = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "admin";
            int? actorUserId = CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null;

            if (!DBUser.CanResetTargetPassword(actorRole, target.Role, out string rbacErr))
            {
                _messageBox(rbacErr, "Permission Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            var confirm = _messageBox(
                $"Confirm COUNTER PASSWORD RESET for '{target.Username}' ({target.FullName} — {target.Role})?\nNo old password is required, and this action will be recorded in the Audit Log.",
                "Confirm Counter Reset",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes)
                return false;

            try
            {
                var (ok, err) = await _dbUser.AdminResetPasswordAsync(target.UserId, newPassword, actorRole, actorUsername, actorUserId);
                if (!ok)
                {
                    _messageBox(err, "Password Reset Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }

                txtMatKhauCu.Clear();
                txtMatKhauMoi.Clear();
                _messageBox(
                    $"Password reset (PBKDF2) completed for '{target.Username}'.\nThis event has been recorded in the Audit Log.",
                    "Password Reset Successful",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                OnMemberChanged?.Invoke($"Counter password reset for {target.Username}");
                await LoadDataAsync(target.UserId);
                return true;
            }
            catch (Exception ex)
            {
                _messageBox($"Password reset error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private async Task BtnCapLaiMatKhau_ClickAsync()
        {
            await ResetSelectedPasswordAtCounterAsync(txtMatKhauMoi.Text);
        }
    }
}