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
            // Hướng dẫn nhanh cho các thao tác quản lý hội viên.
            _memberToolTip.SetToolTip(txtTimKiem, "Tìm hội viên theo tên đăng nhập, họ tên, SĐT, CCCD, vai trò hoặc hạng thẻ");
            _memberToolTip.SetToolTip(btnNapTien, "Nạp tiền vào ví hội viên và ghi nhận giao dịch");
            _memberToolTip.SetToolTip(btnXoaHoiVien, "Khóa hoặc mở khóa tài khoản hội viên đang chọn");
            _memberToolTip.SetToolTip(btnThemHoiVien, "Tạo tài khoản hội viên mới");
            _memberToolTip.SetToolTip(tabTopHoiVien, "Xem xếp hạng hội viên theo tổng số tiền đã nạp");
            _memberToolTip.SetToolTip(btnTimKiem, "Lọc danh sách theo nội dung tìm kiếm và bộ lọc hiện tại");
            _memberToolTip.SetToolTip(btnSuaHoiVien, "Cập nhật thông tin hội viên đang chọn");
            _memberToolTip.SetToolTip(btnLamMoi, "Xóa bộ lọc, tải lại danh sách hội viên (Ctrl+R)");
            _memberToolTip.SetToolTip(btnDatLaiTimKiem, "Đặt lại ô tìm kiếm và các bộ lọc về mặc định");
            _memberToolTip.SetToolTip(btnDoiMatKhau, "Đổi mật khẩu cho tài khoản đang chọn");
            if (_btnCapLaiMatKhau != null)
                _memberToolTip.SetToolTip(_btnCapLaiMatKhau, "Admin/Staff cấp lại mật khẩu mới cho hội viên quên mật khẩu (không cần mật khẩu cũ, có ghi Audit Log)");
            if (_btnDoiDiem != null)
                _memberToolTip.SetToolTip(_btnDoiDiem, "Quy đổi điểm thưởng Loyalty thành tiền mặt cộng trực tiếp vào ví hội viên (tối thiểu 50 điểm)");
            _memberToolTip.SetToolTip(btnTaiLaiLichSu, "Tải lại lịch sử giao dịch ví của hội viên đang chọn");
            _memberToolTip.SetToolTip(btnCong20k, "Nạp nhanh 20.000 VNĐ");
            _memberToolTip.SetToolTip(btnCong50k, "Nạp nhanh 50.000 VNĐ");
            _memberToolTip.SetToolTip(btnCong100k, "Nạp nhanh 100.000 VNĐ");
            _memberToolTip.SetToolTip(btnCong200k, "Nạp nhanh 200.000 VNĐ");
            _memberToolTip.SetToolTip(btnCong500k, "Đặt số tiền nạp 500.000 VNĐ (thưởng 20%)");
            _memberToolTip.SetToolTip(btnCong1M, "Đặt số tiền nạp 1.000.000 VNĐ (thưởng 50%)");
            _memberToolTip.SetToolTip(btnCong2M, "Đặt số tiền nạp 2.000.000 VNĐ (thưởng 100%)");
            _memberToolTip.SetToolTip(btnCongDong, "Hiện QR nhóm Zalo & Fanpage phòng máy cho hội viên quét");
            _memberToolTip.SetToolTip(txtSoTienNap, "Nạp từ 500K thưởng 20% - từ 1.000K thưởng 50% - từ 2.000K thưởng 100%");

            // Phím tắt: Ctrl+F tìm kiếm, Ctrl+N tạo mới, Ctrl+R tải lại danh sách,
            // Ctrl+D/Ctrl+M mở tab Danh sách hội viên, Ctrl+H mở tab Lịch sử ví, Ctrl+T mở tab Top hội viên.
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
                        "Tài khoản hội viên không có quyền truy cập màn hình Quản lý hội viên!",
                        "Không đủ quyền truy cập",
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
                Text = "Hạng thẻ:"
            };
            cboLocHangThe.Location = new Point(82, 44);
            cboLocHangThe.Size = new Size(130, 23);
            lblLocVaiTro = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Location = new Point(230, 47),
                Text = "Vai trò:"
            };
            cboLocVaiTro = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F),
                Location = new Point(285, 44),
                Size = new Size(130, 23)
            };
            cboLocVaiTro.Items.AddRange(new object[] { "Tất cả", "Member", "Staff", "Admin" });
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
            tabDanhSach = new TabPage("Danh Sách Hội Viên") { Name = "tabDanhSach" };
            tabLichSuVi = new TabPage("Lịch Sử Giao Dịch Ví") { Name = "tabLichSuVi" };
            tabTopHoiVien = new TabPage("Top 5 Hội Viên") { Name = "tabTopHoiVien" };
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
                Text = "Lịch sử giao dịch ví: Chưa chọn hội viên",
                Name = "lblLichSuUser"
            };
            btnTaiLaiLichSu = new Button
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(615, 8),
                Size = new Size(135, 28),
                Text = "Tải lại lịch sử",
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
                Text = "Tổng nạp thực: 0 VNĐ  |  Tổng khuyến mãi: 0 VNĐ  |  Tổng vào ví: 0 VNĐ"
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
                Text = "Bảng xếp hạng Top 5 hội viên (LINQ)",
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
                Text = "Top 5 Hội Viên Có Số Dư Ví Cao Nhất",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            grpTopNapTien = new GroupBox
            {
                Dock = DockStyle.Fill,
                Text = "Top 5 Hội Viên Nạp Tiền Nhiều Nhất",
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
            btnXoaHoiVien.Text = "Khóa / Mở khóa";
            btnKhoaThe = btnXoaHoiVien;
            btnMoThe = btnXoaHoiVien;

            BuildLoyaltyAndResetControls();
        }

        private void BuildLoyaltyAndResetControls()
        {
            // Mở rộng khung Đổi Mật Khẩu để bổ sung nút Cấp Lại Mật Khẩu tại quầy (Admin/Staff)
            grpDoiMatKhau.Size = new Size(330, 214);
            _btnCapLaiMatKhau = new Button
            {
                Name = "btnCapLaiMatKhau",
                Text = "CẤP LẠI MẬT KHẨU (QUẦY)",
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

            // Khung Tích Điểm & Đổi Thưởng (LoyaltyReward) đặt trong pnlLeft (AutoScroll = true)
            _grpDiemThuong = new GroupBox
            {
                Name = "grpDiemThuong",
                Text = "Tích Điểm & Đổi Thưởng (Loyalty)",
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
                Text = "Điểm hiện có: 0 điểm (Chưa chọn hội viên)"
            };

            var lblDiemDoi = new Label
            {
                Name = "lblDiemDoi",
                AutoSize = true,
                Location = new Point(14, 68),
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                Text = "Điểm đổi:"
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
                Text = $"= +{LoyaltyReward.RedeemPointsToCash(LoyaltyReward.MinimumRedeemPoints):N0} VNĐ"
            };

            _btnDoiDiem = new Button
            {
                Name = "btnDoiDiem",
                Text = "ĐỔI ĐIỂM RA TIỀN VÍ",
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
                btnXoaHoiVien.Text = "Khóa / Mở khóa";
                btnXoaHoiVien.BackColor = Color.FromArgb(178, 34, 34);
                return;
            }

            if (user.IsActive)
            {
                btnXoaHoiVien.Text = "Khóa Tài Khoản";
                btnXoaHoiVien.BackColor = Color.FromArgb(178, 34, 34);
            }
            else
            {
                btnXoaHoiVien.Text = "Mở Khóa TK";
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
                    SoDuVi = $"{u.Balance:N0} VNĐ",
                    TrangThai = u.IsActive ? "Hoạt động" : "Đã khóa"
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
                    TongTienNap = $"{u.TotalTopUpAmount:N0} VNĐ",
                    HangThe = u.MemberTier
                }).ToList();
                ApplyTopTopUpGridStyle();

                string topBalanceName = DBUser.GetTopMembersByBalance(_userList, 1)
                    .FirstOrDefault()?.Username ?? "Chưa có";
                string topTopUpName = topTopUp.FirstOrDefault()?.Username ?? "Chưa có";
                if (lblTopSummary != null && !lblTopSummary.IsDisposed)
                    lblTopSummary.Text = $"Top số dư: {topBalanceName}  |  Top nạp tiền: {topTopUpName}";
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
                    lblLichSuUser.Text = "Lịch sử giao dịch ví: Chưa chọn hội viên";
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

                lblLichSuUser.Text = $"Lịch sử giao dịch ví: {requestedUsername}";
                dgvLichSuVi.DataSource = transactions.Select(t =>
                {
                    bool isBonus = DBUser.IsPromoBonusTransaction(t.PaymentMethod);
                    string type = t.TransactionType switch
                    {
                        "TopUp" => isBonus ? "Khuyến mãi tặng" : "Nạp tiền gốc",
                        "SessionPayment" => "Thanh toán giờ chơi",
                        "Refund" => "Hoàn tiền",
                        "Adjustment" => "Điều chỉnh",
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
                    _messageBox($"Không thể tải lịch sử giao dịch ví: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                ["Hang"] = "Hạng",
                ["TenDangNhap"] = "Tên đăng nhập",
                ["HoVaTen"] = "Họ và tên",
                ["HangThe"] = "Hạng thẻ",
                ["SoDuVi"] = "Số dư ví (VNĐ)",
                ["TrangThai"] = "Trạng thái"
            }, "SoDuVi");
        }

        private void ApplyTopTopUpGridStyle()
        {
            if (dgvTopNapTien == null || dgvTopNapTien.IsDisposed)
                return;

            ApplyGridHeaders(dgvTopNapTien, new Dictionary<string, string>
            {
                ["Hang"] = "Hạng",
                ["TenDangNhap"] = "Tên đăng nhập",
                ["HoVaTen"] = "Họ và tên",
                ["SoLanNap"] = "Số lần nạp",
                ["TongTienNap"] = "Tổng tiền nạp thực (VNĐ, không gồm KM)",
                ["HangThe"] = "Hạng thẻ"
            }, "SoLanNap", "TongTienNap");
        }

        private void StyleWalletGrid()
        {
            ApplyGridHeaders(dgvLichSuVi, new Dictionary<string, string>
            {
                ["MaGD"] = "Mã GD",
                ["LoaiGiaoDich"] = "Loại giao dịch",
                ["SoTien"] = "Số tiền (VNĐ)",
                ["SoDuTruoc"] = "Số dư trước (VNĐ)",
                ["SoDuSau"] = "Số dư sau (VNĐ)",
                ["HinhThuc"] = "Hình thức",
                ["MoTa"] = "Mô tả",
                ["ThoiGian"] = "Thời gian"
            }, "SoTien", "SoDuTruoc", "SoDuSau");

            if (dgvLichSuVi.Columns["MaGD"] is DataGridViewColumn idColumn)
                idColumn.FillWeight = 45;
            if (dgvLichSuVi.Columns["MoTa"] is DataGridViewColumn descColumn)
                descColumn.FillWeight = 160;

            foreach (DataGridViewRow row in dgvLichSuVi.Rows)
            {
                string type = row.Cells["LoaiGiaoDich"].Value?.ToString() ?? string.Empty;
                if (type == "Nạp tiền gốc")
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(232, 245, 233);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(27, 94, 32);
                }
                else if (type == "Khuyến mãi tặng")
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
            _lblWalletTotals.Text = $"Tổng nạp thực: {cash:N0} VNĐ  |  Tổng khuyến mãi: {bonus:N0} VNĐ  |  Tổng vào ví: {cash + bonus:N0} VNĐ";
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
                lblKhuyenMaiPreview.Text = "Nhập số tiền nạp để xem khuyến mãi.";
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
                $" | Tích +{earnPoints:N0} điểm ({tier})";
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
                _messageBox($"Lỗi tải danh sách hội viên: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                _messageBox($"Lỗi tải danh sách hội viên: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                    SoDienThoai = string.IsNullOrWhiteSpace(u.PhoneNumber) ? "Chưa khai báo" : u.PhoneNumber,
                    SoCCCD = string.IsNullOrWhiteSpace(u.CitizenId) ? "Chưa khai báo" : u.CitizenId,
                    VaiTro = u.Role,
                    SoDuVi = $"{u.Balance:N0} VNĐ",
                    HangThe = u.MemberTier,
                    DiemThuong = u.LoyaltyPoints,
                    NgayTao = u.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                    TrangThai = u.IsActive ? "Hoạt động" : "Đã khóa"
                }).ToList();

                dgvHoiVien.DataSource = displayData;

                if (dgvHoiVien.Columns["MaHoiVien"] is DataGridViewColumn col1) col1.HeaderText = "Mã";
                if (dgvHoiVien.Columns["TenDangNhap"] is DataGridViewColumn col2) col2.HeaderText = "Tên Đăng Nhập";
                if (dgvHoiVien.Columns["HoVaTen"] is DataGridViewColumn col3) col3.HeaderText = "Họ và Tên";
                if (dgvHoiVien.Columns["SoDienThoai"] is DataGridViewColumn colPhone) colPhone.HeaderText = "Số Điện Thoại";
                if (dgvHoiVien.Columns["SoCCCD"] is DataGridViewColumn colCccd) colCccd.HeaderText = "Số CCCD/CMND";
                if (dgvHoiVien.Columns["VaiTro"] is DataGridViewColumn col4) col4.HeaderText = "Vai Trò";
                if (dgvHoiVien.Columns["SoDuVi"] is DataGridViewColumn col5) col5.HeaderText = "Số Dư Ví";
                if (dgvHoiVien.Columns["HangThe"] is DataGridViewColumn col6) col6.HeaderText = "Hạng Thẻ";
                if (dgvHoiVien.Columns["DiemThuong"] is DataGridViewColumn colPts)
                {
                    colPts.HeaderText = "Điểm Thưởng";
                    colPts.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                if (dgvHoiVien.Columns["NgayTao"] is DataGridViewColumn col7) col7.HeaderText = "Ngày Đăng Ký";
                if (dgvHoiVien.Columns["TrangThai"] is DataGridViewColumn col8) col8.HeaderText = "Trạng Thái";

                foreach (DataGridViewRow row in dgvHoiVien.Rows)
                {
                    if (string.Equals(row.Cells["TrangThai"].Value?.ToString(), "Đã khóa", StringComparison.Ordinal))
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

            lblTongHoiVien.Text = $"Tổng hội viên: {total}";
            lblTongSoDuVi.Text = $"Tổng quỹ ví: {totalBalance:N0} VNĐ";
            lblHoiVienVip.Text = $"Hội viên VIP (Gold/Silver): {vipCount}";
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
            txtPassword.PlaceholderText = "Tối thiểu 6 ký tự";
            txtFullName.Clear();
            txtPhoneNumber.Clear();
            txtCccd.Clear();
            cboRole.SelectedItem = "Member";
            cboMemberTier.SelectedItem = "Standard";
            SetBalanceEditable(true, DBUser.MinimumMemberInitialBalance.ToString("F0", CultureInfo.InvariantCulture));
            txtDoiMatKhauUser.Clear();
            lblDangChon.Text = "Tài khoản nhận: Chưa chọn tài khoản";
            UpdateLockButtonState(null);
            UpdateLoyaltyAndResetControls(null);
            UpdateDepositPromotionPreview();
            dgvLichSuVi.DataSource = null;
            UpdateWalletTotals(Array.Empty<WalletTransaction>());
            lblLichSuUser.Text = "Lịch sử giao dịch ví: Chưa chọn hội viên";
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
                txtPassword.PlaceholderText = "Để trống (dùng khung Đổi Mật Khẩu)";
                txtFullName.Text = _selectedUser.FullName;
                txtPhoneNumber.Text = _selectedUser.PhoneNumber ?? string.Empty;
                txtCccd.Text = _selectedUser.CitizenId ?? string.Empty;
                cboMemberTier.SelectedItem = _selectedUser.MemberTier;
                cboRole.SelectedItem = _selectedUser.Role;
                SetBalanceEditable(false, $"{_selectedUser.Balance:N0} VNĐ");

                txtDoiMatKhauUser.Text = _selectedUser.Username;
                lblDangChon.Text = $"Tài khoản nhận: {_selectedUser.Username} ({_selectedUser.FullName})";
                UpdateLockButtonState(_selectedUser);
                UpdateLoyaltyAndResetControls(_selectedUser);
                UpdateDepositPromotionPreview();
                lblLichSuUser.Text = $"Lịch sử giao dịch ví: {_selectedUser.Username} ({_selectedUser.FullName})";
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
                lblDangChon.Text = "Tài khoản nhận: Chưa chọn tài khoản";

                string hint = sameUsername
                    ? $"Đang chọn tài khoản '{previousUsername}'. Hệ thống đã chuyển sang chế độ tạo mới — vui lòng nhập Username mới, mật khẩu và Số dư ban đầu rồi bấm 'Thêm Mới'."
                    : "Ô Số dư ví trước đó đang khóa theo dòng đã chọn. Hệ thống đã mở khóa về mặc định 10.000 VNĐ — vui lòng kiểm tra lại số dư ban đầu rồi bấm 'Thêm Mới' lần nữa.";
                _messageBox(hint, "Chế độ tạo tài khoản mới", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                _messageBox("Nhân viên (Staff) không có quyền tạo tài khoản Quản trị viên (Admin)!", "Không đủ quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string requestedTier = cboMemberTier.SelectedItem?.ToString() ?? "Standard";

            if (!TryParseBalanceText(txtBalance.Text, out decimal initialBalance))
            {
                _messageBox(
                    "Số dư ban đầu không hợp lệ! Vui lòng nhập số hợp lệ (hội viên tối thiểu 10.000 VNĐ).",
                    "Kiểm tra dữ liệu",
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
                    "Theo quy định Nghị định 72/2013/NĐ-CP & 27/2018/NĐ-CP, bắt buộc phải khai báo CCCD/CMND khi tạo tài khoản hội viên!",
                    "Thiếu số CCCD/CMND",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtCccd.Focus();
                return;
            }

            if (!DBUser.IsValidCitizenId(cccd))
            {
                _messageBox(
                    "Số CCCD/CMND không đúng định dạng! Vui lòng nhập đúng 12 chữ số (CCCD) hoặc 9 chữ số (CMND cũ).",
                    "CCCD/CMND không hợp lệ",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtCccd.Focus();
                txtCccd.SelectAll();
                return;
            }

            if (_dbUser.IsCitizenIdExists(cccd))
            {
                _messageBox(
                    "Số CCCD/CMND này đã được đăng ký cho một tài khoản khác trong hệ thống!",
                    "Trùng lặp CCCD/CMND",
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
                        "Số điện thoại không đúng định dạng di động Việt Nam (10 số, bắt đầu bằng 03, 05, 07, 08, 09)!",
                        "Số điện thoại không hợp lệ",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtPhoneNumber.Focus();
                    txtPhoneNumber.SelectAll();
                    return;
                }

                if (_dbUser.IsPhoneNumberExists(phone))
                {
                    _messageBox(
                        "Số điện thoại này đã được đăng ký cho một tài khoản khác trong hệ thống!",
                        "Trùng lặp Số điện thoại",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtPhoneNumber.Focus();
                    txtPhoneNumber.SelectAll();
                    return;
                }
            }

            if (!DBUser.ValidateMemberInput(txtUsername.Text, txtFullName.Text, txtPassword.Text, initialBalance, role, cccd, phone, out string validationError, requireCitizenId: true))
            {
                _messageBox(validationError, "Không thể tạo tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (validationError.Contains("Số dư", StringComparison.OrdinalIgnoreCase))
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
                    _messageBox(errorMessage, "Không thể tạo tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _messageBox(
                    $"Tạo tài khoản '{newUser.Username}' thành công!\nHạng thẻ: {newUser.MemberTier} | Số dư: {newUser.Balance:N0} VNĐ",
                    "Thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                OnMemberChanged?.Invoke($"Đã thêm tài khoản: {newUser.Username}");
                await LoadDataAsync();
                ResetEditorToCreateMode();
            }
            catch (Exception ex)
            {
                _messageBox($"Lỗi tạo tài khoản: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task BtnSuaHoiVien_ClickAsync()
        {
            if (_selectedUser == null || !int.TryParse(txtUserId.Text, out int id))
            {
                _messageBox("Vui lòng chọn hội viên cần sửa từ bảng!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!string.IsNullOrEmpty(txtPassword.Text))
            {
                _messageBox(
                    "Nút 'Cập Nhật' không dùng để đổi mật khẩu. Vui lòng xóa ô Mật khẩu hoặc dùng khung 'Đổi Mật Khẩu Hội Viên' bên dưới.",
                    "Lưu ý bảo mật",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtPassword.Clear();
                return;
            }

            if (IsStaffSession)
            {
                if (string.Equals(_selectedUser.Role, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    _messageBox("Nhân viên (Staff) không có quyền sửa tài khoản Quản trị viên (Admin)!", "Không đủ quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (string.Equals(cboRole.SelectedItem?.ToString(), "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    _messageBox("Nhân viên (Staff) không được nâng quyền tài khoản lên Quản trị viên (Admin)!", "Không đủ quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    cboRole.SelectedItem = _selectedUser.Role;
                    return;
                }
            }

            string role = cboRole.SelectedItem?.ToString() ?? "Member";
            string cccd = txtCccd.Text.Trim();

            if (string.Equals(role, "Member", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(cccd))
            {
                _messageBox(
                    "Theo quy định Nghị định 72/2013/NĐ-CP & 27/2018/NĐ-CP, bắt buộc phải khai báo CCCD/CMND cho tài khoản hội viên!",
                    "Thiếu số CCCD/CMND",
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
                        "Số CCCD/CMND không đúng định dạng! Vui lòng nhập đúng 12 chữ số (CCCD) hoặc 9 chữ số (CMND cũ).",
                        "CCCD/CMND không hợp lệ",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtCccd.Focus();
                    return;
                }

                if (_dbUser.IsCitizenIdExists(cccd, id))
                {
                    _messageBox(
                        "Số CCCD/CMND này đã thuộc về tài khoản khác trong hệ thống!",
                        "Trùng lặp CCCD/CMND",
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
                        "Số điện thoại không đúng định dạng di động Việt Nam (10 số, bắt đầu bằng 03, 05, 07, 08, 09)!",
                        "Số điện thoại không hợp lệ",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtPhoneNumber.Focus();
                    return;
                }

                if (_dbUser.IsPhoneNumberExists(phone, id))
                {
                    _messageBox(
                        "Số điện thoại này đã thuộc về tài khoản khác trong hệ thống!",
                        "Trùng lặp Số điện thoại",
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
                    _messageBox($"Cập nhật hội viên {user.Username} thành công!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    OnMemberChanged?.Invoke($"Đã cập nhật tài khoản: {user.Username}");
                    await LoadDataAsync(id);
                }
                else
                {
                    _messageBox("Không tìm thấy tài khoản cần cập nhật (có thể đã bị xóa).", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await LoadDataAsync();
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                _messageBox(ex.Message, "Kiểm tra thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                _messageBox($"Lỗi cập nhật hội viên: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task BtnKhoaMoKhoa_ClickAsync()
        {
            if (_selectedUser == null || !int.TryParse(txtUserId.Text, out int id))
            {
                _messageBox("Vui lòng chọn tài khoản cần khóa hoặc mở khóa!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedUser.IsActive && CurrentUserSession.IsLoggedIn && _selectedUser.UserId == CurrentUserSession.UserId)
            {
                _messageBox("Không thể tự khóa tài khoản đang đăng nhập!", "Không thể thực hiện", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedUser.IsActive &&
                string.Equals(_selectedUser.Username, "admin", StringComparison.OrdinalIgnoreCase))
            {
                _messageBox("Không thể khóa tài khoản quản trị mặc định (admin)!", "Không thể thực hiện", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (CurrentUserSession.IsLoggedIn && CurrentUserSession.IsStaff &&
                string.Equals(_selectedUser.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                _messageBox("Nhân viên (Staff) không có quyền khóa/mở khóa tài khoản Quản trị viên (Admin)!", "Không đủ quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int targetUserId = _selectedUser.UserId;
            string targetUsername = _selectedUser.Username;
            bool nextActiveState = !_selectedUser.IsActive;
            string action = nextActiveState ? "mở khóa" : "khóa";
            string detail = nextActiveState
                ? "Tài khoản sẽ được phép đăng nhập và sử dụng máy trở lại."
                : "Tài khoản sẽ không thể đăng nhập hoặc mở máy cho đến khi được mở khóa.";
            var confirm = _messageBox(
                $"Bạn có chắc chắn muốn {action} tài khoản '{targetUsername}'?\n{detail}",
                "Xác nhận khóa / mở khóa",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
                return;

            try
            {
                bool ok = await _dbUser.SetUserActiveStatusAsync(targetUserId, nextActiveState);
                if (!ok)
                {
                    _messageBox("Không thể cập nhật trạng thái tài khoản. Vui lòng kiểm tra cơ sở dữ liệu đã chạy Database.sql và có cột IsActive.", "Cập nhật thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string resultMessage = nextActiveState ? "đã được mở khóa" : "đã bị khóa";
                _messageBox($"Tài khoản '{targetUsername}' {resultMessage} thành công.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                OnMemberChanged?.Invoke($"Tài khoản {targetUsername} {resultMessage}");
                await LoadDataAsync(targetUserId);
                await LoadTopMembersAsync();
            }
            catch (Exception ex)
            {
                _messageBox($"Lỗi cập nhật trạng thái tài khoản: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task BtnNapTien_ClickAsync()
        {
            if (_selectedUser == null)
            {
                _messageBox("Vui lòng chọn một tài khoản hội viên từ danh sách để nạp tiền!", "Chưa chọn tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!_selectedUser.IsActive)
            {
                _messageBox("Tài khoản này đang bị khóa. Vui lòng mở khóa tài khoản trước khi nạp tiền!", "Tài khoản bị khóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!TryParseBalanceText(txtSoTienNap.Text, out decimal amount) ||
                amount <= 0 ||
                amount > DBUser.MaximumTopUpAmount ||
                decimal.Round(amount, 2) != amount)
            {
                _messageBox("Số tiền nạp không hợp lệ! Vui lòng nhập số tiền từ 1 VNĐ đến 50,000,000 VNĐ (tối đa 2 chữ số thập phân).", "Lỗi nhập tiền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string hinhThuc = cboHinhThucNap.SelectedItem?.ToString() ?? "Tiền mặt tại quầy";
            var promo = DepositPromotionEngine.Calculate(amount);

            string confirmText = $"Xác nhận nạp {amount:N0} VNĐ vào ví của hội viên: {_selectedUser.Username}?\nHình thức: {hinhThuc}";
            if (promo.HasBonus)
            {
                confirmText += $"\nKhuyến mãi: +{promo.BonusAmount:N0} VNĐ ({promo.BonusPercent:0.##}%)" +
                               $"\nTổng tiền vào ví: {promo.TotalCredited:N0} VNĐ";
            }

            var confirm = _messageBox(
                confirmText,
                "Xác nhận giao dịch ví",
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
                            ? $"Nạp thành công {amount:N0} VNĐ (+{bonusAmount:N0} KM) cho {targetUsername}!"
                            : $"Nạp thành công {amount:N0} VNĐ cho {targetUsername}!";
                        _messageBox(successText, "Giao dịch thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    OnBalanceTopUpSuccess?.Invoke(targetUsername, promo.TotalCredited);
                    OnMemberChanged?.Invoke(promo.HasBonus
                        ? $"Đã nạp {amount:N0} VNĐ (+{promo.BonusAmount:N0} KM) cho {targetUsername}"
                        : $"Đã nạp {amount:N0} VNĐ cho {targetUsername}");
                    await LoadDataAsync(targetUserId);
                    await LoadTopMembersAsync();
                    if (tabMain.SelectedTab == tabLichSuVi)
                        await LoadWalletTransactionsForSelectedUserAsync();
                }
                else
                {
                    _messageBox("Không thể nạp tiền cho tài khoản này (tài khoản không tồn tại hoặc số tiền không hợp lệ).", "Nạp tiền thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                _messageBox($"Lỗi nạp tiền: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                        $"Đổi mật khẩu cho tài khoản '{username}' thành công (đã mã hóa PBKDF2)!",
                        "Thành công",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    txtMatKhauCu.Clear();
                    txtMatKhauMoi.Clear();
                    int? targetId = _userList.FirstOrDefault(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase))?.UserId;
                    await LoadDataAsync(targetId);
                }
                else
                {
                    _messageBox(errorMessage, "Đổi mật khẩu thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                _messageBox($"Lỗi đổi mật khẩu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateLoyaltyPreview()
        {
            if (_nudDiemDoi == null || _lblQuyDoiPreview == null)
                return;

            int pts = (int)_nudDiemDoi.Value;
            decimal cash = LoyaltyReward.RedeemPointsToCash(pts);
            _lblQuyDoiPreview.Text = $"= +{cash:N0} VNĐ";
        }

        private void UpdateLoyaltyAndResetControls(AppUser? user)
        {
            if (_lblDiemHienCo != null && _nudDiemDoi != null && _btnDoiDiem != null)
            {
                if (user == null)
                {
                    _lblDiemHienCo.Text = "Điểm hiện có: 0 điểm (Chưa chọn hội viên)";
                    _btnDoiDiem.Enabled = false;
                }
                else
                {
                    double mult = LoyaltyReward.GetTierMultiplier(user.MemberTier);
                    decimal cashEquivalent = LoyaltyReward.RedeemPointsToCash(user.LoyaltyPoints);
                    _lblDiemHienCo.Text = $"Điểm hiện có: {user.LoyaltyPoints:N0} điểm (~{cashEquivalent:N0}đ)\nHạng {user.MemberTier} (hệ số tích điểm x{mult:0.#})";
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
                _messageBox("Vui lòng chọn tài khoản hội viên để đổi điểm thưởng!", "Chưa chọn tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!_selectedUser.IsActive)
            {
                _messageBox("Tài khoản đang bị khóa, không thể quy đổi điểm thưởng.", "Tài khoản bị khóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int points = (int)_nudDiemDoi.Value;
            if (points < LoyaltyReward.MinimumRedeemPoints)
            {
                _messageBox($"Số điểm quy đổi tối thiểu là {LoyaltyReward.MinimumRedeemPoints} điểm.", "Điểm chưa đủ mức tối thiểu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedUser.LoyaltyPoints < points)
            {
                _messageBox($"Hội viên '{_selectedUser.Username}' chỉ có {_selectedUser.LoyaltyPoints:N0} điểm, không đủ để đổi {points:N0} điểm.", "Không đủ điểm thưởng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            decimal cashPreview = LoyaltyReward.RedeemPointsToCash(points);
            var confirm = _messageBox(
                $"Xác nhận quy đổi {points:N0} điểm thưởng của hội viên '{_selectedUser.Username}' thành +{cashPreview:N0} VNĐ cộng vào ví?",
                "Xác nhận đổi điểm thưởng",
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
                    _messageBox(err, "Đổi điểm thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _messageBox(
                    $"Đã quy đổi {points:N0} điểm thưởng thành +{cashCredited:N0} VNĐ vào ví của '{targetUsername}'!",
                    "Đổi điểm thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                OnBalanceTopUpSuccess?.Invoke(targetUsername, cashCredited);
                OnMemberChanged?.Invoke($"Đổi {points:N0} điểm thưởng (+{cashCredited:N0}đ) cho {targetUsername}");
                await LoadDataAsync(targetUserId);
                if (tabMain.SelectedTab == tabLichSuVi)
                    await LoadWalletTransactionsForSelectedUserAsync();
            }
            catch (Exception ex)
            {
                _messageBox($"Lỗi đổi điểm thưởng: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                _messageBox("Vui lòng chọn tài khoản cần cấp lại mật khẩu từ bảng hội viên!", "Chưa chọn tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            {
                _messageBox("Vui lòng nhập Mật khẩu mới (tối thiểu 6 ký tự) vào ô 'Mật khẩu mới' trước khi cấp lại!", "Mật khẩu mới chưa hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtMatKhauMoi.Focus();
                return false;
            }

            string actorRole = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Role : "Admin";
            string actorUsername = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "admin";
            int? actorUserId = CurrentUserSession.IsLoggedIn ? CurrentUserSession.UserId : null;

            if (!DBUser.CanResetTargetPassword(actorRole, target.Role, out string rbacErr))
            {
                _messageBox(rbacErr, "Không đủ quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            var confirm = _messageBox(
                $"Xác nhận CẤP LẠI MẬT KHẨU tại quầy cho tài khoản '{target.Username}' ({target.FullName} — {target.Role})?\nThao tác này không yêu cầu mật khẩu cũ và sẽ được ghi vào Nhật ký hệ thống (Audit Log).",
                "Xác nhận cấp lại mật khẩu",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes)
                return false;

            try
            {
                var (ok, err) = await _dbUser.AdminResetPasswordAsync(target.UserId, newPassword, actorRole, actorUsername, actorUserId);
                if (!ok)
                {
                    _messageBox(err, "Cấp lại mật khẩu thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }

                txtMatKhauCu.Clear();
                txtMatKhauMoi.Clear();
                _messageBox(
                    $"Đã cấp lại mật khẩu mới (PBKDF2) cho tài khoản '{target.Username}' thành công!\nSự kiện đã được ghi vào Nhật ký hệ thống (Audit Log).",
                    "Cấp lại mật khẩu thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                OnMemberChanged?.Invoke($"Đã cấp lại mật khẩu cho {target.Username}");
                await LoadDataAsync(target.UserId);
                return true;
            }
            catch (Exception ex)
            {
                _messageBox($"Lỗi cấp lại mật khẩu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private async Task BtnCapLaiMatKhau_ClickAsync()
        {
            await ResetSelectedPasswordAtCounterAsync(txtMatKhauMoi.Text);
        }
    }
}