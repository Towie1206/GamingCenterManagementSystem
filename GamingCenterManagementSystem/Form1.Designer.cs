namespace GamingCenterManagementSystem
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeManagedResources();
                if (components != null)
                {
                    components.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            pnlHeader = new Panel();
            btnDangXuat = new Button();
            lblCurrentUser = new Label();
            lblLeaderRole = new Label();
            lblMainTitle = new Label();
            pnlNav = new Panel();
            btnLamMoiSoDo = new Button();
            btnCenterSettings = new Button();
            btnBanGiaoCa = new Button();
            btnAiAdvisor = new Button();
            btnChatHub = new Button();
            btnClientMode = new Button();
            btnNavBilling = new Button();
            btnNavTournament = new Button();
            btnNavMember = new Button();
            btnNavStation = new Button();
            pnlLegend = new Panel();
            lblRealtimeSummary = new Label();
            lblLegendTournament = new Label();
            lblLegendMaintenance = new Label();
            lblLegendInUse = new Label();
            lblLegendAvailable = new Label();
            lblLegendTitle = new Label();
            pnlRight = new Panel();
            grpDieuKhienPhien = new GroupBox();
            lblKetQuaTinhTien = new Label();
            btnChatStation = new Button();
            btnDieuKhienMay = new Button();
            btnBaoTri = new Button();
            btnDongMay = new Button();
            btnGoiMon = new Button();
            btnMoMay = new Button();
            cboGoiCuoc = new ComboBox();
            lblGoiCuoc = new Label();
            cboKhachHang = new ComboBox();
            lblKhachHang = new Label();
            lblCauHinhMay = new Label();
            lblGiaGio = new Label();
            lblKhuVucMay = new Label();
            lblTrangThaiMay = new Label();
            lblMayDangChon = new Label();
            pnlCenter = new Panel();
            flpDanhSachMay = new FlowLayoutPanel();
            pnlHeader.SuspendLayout();
            pnlNav.SuspendLayout();
            pnlLegend.SuspendLayout();
            pnlRight.SuspendLayout();
            grpDieuKhienPhien.SuspendLayout();
            pnlCenter.SuspendLayout();
            SuspendLayout();
            // 
            // pnlHeader
            // 
            pnlHeader.BackColor = Color.FromArgb(15, 23, 42);
            pnlHeader.Controls.Add(btnDangXuat);
            pnlHeader.Controls.Add(lblCurrentUser);
            pnlHeader.Controls.Add(lblLeaderRole);
            pnlHeader.Controls.Add(lblMainTitle);
            pnlHeader.Dock = DockStyle.Top;
            pnlHeader.Location = new Point(0, 0);
            pnlHeader.Name = "pnlHeader";
            pnlHeader.Size = new Size(1340, 76);
            pnlHeader.TabIndex = 0;
            // 
            // btnDangXuat
            // 
            btnDangXuat.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDangXuat.BackColor = Color.FromArgb(30, 41, 59);
            btnDangXuat.Cursor = Cursors.Hand;
            btnDangXuat.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
            btnDangXuat.FlatAppearance.BorderSize = 1;
            btnDangXuat.FlatAppearance.MouseOverBackColor = Color.FromArgb(220, 38, 38);
            btnDangXuat.FlatStyle = FlatStyle.Flat;
            btnDangXuat.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnDangXuat.ForeColor = Color.White;
            btnDangXuat.Location = new Point(1214, 20);
            btnDangXuat.Name = "btnDangXuat";
            btnDangXuat.Size = new Size(110, 36);
            btnDangXuat.TabIndex = 3;
            btnDangXuat.Text = "Sign Out";
            btnDangXuat.UseVisualStyleBackColor = false;
            // 
            // lblCurrentUser
            // 
            lblCurrentUser.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblCurrentUser.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblCurrentUser.ForeColor = Color.FromArgb(226, 232, 240);
            lblCurrentUser.Location = new Point(888, 10);
            lblCurrentUser.Name = "lblCurrentUser";
            lblCurrentUser.Size = new Size(316, 56);
            lblCurrentUser.TabIndex = 2;
            lblCurrentUser.Text = "Not signed in";
            lblCurrentUser.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblLeaderRole
            // 
            lblLeaderRole.AutoSize = true;
            lblLeaderRole.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            lblLeaderRole.ForeColor = Color.FromArgb(148, 163, 184);
            lblLeaderRole.Location = new Point(20, 46);
            lblLeaderRole.MaximumSize = new Size(580, 0);
            lblLeaderRole.Name = "lblLeaderRole";
            lblLeaderRole.Size = new Size(490, 18);
            lblLeaderRole.TabIndex = 1;
            lblLeaderRole.Text = "Main Branch — Address not configured  |  Happy Hours 23:00 - 11:00 (-40%)";
            // 
            // lblMainTitle
            // 
            lblMainTitle.AutoSize = true;
            lblMainTitle.Font = new Font("Segoe UI", 14.5F, FontStyle.Bold);
            lblMainTitle.ForeColor = Color.White;
            lblMainTitle.Location = new Point(18, 12);
            lblMainTitle.Name = "lblMainTitle";
            lblMainTitle.Size = new Size(380, 28);
            lblMainTitle.TabIndex = 0;
            lblMainTitle.Text = "CYBER GAMING CENTER — POS MANAGEMENT";
            // 
            // pnlNav
            // 
            pnlNav.BackColor = Color.White;
            pnlNav.Controls.Add(btnLamMoiSoDo);
            pnlNav.Controls.Add(btnCenterSettings);
            pnlNav.Controls.Add(btnBanGiaoCa);
            pnlNav.Controls.Add(btnAiAdvisor);
            pnlNav.Controls.Add(btnChatHub);
            pnlNav.Controls.Add(btnClientMode);
            pnlNav.Controls.Add(btnNavBilling);
            pnlNav.Controls.Add(btnNavTournament);
            pnlNav.Controls.Add(btnNavMember);
            pnlNav.Controls.Add(btnNavStation);
            pnlNav.Dock = DockStyle.Top;
            pnlNav.Location = new Point(0, 76);
            pnlNav.Name = "pnlNav";
            pnlNav.Padding = new Padding(12, 8, 12, 8);
            pnlNav.Size = new Size(1340, 54);
            pnlNav.TabIndex = 1;
            // 
            // btnLamMoiSoDo
            // 
            btnLamMoiSoDo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnLamMoiSoDo.BackColor = Color.White;
            btnLamMoiSoDo.Cursor = Cursors.Hand;
            btnLamMoiSoDo.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnLamMoiSoDo.FlatAppearance.BorderSize = 1;
            btnLamMoiSoDo.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
            btnLamMoiSoDo.FlatStyle = FlatStyle.Flat;
            btnLamMoiSoDo.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnLamMoiSoDo.ForeColor = Color.FromArgb(51, 65, 85);
            btnLamMoiSoDo.Location = new Point(1214, 9);
            btnLamMoiSoDo.Name = "btnLamMoiSoDo";
            btnLamMoiSoDo.Size = new Size(114, 36);
            btnLamMoiSoDo.TabIndex = 8;
            btnLamMoiSoDo.Text = "Refresh (F5)";
            btnLamMoiSoDo.UseVisualStyleBackColor = false;
            // 
            // btnCenterSettings
            // 
            btnCenterSettings.BackColor = Color.White;
            btnCenterSettings.Cursor = Cursors.Hand;
            btnCenterSettings.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnCenterSettings.FlatAppearance.BorderSize = 1;
            btnCenterSettings.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 246, 255);
            btnCenterSettings.FlatStyle = FlatStyle.Flat;
            btnCenterSettings.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnCenterSettings.ForeColor = Color.FromArgb(15, 23, 42);
            btnCenterSettings.Location = new Point(932, 9);
            btnCenterSettings.Name = "btnCenterSettings";
            btnCenterSettings.Size = new Size(112, 36);
            btnCenterSettings.TabIndex = 8;
            btnCenterSettings.Text = "Center Settings";
            btnCenterSettings.UseVisualStyleBackColor = false;
            // 
            // btnBanGiaoCa
            // 
            btnBanGiaoCa.BackColor = Color.White;
            btnBanGiaoCa.Cursor = Cursors.Hand;
            btnBanGiaoCa.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnBanGiaoCa.FlatAppearance.BorderSize = 1;
            btnBanGiaoCa.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 246, 255);
            btnBanGiaoCa.FlatStyle = FlatStyle.Flat;
            btnBanGiaoCa.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnBanGiaoCa.ForeColor = Color.FromArgb(15, 23, 42);
            btnBanGiaoCa.Location = new Point(822, 9);
            btnBanGiaoCa.Name = "btnBanGiaoCa";
            btnBanGiaoCa.Size = new Size(104, 36);
            btnBanGiaoCa.TabIndex = 7;
            btnBanGiaoCa.Text = "Shift Handover";
            btnBanGiaoCa.UseVisualStyleBackColor = false;
            // 
            // btnAiAdvisor
            // 
            btnAiAdvisor.BackColor = Color.FromArgb(238, 242, 255);
            btnAiAdvisor.Cursor = Cursors.Hand;
            btnAiAdvisor.FlatAppearance.BorderColor = Color.FromArgb(199, 210, 254);
            btnAiAdvisor.FlatAppearance.BorderSize = 1;
            btnAiAdvisor.FlatAppearance.MouseOverBackColor = Color.FromArgb(224, 231, 255);
            btnAiAdvisor.FlatStyle = FlatStyle.Flat;
            btnAiAdvisor.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnAiAdvisor.ForeColor = Color.FromArgb(55, 48, 163);
            btnAiAdvisor.Location = new Point(728, 9);
            btnAiAdvisor.Name = "btnAiAdvisor";
            btnAiAdvisor.Size = new Size(88, 36);
            btnAiAdvisor.TabIndex = 6;
            btnAiAdvisor.Text = "AI Advisor";
            btnAiAdvisor.UseVisualStyleBackColor = false;
            // 
            // btnChatHub
            // 
            btnChatHub.BackColor = Color.White;
            btnChatHub.Cursor = Cursors.Hand;
            btnChatHub.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnChatHub.FlatAppearance.BorderSize = 1;
            btnChatHub.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
            btnChatHub.FlatStyle = FlatStyle.Flat;
            btnChatHub.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnChatHub.ForeColor = Color.FromArgb(15, 23, 42);
            btnChatHub.Location = new Point(626, 9);
            btnChatHub.Name = "btnChatHub";
            btnChatHub.Size = new Size(96, 36);
            btnChatHub.TabIndex = 5;
            btnChatHub.Text = "Desk Chat";
            btnChatHub.UseVisualStyleBackColor = false;
            // 
            // btnClientMode
            // 
            btnClientMode.BackColor = Color.FromArgb(29, 78, 216);
            btnClientMode.Cursor = Cursors.Hand;
            btnClientMode.FlatAppearance.BorderSize = 0;
            btnClientMode.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 64, 175);
            btnClientMode.FlatStyle = FlatStyle.Flat;
            btnClientMode.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnClientMode.ForeColor = Color.White;
            btnClientMode.Location = new Point(512, 9);
            btnClientMode.Name = "btnClientMode";
            btnClientMode.Size = new Size(108, 36);
            btnClientMode.TabIndex = 4;
            btnClientMode.Text = "Client Station";
            btnClientMode.UseVisualStyleBackColor = false;
            // 
            // btnNavBilling
            // 
            btnNavBilling.BackColor = Color.FromArgb(248, 250, 252);
            btnNavBilling.Cursor = Cursors.Hand;
            btnNavBilling.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240);
            btnNavBilling.FlatAppearance.BorderSize = 1;
            btnNavBilling.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 246, 255);
            btnNavBilling.FlatStyle = FlatStyle.Flat;
            btnNavBilling.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnNavBilling.ForeColor = Color.FromArgb(15, 23, 42);
            btnNavBilling.Location = new Point(382, 9);
            btnNavBilling.Name = "btnNavBilling";
            btnNavBilling.Size = new Size(124, 36);
            btnNavBilling.TabIndex = 3;
            btnNavBilling.Text = "F&B & Revenue";
            btnNavBilling.UseVisualStyleBackColor = false;
            // 
            // btnNavTournament
            // 
            btnNavTournament.BackColor = Color.FromArgb(248, 250, 252);
            btnNavTournament.Cursor = Cursors.Hand;
            btnNavTournament.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240);
            btnNavTournament.FlatAppearance.BorderSize = 1;
            btnNavTournament.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 246, 255);
            btnNavTournament.FlatStyle = FlatStyle.Flat;
            btnNavTournament.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnNavTournament.ForeColor = Color.FromArgb(15, 23, 42);
            btnNavTournament.Location = new Point(278, 9);
            btnNavTournament.Name = "btnNavTournament";
            btnNavTournament.Size = new Size(98, 36);
            btnNavTournament.TabIndex = 2;
            btnNavTournament.Text = "Tournaments";
            btnNavTournament.UseVisualStyleBackColor = false;
            // 
            // btnNavMember
            // 
            btnNavMember.BackColor = Color.FromArgb(248, 250, 252);
            btnNavMember.Cursor = Cursors.Hand;
            btnNavMember.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240);
            btnNavMember.FlatAppearance.BorderSize = 1;
            btnNavMember.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 246, 255);
            btnNavMember.FlatStyle = FlatStyle.Flat;
            btnNavMember.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnNavMember.ForeColor = Color.FromArgb(15, 23, 42);
            btnNavMember.Location = new Point(140, 9);
            btnNavMember.Name = "btnNavMember";
            btnNavMember.Size = new Size(132, 36);
            btnNavMember.TabIndex = 1;
            btnNavMember.Text = "Members & Wallet";
            btnNavMember.UseVisualStyleBackColor = false;
            // 
            // btnNavStation
            // 
            btnNavStation.BackColor = Color.FromArgb(248, 250, 252);
            btnNavStation.Cursor = Cursors.Hand;
            btnNavStation.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240);
            btnNavStation.FlatAppearance.BorderSize = 1;
            btnNavStation.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 246, 255);
            btnNavStation.FlatStyle = FlatStyle.Flat;
            btnNavStation.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnNavStation.ForeColor = Color.FromArgb(15, 23, 42);
            btnNavStation.Location = new Point(12, 9);
            btnNavStation.Name = "btnNavStation";
            btnNavStation.Size = new Size(122, 36);
            btnNavStation.TabIndex = 0;
            btnNavStation.Text = "Stations & Zones";
            btnNavStation.UseVisualStyleBackColor = false;
            // 
            // pnlLegend
            // 
            pnlLegend.BackColor = Color.FromArgb(248, 250, 252);
            pnlLegend.Controls.Add(lblRealtimeSummary);
            pnlLegend.Controls.Add(lblLegendTournament);
            pnlLegend.Controls.Add(lblLegendMaintenance);
            pnlLegend.Controls.Add(lblLegendInUse);
            pnlLegend.Controls.Add(lblLegendAvailable);
            pnlLegend.Controls.Add(lblLegendTitle);
            pnlLegend.Dock = DockStyle.Top;
            pnlLegend.Location = new Point(0, 130);
            pnlLegend.Name = "pnlLegend";
            pnlLegend.Size = new Size(1340, 40);
            pnlLegend.TabIndex = 2;
            // 
            // lblRealtimeSummary
            // 
            lblRealtimeSummary.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblRealtimeSummary.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblRealtimeSummary.ForeColor = Color.FromArgb(15, 23, 42);
            lblRealtimeSummary.Location = new Point(960, 5);
            lblRealtimeSummary.Name = "lblRealtimeSummary";
            lblRealtimeSummary.Size = new Size(364, 30);
            lblRealtimeSummary.TabIndex = 5;
            lblRealtimeSummary.Text = "Available: 0  |  In Use: 0  |  --:--:--";
            lblRealtimeSummary.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblLegendTournament
            // 
            lblLegendTournament.AutoSize = true;
            lblLegendTournament.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            lblLegendTournament.ForeColor = Color.FromArgb(161, 98, 7);
            lblLegendTournament.Location = new Point(346, 11);
            lblLegendTournament.Name = "lblLegendTournament";
            lblLegendTournament.Size = new Size(115, 18);
            lblLegendTournament.TabIndex = 4;
            lblLegendTournament.Text = "● Tournament Lock";
            // 
            // lblLegendMaintenance
            // 
            lblLegendMaintenance.AutoSize = true;
            lblLegendMaintenance.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            lblLegendMaintenance.ForeColor = Color.FromArgb(185, 28, 28);
            lblLegendMaintenance.Location = new Point(240, 11);
            lblLegendMaintenance.Name = "lblLegendMaintenance";
            lblLegendMaintenance.Size = new Size(92, 18);
            lblLegendMaintenance.TabIndex = 3;
            lblLegendMaintenance.Text = "● Maintenance";
            // 
            // lblLegendInUse
            // 
            lblLegendInUse.AutoSize = true;
            lblLegendInUse.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            lblLegendInUse.ForeColor = Color.FromArgb(194, 65, 12);
            lblLegendInUse.Location = new Point(166, 11);
            lblLegendInUse.Name = "lblLegendInUse";
            lblLegendInUse.Size = new Size(64, 18);
            lblLegendInUse.TabIndex = 2;
            lblLegendInUse.Text = "● In Use";
            // 
            // lblLegendAvailable
            // 
            lblLegendAvailable.AutoSize = true;
            lblLegendAvailable.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            lblLegendAvailable.ForeColor = Color.FromArgb(21, 128, 61);
            lblLegendAvailable.Location = new Point(76, 11);
            lblLegendAvailable.Name = "lblLegendAvailable";
            lblLegendAvailable.Size = new Size(78, 18);
            lblLegendAvailable.TabIndex = 1;
            lblLegendAvailable.Text = "● Available";
            // 
            // lblLegendTitle
            // 
            lblLegendTitle.AutoSize = true;
            lblLegendTitle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblLegendTitle.ForeColor = Color.FromArgb(71, 85, 105);
            lblLegendTitle.Location = new Point(18, 10);
            lblLegendTitle.Name = "lblLegendTitle";
            lblLegendTitle.Size = new Size(50, 18);
            lblLegendTitle.TabIndex = 0;
            lblLegendTitle.Text = "Status:";
            // 
            // pnlRight
            // 
            pnlRight.BackColor = Color.FromArgb(241, 245, 249);
            pnlRight.Controls.Add(grpDieuKhienPhien);
            pnlRight.Dock = DockStyle.Right;
            pnlRight.Location = new Point(960, 170);
            pnlRight.Name = "pnlRight";
            pnlRight.Padding = new Padding(6, 10, 12, 12);
            pnlRight.Size = new Size(380, 650);
            pnlRight.TabIndex = 3;
            // 
            // grpDieuKhienPhien
            // 
            grpDieuKhienPhien.BackColor = Color.White;
            grpDieuKhienPhien.Controls.Add(lblKetQuaTinhTien);
            grpDieuKhienPhien.Controls.Add(btnChatStation);
            grpDieuKhienPhien.Controls.Add(btnDieuKhienMay);
            grpDieuKhienPhien.Controls.Add(btnBaoTri);
            grpDieuKhienPhien.Controls.Add(btnDongMay);
            grpDieuKhienPhien.Controls.Add(btnGoiMon);
            grpDieuKhienPhien.Controls.Add(btnMoMay);
            grpDieuKhienPhien.Controls.Add(cboGoiCuoc);
            grpDieuKhienPhien.Controls.Add(lblGoiCuoc);
            grpDieuKhienPhien.Controls.Add(cboKhachHang);
            grpDieuKhienPhien.Controls.Add(lblKhachHang);
            grpDieuKhienPhien.Controls.Add(lblCauHinhMay);
            grpDieuKhienPhien.Controls.Add(lblGiaGio);
            grpDieuKhienPhien.Controls.Add(lblKhuVucMay);
            grpDieuKhienPhien.Controls.Add(lblTrangThaiMay);
            grpDieuKhienPhien.Controls.Add(lblMayDangChon);
            grpDieuKhienPhien.Dock = DockStyle.Fill;
            grpDieuKhienPhien.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            grpDieuKhienPhien.ForeColor = Color.FromArgb(15, 23, 42);
            grpDieuKhienPhien.Location = new Point(6, 10);
            grpDieuKhienPhien.Name = "grpDieuKhienPhien";
            grpDieuKhienPhien.Padding = new Padding(6);
            grpDieuKhienPhien.Size = new Size(362, 628);
            grpDieuKhienPhien.TabIndex = 0;
            grpDieuKhienPhien.TabStop = false;
            grpDieuKhienPhien.Text = "Station Control";
            // 
            // lblKetQuaTinhTien
            // 
            lblKetQuaTinhTien.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lblKetQuaTinhTien.BackColor = Color.FromArgb(248, 250, 252);
            lblKetQuaTinhTien.BorderStyle = BorderStyle.FixedSingle;
            lblKetQuaTinhTien.Font = new Font("Segoe UI", 9F);
            lblKetQuaTinhTien.ForeColor = Color.FromArgb(30, 41, 59);
            lblKetQuaTinhTien.Location = new Point(14, 382);
            lblKetQuaTinhTien.Name = "lblKetQuaTinhTien";
            lblKetQuaTinhTien.Padding = new Padding(10, 8, 10, 8);
            lblKetQuaTinhTien.Size = new Size(334, 232);
            lblKetQuaTinhTien.TabIndex = 13;
            lblKetQuaTinhTien.Text = "Live session details and estimated charges will appear here.";
            // 
            // btnChatStation
            // 
            btnChatStation.BackColor = Color.White;
            btnChatStation.Cursor = Cursors.Hand;
            btnChatStation.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnChatStation.FlatAppearance.BorderSize = 1;
            btnChatStation.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
            btnChatStation.FlatStyle = FlatStyle.Flat;
            btnChatStation.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnChatStation.ForeColor = Color.FromArgb(15, 23, 42);
            btnChatStation.Location = new Point(14, 338);
            btnChatStation.Name = "btnChatStation";
            btnChatStation.Size = new Size(163, 34);
            btnChatStation.TabIndex = 12;
            btnChatStation.Text = "Station Chat";
            btnChatStation.UseVisualStyleBackColor = false;
            // 
            // btnDieuKhienMay
            // 
            btnDieuKhienMay.BackColor = Color.FromArgb(29, 78, 216);
            btnDieuKhienMay.Cursor = Cursors.Hand;
            btnDieuKhienMay.FlatAppearance.BorderSize = 0;
            btnDieuKhienMay.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 64, 175);
            btnDieuKhienMay.FlatStyle = FlatStyle.Flat;
            btnDieuKhienMay.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDieuKhienMay.ForeColor = Color.White;
            btnDieuKhienMay.Location = new Point(185, 338);
            btnDieuKhienMay.Name = "btnDieuKhienMay";
            btnDieuKhienMay.Size = new Size(163, 34);
            btnDieuKhienMay.TabIndex = 14;
            btnDieuKhienMay.Text = "Remote Control";
            btnDieuKhienMay.UseVisualStyleBackColor = false;
            // 
            // btnBaoTri
            // 
            btnBaoTri.BackColor = Color.White;
            btnBaoTri.Cursor = Cursors.Hand;
            btnBaoTri.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnBaoTri.FlatAppearance.BorderSize = 1;
            btnBaoTri.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
            btnBaoTri.FlatStyle = FlatStyle.Flat;
            btnBaoTri.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnBaoTri.ForeColor = Color.FromArgb(51, 65, 85);
            btnBaoTri.Location = new Point(185, 296);
            btnBaoTri.Name = "btnBaoTri";
            btnBaoTri.Size = new Size(163, 34);
            btnBaoTri.TabIndex = 11;
            btnBaoTri.Text = "Maintenance / Reopen";
            btnBaoTri.UseVisualStyleBackColor = false;
            // 
            // btnDongMay
            // 
            btnDongMay.BackColor = Color.FromArgb(220, 38, 38);
            btnDongMay.Cursor = Cursors.Hand;
            btnDongMay.FlatAppearance.BorderSize = 0;
            btnDongMay.FlatAppearance.MouseOverBackColor = Color.FromArgb(185, 28, 28);
            btnDongMay.FlatStyle = FlatStyle.Flat;
            btnDongMay.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDongMay.ForeColor = Color.White;
            btnDongMay.Location = new Point(185, 252);
            btnDongMay.Name = "btnDongMay";
            btnDongMay.Size = new Size(163, 36);
            btnDongMay.TabIndex = 10;
            btnDongMay.Text = "Checkout (F4)";
            btnDongMay.UseVisualStyleBackColor = false;
            // 
            // btnGoiMon
            // 
            btnGoiMon.BackColor = Color.FromArgb(230, 126, 34);
            btnGoiMon.Cursor = Cursors.Hand;
            btnGoiMon.FlatAppearance.BorderSize = 0;
            btnGoiMon.FlatStyle = FlatStyle.Flat;
            btnGoiMon.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnGoiMon.ForeColor = Color.White;
            btnGoiMon.Location = new Point(14, 296);
            btnGoiMon.Name = "btnGoiMon";
            btnGoiMon.Size = new Size(163, 34);
            btnGoiMon.TabIndex = 9;
            btnGoiMon.Text = "Order F&B (F3)";
            btnGoiMon.UseVisualStyleBackColor = false;
            // 
            // btnMoMay
            // 
            btnMoMay.BackColor = Color.FromArgb(22, 163, 74);
            btnMoMay.Cursor = Cursors.Hand;
            btnMoMay.FlatAppearance.BorderSize = 0;
            btnMoMay.FlatAppearance.MouseOverBackColor = Color.FromArgb(21, 128, 61);
            btnMoMay.FlatStyle = FlatStyle.Flat;
            btnMoMay.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnMoMay.ForeColor = Color.White;
            btnMoMay.Location = new Point(14, 252);
            btnMoMay.Name = "btnMoMay";
            btnMoMay.Size = new Size(163, 36);
            btnMoMay.TabIndex = 8;
            btnMoMay.Text = "Start Session (F2)";
            btnMoMay.UseVisualStyleBackColor = false;
            // 
            // cboGoiCuoc
            // 
            cboGoiCuoc.DropDownStyle = ComboBoxStyle.DropDownList;
            cboGoiCuoc.Font = new Font("Segoe UI", 9F);
            cboGoiCuoc.FormattingEnabled = true;
            cboGoiCuoc.Items.AddRange(new object[] { "Hourly (Standard Rate)", "NightCombo (Night Combo 45k)", "Tournament (Tournament - 50% Off)", "MemberTier (Member Discount)" });
            cboGoiCuoc.Location = new Point(106, 214);
            cboGoiCuoc.Name = "cboGoiCuoc";
            cboGoiCuoc.Size = new Size(242, 23);
            cboGoiCuoc.TabIndex = 7;
            // 
            // lblGoiCuoc
            // 
            lblGoiCuoc.AutoSize = true;
            lblGoiCuoc.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblGoiCuoc.ForeColor = Color.FromArgb(71, 85, 105);
            lblGoiCuoc.Location = new Point(14, 217);
            lblGoiCuoc.Name = "lblGoiCuoc";
            lblGoiCuoc.Size = new Size(64, 15);
            lblGoiCuoc.TabIndex = 6;
            lblGoiCuoc.Text = "Tariff Plan:";
            // 
            // cboKhachHang
            // 
            cboKhachHang.DropDownStyle = ComboBoxStyle.DropDownList;
            cboKhachHang.Font = new Font("Segoe UI", 9F);
            cboKhachHang.FormattingEnabled = true;
            cboKhachHang.Location = new Point(106, 180);
            cboKhachHang.Name = "cboKhachHang";
            cboKhachHang.Size = new Size(242, 23);
            cboKhachHang.TabIndex = 5;
            // 
            // lblKhachHang
            // 
            lblKhachHang.AutoSize = true;
            lblKhachHang.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblKhachHang.ForeColor = Color.FromArgb(71, 85, 105);
            lblKhachHang.Location = new Point(14, 183);
            lblKhachHang.Name = "lblKhachHang";
            lblKhachHang.Size = new Size(80, 15);
            lblKhachHang.TabIndex = 4;
            lblKhachHang.Text = "Customer:";
            // 
            // lblCauHinhMay
            // 
            lblCauHinhMay.BackColor = Color.FromArgb(241, 245, 249);
            lblCauHinhMay.BorderStyle = BorderStyle.FixedSingle;
            lblCauHinhMay.Font = new Font("Segoe UI", 8F);
            lblCauHinhMay.ForeColor = Color.FromArgb(51, 65, 85);
            lblCauHinhMay.Location = new Point(14, 120);
            lblCauHinhMay.Name = "lblCauHinhMay";
            lblCauHinhMay.Padding = new Padding(6, 4, 6, 4);
            lblCauHinhMay.Size = new Size(334, 52);
            lblCauHinhMay.TabIndex = 14;
            lblCauHinhMay.Text = "Station hardware specifications will appear here.";
            // 
            // lblGiaGio
            // 
            lblGiaGio.AutoEllipsis = true;
            lblGiaGio.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lblGiaGio.ForeColor = Color.FromArgb(37, 99, 235);
            lblGiaGio.Location = new Point(14, 96);
            lblGiaGio.Name = "lblGiaGio";
            lblGiaGio.Size = new Size(334, 20);
            lblGiaGio.TabIndex = 3;
            lblGiaGio.Text = "Rate: 10,000 VND/h (Happy: 6,000 VND/h)";
            // 
            // lblKhuVucMay
            // 
            lblKhuVucMay.AutoEllipsis = true;
            lblKhuVucMay.Font = new Font("Segoe UI", 9.5F);
            lblKhuVucMay.ForeColor = Color.FromArgb(51, 65, 85);
            lblKhuVucMay.Location = new Point(14, 73);
            lblKhuVucMay.Name = "lblKhuVucMay";
            lblKhuVucMay.Size = new Size(334, 20);
            lblKhuVucMay.TabIndex = 2;
            lblKhuVucMay.Text = "Zone: Standard Zone";
            // 
            // lblTrangThaiMay
            // 
            lblTrangThaiMay.AutoEllipsis = true;
            lblTrangThaiMay.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lblTrangThaiMay.ForeColor = Color.FromArgb(22, 163, 74);
            lblTrangThaiMay.Location = new Point(14, 50);
            lblTrangThaiMay.Name = "lblTrangThaiMay";
            lblTrangThaiMay.Size = new Size(334, 20);
            lblTrangThaiMay.TabIndex = 1;
            lblTrangThaiMay.Text = "Status: Available";
            // 
            // lblMayDangChon
            // 
            lblMayDangChon.AutoEllipsis = true;
            lblMayDangChon.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            lblMayDangChon.ForeColor = Color.FromArgb(15, 23, 42);
            lblMayDangChon.Location = new Point(14, 22);
            lblMayDangChon.Name = "lblMayDangChon";
            lblMayDangChon.Size = new Size(334, 25);
            lblMayDangChon.TabIndex = 0;
            lblMayDangChon.Text = "Station: PC-01";
            // 
            // pnlCenter
            // 
            pnlCenter.BackColor = Color.FromArgb(241, 245, 249);
            pnlCenter.Controls.Add(flpDanhSachMay);
            pnlCenter.Dock = DockStyle.Fill;
            pnlCenter.Location = new Point(0, 170);
            pnlCenter.Name = "pnlCenter";
            pnlCenter.Padding = new Padding(12, 10, 6, 12);
            pnlCenter.Size = new Size(960, 650);
            pnlCenter.TabIndex = 4;
            // 
            // flpDanhSachMay
            // 
            flpDanhSachMay.AutoScroll = true;
            flpDanhSachMay.BackColor = Color.FromArgb(241, 245, 249);
            flpDanhSachMay.BorderStyle = BorderStyle.None;
            flpDanhSachMay.Dock = DockStyle.Fill;
            flpDanhSachMay.FlowDirection = FlowDirection.TopDown;
            flpDanhSachMay.Location = new Point(12, 10);
            flpDanhSachMay.Name = "flpDanhSachMay";
            flpDanhSachMay.Padding = new Padding(2, 2, 10, 10);
            flpDanhSachMay.Size = new Size(942, 628);
            flpDanhSachMay.TabIndex = 0;
            flpDanhSachMay.WrapContents = false;
            // 
            // Form1
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(241, 245, 249);
            ClientSize = new Size(1340, 820);
            Controls.Add(pnlCenter);
            Controls.Add(pnlRight);
            Controls.Add(pnlLegend);
            Controls.Add(pnlNav);
            Controls.Add(pnlHeader);
            MinimumSize = new Size(1180, 760);
            Name = "Form1";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Cyber Gaming Center — POS Management | CyberPOS";
            pnlHeader.ResumeLayout(false);
            pnlHeader.PerformLayout();
            pnlNav.ResumeLayout(false);
            pnlLegend.ResumeLayout(false);
            pnlLegend.PerformLayout();
            pnlRight.ResumeLayout(false);
            grpDieuKhienPhien.ResumeLayout(false);
            grpDieuKhienPhien.PerformLayout();
            pnlCenter.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel pnlHeader;
        private Label lblMainTitle;
        private Label lblLeaderRole;
        private Label lblCurrentUser;
        private Button btnDangXuat;
        private Panel pnlNav;
        private Button btnNavStation;
        private Button btnNavMember;
        private Button btnNavTournament;
        private Button btnNavBilling;
        private Button btnClientMode;
        public Button btnChatHub;
        public Button btnAiAdvisor;
        public Button btnBanGiaoCa;
        public Button btnCenterSettings;
        private Button btnLamMoiSoDo;
        private Panel pnlLegend;
        private Label lblLegendTitle;
        private Label lblLegendAvailable;
        private Label lblLegendInUse;
        private Label lblLegendMaintenance;
        private Label lblLegendTournament;
        private Label lblRealtimeSummary;
        private Panel pnlRight;
        private GroupBox grpDieuKhienPhien;
        private Label lblMayDangChon;
        private Label lblTrangThaiMay;
        private Label lblKhuVucMay;
        private Label lblGiaGio;
        private Label lblCauHinhMay;
        private Label lblKhachHang;
        private ComboBox cboKhachHang;
        private Label lblGoiCuoc;
        private ComboBox cboGoiCuoc;
        private Button btnMoMay;
        private Button btnGoiMon;
        private Button btnDongMay;
        private Button btnBaoTri;
        public Button btnChatStation;
        public Button btnDieuKhienMay;
        private Label lblKetQuaTinhTien;
        private Panel pnlCenter;
        private FlowLayoutPanel flpDanhSachMay;
    }
}
