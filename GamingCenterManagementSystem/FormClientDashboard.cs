using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;
using GamingCenterManagementSystem.OOP;

namespace GamingCenterManagementSystem
{
    public partial class FormClientDashboard : Form
    {
        private readonly DBStation _dbStation;
        private readonly DBBilling _dbBilling;
        private readonly DBUser _dbUser;
        private Func<string, string, MessageBoxButtons, MessageBoxIcon, DialogResult>? _promptHandler;

        private ServiceItem? _selectedFoodItem;
        private string _currentGameCategory = "All";
        private string _currentFoodCategory = "All";

        public bool IsLogoutRequested { get; private set; }
        public bool IsScreenLocked { get; private set; }
        public bool IsPreviewMode { get; private set; }
        public bool IsGameRunning => RunningGame != null;
        public GamingSession? CurrentSession { get; private set; }
        public ComputerStation? CurrentStation { get; private set; }
        public StationZone? CurrentZone { get; private set; }
        public decimal BasePricePerHour { get; private set; } = 10000m;
        public decimal CurrentBalance { get; private set; } = 0m;
        public GameItem? RunningGame { get; private set; }
        public string? LastStaffCallReason { get; private set; }

        public int MemberUserId { get; private set; } = 2;
        public string MemberUsername { get; private set; } = string.Empty;
        public string MemberFullName { get; private set; } = string.Empty;
        public string MemberTier { get; private set; } = "Standard";

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string HardwareSpecs { get; set; } = "i7-14700K | 32GB DDR5 | RTX 4070 Ti | 240Hz Fast-IPS";

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int NetworkPingMs { get; set; } = 12;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string HardwareLatencyText => lblHardwareLatencyHud.Text;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int ClientChatMessageCount => flpClientChat.Controls.Count;

        private readonly Action<ChatMessage> _onChatMessageSentHandler;
        private readonly Action<int> _onChatUnreadChangedHandler;
        private readonly Action<RemoteCommand> _onRemoteCommandHandler;
        private bool _isServerForceLocked = false;

        public List<GameItem> AvailableGames { get; } = new();
        public List<ServiceItem> AvailableServiceItems { get; private set; } = new();
        public List<SessionServiceDetail> SessionServices { get; private set; } = new();
        private readonly List<SessionServiceDetail> _inMemorySessionOrders = new();
        private bool _isOutOfTimeLocked = false;

        public FormClientDashboard()
            : this(new DBStation(), new DBBilling(), new DBUser(), null)
        {
        }

        public FormClientDashboard(DBStation dbStation, DBBilling dbBilling, DBUser dbUser, int? stationId = null)
        {
            ArgumentNullException.ThrowIfNull(dbStation);
            ArgumentNullException.ThrowIfNull(dbBilling);
            ArgumentNullException.ThrowIfNull(dbUser);

            _dbStation = dbStation;
            _dbBilling = dbBilling;
            _dbUser = dbUser;

            _onChatMessageSentHandler = HandleIncomingChatMessage;
            _onChatUnreadChangedHandler = HandleChatUnreadChanged;
            StationChatService.OnMessageSent += _onChatMessageSentHandler;
            StationChatService.OnUnreadCountChanged += _onChatUnreadChangedHandler;

            _onRemoteCommandHandler = HandleRemoteCommand;
            StationRemoteControlService.OnCommandDispatched += _onRemoteCommandHandler;

            InitializeComponent();
            ApplyClientBranding();
            UiThemeHelper.DisableMnemonics(this);
            InitializeDefaultSessionAndStation(stationId);
            InitializeGameCatalog();
            SetupEventHandlers();
            SetupChatEventHandlers();
            LoadFoodCatalog();
            LoadSessionOrders();
            LoadClientChatHistory();
            InitializeCommunityTournamentFeature();
            UpdateRealtimeHud();

            if (StationRemoteControlService.IsStationLocked(CurrentStation?.StationId ?? 1, out string? serverLockReason))
            {
                ForceLockByServer(serverLockReason ?? "Force-locked by Server");
            }

            tmrRealtime.Tick += (s, e) => UpdateRealtimeHud();
            tmrRealtime.Start();

            FormClosed += (s, e) =>
            {
                StationChatService.OnMessageSent -= _onChatMessageSentHandler;
                StationChatService.OnUnreadCountChanged -= _onChatUnreadChangedHandler;
                StationRemoteControlService.OnCommandDispatched -= _onRemoteCommandHandler;
                DisposeCommunityTournamentFeature();
            };

            FormClosing += (s, e) =>
            {
                tmrRealtime.Stop();

                if (IsScreenLocked && !IsLogoutRequested)
                {
                    e.Cancel = true;
                    ShowNotification(
                        "This workstation is currently locked. Please enter your password to unlock first.",
                        "Station Locked",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                if (CurrentUserSession.IsMember && !IsLogoutRequested && e.CloseReason == CloseReason.UserClosing)
                {
                    var confirm = ShowNotification(
                        $"Do you want to end your session and sign out of {CurrentStation?.StationName ?? "PC"}?",
                        "Confirm End Session",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);

                    if (confirm == DialogResult.Yes)
                    {
                        EndSessionAndLogout();
                    }
                    else
                    {
                        e.Cancel = true;
                    }
                }
            };
        }

        internal void SetPromptHandler(Func<string, string, MessageBoxButtons, MessageBoxIcon, DialogResult>? handler)
        {
            _promptHandler = handler;
        }

        private DialogResult ShowNotification(
            string text,
            string caption,
            MessageBoxButtons buttons = MessageBoxButtons.OK,
            MessageBoxIcon icon = MessageBoxIcon.Information)
        {
            if (_promptHandler != null)
                return _promptHandler(text, caption, buttons, icon);

            return MessageBox.Show(this, text, caption, buttons, icon);
        }

        private void InitializeDefaultSessionAndStation(int? requestedStationId)
        {
            // 1. Ensure current user session has default if not logged in
            if (!CurrentUserSession.IsLoggedIn)
            {
                CurrentUserSession.SetSession(
                    userId: 2,
                    username: "gamer01",
                    role: "Member",
                    fullName: "Demo Member",
                    balance: 100000m,
                    tier: "Standard",
                    citizenId: "001099000002");
            }

            // 2. Resolve Active Session & Station
            GamingSession? activeSession = null;
            if (requestedStationId.HasValue)
            {
                try
                {
                    activeSession = _dbBilling.GetActiveSession(requestedStationId.Value);
                }
                catch { }

                if (activeSession != null)
                {
                    CurrentStation = _dbStation.GetById(requestedStationId.Value);
                }
            }

            if (activeSession == null && CurrentUserSession.IsMember)
            {
                try
                {
                    var userSessions = _dbBilling.GetActiveSessions();
                    activeSession = userSessions.FirstOrDefault(s => s.UserId == CurrentUserSession.UserId);
                    if (activeSession != null)
                    {
                        CurrentStation = _dbStation.GetById(activeSession.StationId);
                    }
                }
                catch { }
            }

            // 3. If no active session, handle based on role
            bool isAdminOrStaff = CurrentUserSession.IsAdmin || CurrentUserSession.IsStaff;
            if (activeSession == null)
            {
                var stations = _dbStation.GetAll();
                int targetStationId = requestedStationId
                    ?? stations.FirstOrDefault(s => s.IsAvailable())?.StationId
                    ?? stations.FirstOrDefault()?.StationId
                    ?? 1;

                CurrentStation = _dbStation.GetById(targetStationId) ?? new ComputerStation
                {
                    StationId = targetStationId,
                    StationName = $"PC-{targetStationId:D2}",
                    ZoneId = 1,
                    IpAddress = $"192.168.1.{100 + targetStationId}",
                    Status = "Available"
                };

                if (isAdminOrStaff)
                {
                    // Admin / Staff preview mode on empty station: simulated preview session without polluting DB
                    IsPreviewMode = true;
                    activeSession = new GamingSession
                    {
                        SessionId = 0,
                        StationId = CurrentStation.StationId,
                        UserId = 2,
                        StartTime = DateTime.Now.AddMinutes(-30),
                        TariffType = "MemberTier",
                        Status = "Active",
                        PlayCost = 4000m,
                        ServiceCost = 0m,
                        TotalCost = 4000m
                    };
                }
                else
                {
                    // Member workstation login: auto-open station
                    try
                    {
                        activeSession = _dbBilling.OpenStationSession(
                            CurrentStation.StationId,
                            CurrentUserSession.UserId,
                            "MemberTier",
                            DateTime.Now,
                            1000m);
                    }
                    catch
                    {
                        // Fallback in-memory active session for disconnected tests
                        activeSession = new GamingSession
                        {
                            SessionId = 999,
                            StationId = CurrentStation.StationId,
                            UserId = CurrentUserSession.UserId,
                            StartTime = DateTime.Now,
                            TariffType = "MemberTier",
                            Status = "Active",
                            PlayCost = 0m,
                            ServiceCost = 0m,
                            TotalCost = 0m
                        };
                    }
                }
            }

            CurrentSession = activeSession;

            // 4. Resolve Active User Context
            if (CurrentUserSession.IsMember)
            {
                MemberUserId = CurrentUserSession.UserId;
                MemberUsername = CurrentUserSession.Username;
                MemberFullName = CurrentUserSession.FullName;
                MemberTier = CurrentUserSession.MemberTier;
                CurrentBalance = CurrentUserSession.Balance;
            }
            else
            {
                // Admin / Staff previewing station
                AppUser? activeUser = null;
                if (activeSession != null && activeSession.UserId.HasValue)
                {
                    try
                    {
                        activeUser = _dbUser.GetById(activeSession.UserId.Value);
                    }
                    catch { }
                }

                if (activeUser != null)
                {
                    MemberUserId = activeUser.UserId;
                    MemberUsername = activeUser.Username;
                    MemberFullName = string.IsNullOrWhiteSpace(activeUser.FullName) ? activeUser.Username : activeUser.FullName;
                    MemberTier = string.IsNullOrWhiteSpace(activeUser.MemberTier) ? "Standard" : activeUser.MemberTier;
                    CurrentBalance = activeUser.Balance;
                }
                else
                {
                    // Admin preview without existing active member
                    MemberUserId = 2;
                    MemberUsername = "gamer01";
                    MemberFullName = "Demo Member (Preview)";
                    MemberTier = "Gold";
                    CurrentBalance = 150000m;
                }
            }

            // 5. Resolve Zone & Pricing
            var zones = _dbStation.GetAllZones();
            CurrentZone = zones.FirstOrDefault(z => z.ZoneId == (CurrentStation?.ZoneId ?? 1));
            BasePricePerHour = CurrentZone?.BasePricePerHour ?? 10000m;

            // Update Station Info Card
            string stName = CurrentStation?.StationName ?? "PC-01";
            string zName = CurrentZone?.ZoneName ?? "Standard Zone";
            string ip = string.IsNullOrWhiteSpace(CurrentStation?.IpAddress) ? "192.168.1.101" : CurrentStation.IpAddress;
            string previewTag = IsPreviewMode ? " [Preview]" : "";
            lblStationInfo.Text = $"Station: {stName}{previewTag}\nZone: {zName} ({BasePricePerHour:N0} VND/h)\nIP: {ip}";

            // Update Account Info
            lblAccountInfo.Text = $"{MemberFullName} ({MemberUsername})";
            string tier = MemberTier;
            decimal discount = MemberTierTariff.GetDefaultDiscountRate(tier);
            lblMemberTier.Text = tier switch
            {
                "Gold" => $"Gold Tier (-{discount * 100m:0.##}%)",
                "Silver" => $"Silver Tier (-{discount * 100m:0.##}%)",
                _ => "Standard (0%)"
            };
            lblMemberTier.ForeColor = tier switch
            {
                "Gold" => Color.FromArgb(255, 215, 0),
                "Silver" => Color.FromArgb(0, 210, 255),
                _ => Color.FromArgb(200, 215, 230)
            };
            lblWalletBalance.Text = $"Wallet: {CurrentBalance:N0} VND";
        }

        private void InitializeGameCatalog()
        {
            AvailableGames.Clear();
            AvailableGames.AddRange(new[]
            {
                new GameItem
                {
                    GameId = "lol",
                    Name = "League of Legends",
                    Category = "Esports / MOBA",
                    Publisher = "Riot Games / VNG",
                    Version = "v14.22",
                    Description = "Premier 5v5 competitive MOBA arena featuring fast-paced team strategy.",
                    IconEmoji = "LOL",
                    Aliases = "lol lmht league of legends"
                },
                new GameItem
                {
                    GameId = "dota2",
                    Name = "Dota 2",
                    Category = "Esports / MOBA",
                    Publisher = "Valve Corporation",
                    Version = "v7.37",
                    Description = "Deep real-time tactical MOBA featuring over 120 unique heroes.",
                    IconEmoji = "DOTA",
                    Aliases = "dota dota2 defense of the ancients"
                },
                new GameItem
                {
                    GameId = "cs2",
                    Name = "Counter-Strike 2",
                    Category = "FPS Shooter",
                    Publisher = "Valve Corporation",
                    Version = "Source 2",
                    Description = "The world's leading competitive tactical first-person shooter.",
                    IconEmoji = "CS2",
                    Aliases = "cs csgo cs2 counter strike shooter"
                },
                new GameItem
                {
                    GameId = "valorant",
                    Name = "Valorant",
                    Category = "FPS Shooter",
                    Publisher = "Riot Games / VNG",
                    Version = "Episode 9",
                    Description = "5v5 character-based tactical shooter blending precision gunplay and agent abilities.",
                    IconEmoji = "VAL",
                    Aliases = "valo val valorant riot shooter"
                },
                new GameItem
                {
                    GameId = "pubg",
                    Name = "PUBG: Battlegrounds",
                    Category = "Survival / RPG",
                    Publisher = "KRAFTON",
                    Version = "Season 32",
                    Description = "Intense 100-player battle royale survival: land, loot, and outlast every squad.",
                    IconEmoji = "PUBG",
                    Aliases = "pubg battlegrounds battle royale survival"
                },
                new GameItem
                {
                    GameId = "gtav",
                    Name = "Grand Theft Auto V",
                    Category = "Survival / RPG",
                    Publisher = "Rockstar Games",
                    Version = "v1.68 Online",
                    Description = "Open-world Los Santos adventure with heists, street racing, and co-op missions.",
                    IconEmoji = "GTA",
                    Aliases = "gta gtav gta5 grand theft auto"
                },
                new GameItem
                {
                    GameId = "wukong",
                    Name = "Black Myth: Wukong",
                    Category = "Survival / RPG",
                    Publisher = "Game Science",
                    Version = "v1.0.9",
                    Description = "Mythological action RPG powered by Unreal Engine 5 with cinematic boss combat.",
                    IconEmoji = "BMW",
                    Aliases = "wukong black myth monkey king"
                },
                new GameItem
                {
                    GameId = "fconline",
                    Name = "EA SPORTS FC Online",
                    Category = "Sports",
                    Publisher = "Nexon / Garena",
                    Version = "Update 2024",
                    Description = "Competitive online football with thousands of licensed players and leagues.",
                    IconEmoji = "FCO",
                    Aliases = "fco fconline fo4 fifa ea fc football soccer"
                }
            });

            RenderGameCards();
        }

        public List<GameItem> GetFilteredGames(string category = "All", string searchQuery = "")
        {
            var query = AvailableGames.AsEnumerable();

            if (!string.Equals(category, "All", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(category, "Tất cả", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(g => g.Category.Equals(category, StringComparison.OrdinalIgnoreCase) ||
                                         g.Category.Contains(category, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                string kw = searchQuery.Trim();
                query = query.Where(g => g.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                                         g.Description.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                                         g.Publisher.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                                         g.GameId.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                                         (!string.IsNullOrEmpty(g.Aliases) && g.Aliases.Contains(kw, StringComparison.OrdinalIgnoreCase)));
            }

            return query.ToList();
        }

        private void RenderGameCards()
        {
            flpGameCards.SuspendLayout();
            flpGameCards.Controls.Clear();

            var filtered = GetFilteredGames(_currentGameCategory, txtSearchGame.Text);
            foreach (var game in filtered)
            {
                var card = CreateGameCardControl(game);
                flpGameCards.Controls.Add(card);
            }

            flpGameCards.ResumeLayout(true);
        }

        private Panel CreateGameCardControl(GameItem game)
        {
            var pnl = new Panel
            {
                Size = new Size(295, 230),
                BackColor = Color.FromArgb(24, 32, 47),
                Margin = new Padding(10),
                BorderStyle = BorderStyle.None
            };

            var lblHeader = new Label
            {
                Text = game.Name,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(12, 10),
                Size = new Size(270, 26)
            };

            var lblCat = new Label
            {
                Text = $"Genre: {game.Category}",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 210, 255),
                Location = new Point(12, 38),
                Size = new Size(270, 20)
            };

            var lblPub = new Label
            {
                Text = $"{game.Publisher} | {game.Version}",
                Font = new Font("Segoe UI", 8F),
                ForeColor = Color.FromArgb(160, 180, 200),
                Location = new Point(12, 60),
                Size = new Size(270, 18)
            };

            var lblDesc = new Label
            {
                Text = game.Description,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(200, 215, 230),
                Location = new Point(12, 85),
                Size = new Size(270, 75)
            };

            var btnPlay = new Button
            {
                Text = (RunningGame?.GameId == game.GameId) ? "PLAYING" : "PLAY NOW",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = (RunningGame?.GameId == game.GameId)
                    ? Color.FromArgb(16, 185, 129)
                    : Color.FromArgb(0, 180, 136),
                FlatStyle = FlatStyle.Flat,
                Location = new Point(12, 172),
                Size = new Size(270, 42),
                Cursor = Cursors.Hand
            };

            btnPlay.Click += (s, e) =>
            {
                LaunchGame(game.GameId);
            };

            pnl.Controls.Add(lblHeader);
            pnl.Controls.Add(lblCat);
            pnl.Controls.Add(lblPub);
            pnl.Controls.Add(lblDesc);
            pnl.Controls.Add(btnPlay);

            return pnl;
        }

        public bool LaunchGame(string gameId)
        {
            var game = AvailableGames.FirstOrDefault(g => g.GameId.Equals(gameId, StringComparison.OrdinalIgnoreCase));
            if (game == null) return false;

            if (RunningGame != null && !RunningGame.GameId.Equals(game.GameId, StringComparison.OrdinalIgnoreCase))
            {
                RunningGame.Status = "Ready";
            }

            RunningGame = game;
            game.Status = "Running";
            game.LastPlayed = DateTime.Now;

            pnlActiveGame.Visible = true;
            lblActiveGameTitle.Text = $"Running: {game.Name} ({game.Version}) | Workstation launched successfully";
            lblLauncherStatus.Text = $"[Launched] {game.Name} is running. Display optimized for 144Hz & workstation resources synced.";

            RenderGameCards();
            return true;
        }

        public bool StopGame()
        {
            if (RunningGame == null) return false;

            string stoppedGameName = RunningGame.Name;
            RunningGame.Status = "Ready";
            RunningGame = null;

            pnlActiveGame.Visible = false;
            lblLauncherStatus.Text = $"Closed {stoppedGameName}. Ready for your next game.";

            RenderGameCards();
            return true;
        }

        private void SetupEventHandlers()
        {
            // Game filter buttons
            btnCatAll.Click += (s, e) => SwitchGameCategory("All", btnCatAll);
            btnCatMoba.Click += (s, e) => SwitchGameCategory("Esports / MOBA", btnCatMoba);
            btnCatFps.Click += (s, e) => SwitchGameCategory("FPS Shooter", btnCatFps);
            btnCatRpg.Click += (s, e) => SwitchGameCategory("Survival / RPG", btnCatRpg);
            btnCatSports.Click += (s, e) => SwitchGameCategory("Sports", btnCatSports);
            txtSearchGame.TextChanged += (s, e) => RenderGameCards();
            btnStopGame.Click += (s, e) => StopGame();

            // Food filter buttons
            btnFoodAll.Click += (s, e) => SwitchFoodCategory("All", btnFoodAll);
            btnFoodDrink.Click += (s, e) => SwitchFoodCategory("Drinks", btnFoodDrink);
            btnFoodMeal.Click += (s, e) => SwitchFoodCategory("Food", btnFoodMeal);
            btnFoodSnack.Click += (s, e) => SwitchFoodCategory("Snacks", btnFoodSnack);
            txtSearchFood.TextChanged += (s, e) => FilterFoodGrid();

            dgvFoodItems.SelectionChanged += DgvFoodItems_SelectionChanged;
            nudFoodQty.ValueChanged += (s, e) => UpdateOrderTotalCalculation();
            btnOrderFood.Click += BtnOrderFood_Click;

            // Utilities
            btnChangePassword.Click += (s, e) => OpenChangePasswordDialog();
            btnLockScreen.Click += (s, e) => LockStation();
            btnUnlock.Click += (s, e) => TryUnlockStationFromUi();
            txtUnlockPassword.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    TryUnlockStationFromUi();
                }
            };
            btnCallStaff.Click += (s, e) =>
            {
                int currentStId = CurrentStation?.StationId ?? 1;
                int unread = StationChatService.GetUnreadCountForStation(currentStId);
                if (unread > 0)
                {
                    SwitchToChatTab();
                }
                else
                {
                    PromptCallStaff();
                }
            };
            btnLogoutSession.Click += (s, e) => ConfirmEndSessionAndLogout();
        }

        private void SetupChatEventHandlers()
        {
            tabMain.SelectedIndexChanged += (s, e) =>
            {
                if (tabMain.SelectedTab == tabChat)
                {
                    int stId = CurrentStation?.StationId ?? 1;
                    StationChatService.MarkAsReadByMember(stId);
                    tabChat.Text = "SUPPORT & DESK CHAT";
                    btnCallStaff.Text = "Call Desk";
                    btnCallStaff.BackColor = Color.FromArgb(217, 119, 6);
                    if (flpClientChat.Controls.Count > 0)
                    {
                        flpClientChat.ScrollControlIntoView(flpClientChat.Controls[^1]);
                    }
                }
            };

            btnSendClientChat.Click += (s, e) => SendClientTypedMessage();

            txtClientChatMessage.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true;
                    SendClientTypedMessage();
                }
            };

            // Quick chips
            btnChipWater.Click += (s, e) => SendClientChatMessage("Request water / ice", "Water");
            btnChipDeposit.Click += (s, e) =>
            {
                SendClientChatMessage("Top up 50,000 VND wallet", "Deposit");
                pnlVietQrDrawer.Visible = true;
                RefreshVietQrDrawer(50000m);
            };
            btnChipHardware.Click += (s, e) => SendClientChatMessage("Keyboard / mouse issue", "Hardware");
            btnChipAC.Click += (s, e) => SendClientChatMessage("Please adjust AC temperature", "AC");
            btnChipFood.Click += (s, e) => SendClientChatMessage("How long until my food order arrives?", "Food");

            // VietQR Drawer
            btnOpenVietQrTopUp.Click += (s, e) =>
            {
                pnlVietQrDrawer.Visible = !pnlVietQrDrawer.Visible;
                if (pnlVietQrDrawer.Visible)
                {
                    RefreshVietQrDrawer();
                }
            };

            btnCloseDrawer.Click += (s, e) => pnlVietQrDrawer.Visible = false;

            cboDrawerAmount.SelectedIndex = 1; // Default 50,000 VNĐ
            cboDrawerAmount.SelectedIndexChanged += (s, e) => RefreshVietQrDrawer();

            flpClientChat.SizeChanged += (s, e) =>
            {
                if (IsDisposed || WindowState == FormWindowState.Minimized || flpClientChat.ClientSize.Width < 120)
                    return;

                int targetWidth = Math.Max(280, flpClientChat.ClientSize.Width - 30);
                int contentMax = Math.Max(240, flpClientChat.ClientSize.Width - 50);
                flpClientChat.SuspendLayout();
                foreach (Control c in flpClientChat.Controls)
                {
                    if (c is Panel p)
                    {
                        p.Width = targetWidth;
                        foreach (Control child in p.Controls)
                        {
                            if (child is Label lbl && lbl.Font.Size >= 10F)
                            {
                                lbl.MaximumSize = new Size(contentMax, 0);
                            }
                        }
                    }
                }
                flpClientChat.ResumeLayout(true);
            };
        }

        public void SwitchToChatTab()
        {
            tabMain.SelectedTab = tabChat;
        }

        public void SendClientTypedMessage()
        {
            string text = txtClientChatMessage.Text.Trim();
            if (string.IsNullOrWhiteSpace(text)) return;

            SendClientChatMessage(text, null);
            txtClientChatMessage.Clear();
            txtClientChatMessage.Focus();
        }

        public ChatMessage SendClientChatMessage(string text, string? quickTag = null)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("Message cannot be empty.", nameof(text));

            int stId = CurrentStation?.StationId ?? 1;
            string stName = CurrentStation?.StationName ?? $"PC-{stId:D2}";
            string displayName = string.IsNullOrWhiteSpace(MemberFullName)
                ? (string.IsNullOrWhiteSpace(MemberUsername) ? "Guest" : MemberUsername)
                : MemberFullName;

            return StationChatService.SendMessage(
                stationId: stId,
                stationName: stName,
                senderRole: "Member",
                senderUsername: MemberUsername,
                senderDisplayName: displayName,
                messageText: text,
                quickTag: quickTag);
        }

        public void LoadClientChatHistory()
        {
            int stId = CurrentStation?.StationId ?? 1;
            flpClientChat.SuspendLayout();
            flpClientChat.Controls.Clear();

            var messages = StationChatService.GetMessages(stId);
            foreach (var msg in messages)
            {
                var bubble = CreateClientChatBubble(msg);
                flpClientChat.Controls.Add(bubble);
            }

            flpClientChat.ResumeLayout(true);
            if (flpClientChat.Controls.Count > 0)
            {
                flpClientChat.ScrollControlIntoView(flpClientChat.Controls[^1]);
            }
        }

        private Control CreateClientChatBubble(ChatMessage msg)
        {
            int bubbleWidth = Math.Max(280, flpClientChat.ClientSize.Width - 30);
            int contentMax = Math.Max(240, flpClientChat.ClientSize.Width - 50);

            var pnlBubble = new Panel
            {
                Width = bubbleWidth,
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 8),
                Padding = new Padding(12, 8, 12, 8)
            };

            bool isFromStaff = msg.IsSentByStaff;

            pnlBubble.BackColor = isFromStaff
                ? Color.FromArgb(28, 44, 72)
                : Color.FromArgb(0, 110, 85);

            var lblHeader = new Label
            {
                Text = msg.GetDisplayHeader(),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = isFromStaff ? Color.FromArgb(0, 210, 255) : Color.FromArgb(170, 255, 220),
                Dock = DockStyle.Top,
                AutoSize = true
            };

            var lblContent = new Label
            {
                Text = msg.MessageText,
                Font = new Font("Segoe UI", 10F),
                ForeColor = Color.White,
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(contentMax, 0),
                Margin = new Padding(0, 4, 0, 0)
            };

            pnlBubble.Controls.Add(lblContent);
            pnlBubble.Controls.Add(lblHeader);

            return pnlBubble;
        }

        private void HandleIncomingChatMessage(ChatMessage msg)
        {
            if (IsDisposed || !IsHandleCreated) return;

            int currentStId = CurrentStation?.StationId ?? 1;
            if (msg.StationId != currentStId) return;

            Action renderAction = () =>
            {
                var bubble = CreateClientChatBubble(msg);
                flpClientChat.Controls.Add(bubble);
                flpClientChat.ScrollControlIntoView(bubble);

                if (msg.IsSentByStaff)
                {
                    if (tabMain.SelectedTab == tabChat)
                    {
                        StationChatService.MarkAsReadByMember(currentStId);
                    }
                    else
                    {
                        int unread = StationChatService.GetUnreadCountForStation(currentStId);
                        tabChat.Text = $"SUPPORT & DESK CHAT ({unread})";
                        btnCallStaff.Text = $"Desk Chat ({unread})";
                        btnCallStaff.BackColor = Color.FromArgb(234, 88, 12);
                    }
                }
            };

            if (InvokeRequired)
            {
                try { BeginInvoke(renderAction); } catch { }
            }
            else
            {
                renderAction();
            }
        }

        private void HandleChatUnreadChanged(int stationId)
        {
            if (IsDisposed || !IsHandleCreated) return;

            int currentStId = CurrentStation?.StationId ?? 1;
            if (stationId != currentStId) return;

            Action updateUnreadAction = () =>
            {
                int unread = StationChatService.GetUnreadCountForStation(currentStId);
                if (unread > 0 && tabMain.SelectedTab != tabChat)
                {
                    tabChat.Text = $"SUPPORT & DESK CHAT ({unread})";
                    btnCallStaff.Text = $"Desk Chat ({unread})";
                    btnCallStaff.BackColor = Color.FromArgb(234, 88, 12);
                }
                else if (unread == 0)
                {
                    tabChat.Text = "SUPPORT & DESK CHAT";
                    btnCallStaff.Text = "Call Desk";
                    btnCallStaff.BackColor = Color.FromArgb(217, 119, 6);
                }
            };

            if (InvokeRequired)
            {
                try { BeginInvoke(updateUnreadAction); } catch { }
            }
            else
            {
                updateUnreadAction();
            }
        }

        public void RefreshVietQrDrawer(decimal? overrideAmount = null)
        {
            decimal amt = 50000m;
            if (overrideAmount.HasValue && overrideAmount.Value > 0)
            {
                amt = overrideAmount.Value;
                // Synchronize dropdown if matched
                for (int i = 0; i < cboDrawerAmount.Items.Count; i++)
                {
                    string itemText = cboDrawerAmount.Items[i]?.ToString() ?? "";
                    string numOnly = Regex.Replace(itemText, @"[^0-9]", "");
                    if (decimal.TryParse(numOnly, out decimal d) && d == amt)
                    {
                        cboDrawerAmount.SelectedIndex = i;
                        break;
                    }
                }
            }
            else if (cboDrawerAmount.SelectedItem != null)
            {
                string text = cboDrawerAmount.SelectedItem.ToString() ?? "";
                text = Regex.Replace(text, @"[^0-9]", "");
                if (decimal.TryParse(text, out decimal parsed) && parsed > 0)
                {
                    amt = parsed;
                }
            }

            string user = string.IsNullOrWhiteSpace(MemberUsername)
                ? (string.IsNullOrWhiteSpace(CurrentUserSession.Username) ? "GUEST" : CurrentUserSession.Username)
                : MemberUsername;

            string stName = CurrentStation?.StationName ?? "PC-01";
            string syntax = VietQrHelper.BuildTransferSyntax(stName, user);
            lblDrawerSyntax.Text = $"Memo: {syntax}\nAmount: {amt:N0} VND";

            string payload = VietQrHelper.GenerateWalletTopUpPayload(stName, user, amt);
            var oldImg = picDrawerQr.Image;
            picDrawerQr.Image = VietQrHelper.GenerateQrBitmap(payload, 5);
            oldImg?.Dispose();
        }

        private void SwitchGameCategory(string category, Button activeBtn)
        {
            _currentGameCategory = category;
            foreach (var b in new[] { btnCatAll, btnCatMoba, btnCatFps, btnCatRpg, btnCatSports })
            {
                b.BackColor = Color.FromArgb(30, 38, 52);
            }
            activeBtn.BackColor = Color.FromArgb(0, 180, 136);
            RenderGameCards();
        }

        private void SwitchFoodCategory(string category, Button activeBtn)
        {
            _currentFoodCategory = category;
            foreach (var b in new[] { btnFoodAll, btnFoodDrink, btnFoodMeal, btnFoodSnack })
            {
                b.BackColor = Color.FromArgb(30, 38, 52);
            }
            activeBtn.BackColor = Color.FromArgb(0, 180, 136);
            FilterFoodGrid();
        }

        public void LoadFoodCatalog()
        {
            try
            {
                var allItems = _dbBilling.GetAllServiceItems(activeOnly: true);
                AvailableServiceItems = allItems.Where(i => i.IsActive).ToList();
            }
            catch
            {
                // Fallback in-memory items
                AvailableServiceItems = new List<ServiceItem>
                {
                    new() { ServiceId = 1, ServiceName = "Sting Strawberry Can 330ml", Category = "Drinks", UnitPrice = 15000m, StockQuantity = 50, IsActive = true },
                    new() { ServiceId = 2, ServiceName = "Red Bull Energy Can 250ml", Category = "Drinks", UnitPrice = 20000m, StockQuantity = 40, IsActive = true },
                    new() { ServiceId = 3, ServiceName = "Stir-Fried Noodles with Egg & Sausage", Category = "Food", UnitPrice = 30000m, StockQuantity = 25, IsActive = true },
                    new() { ServiceId = 4, ServiceName = "Crispy Chicken Leg Rice", Category = "Food", UnitPrice = 45000m, StockQuantity = 20, IsActive = true },
                    new() { ServiceId = 5, ServiceName = "Cheese Shaker French Fries", Category = "Snacks", UnitPrice = 25000m, StockQuantity = 30, IsActive = true }
                };
            }

            SetupFoodGridColumns();
            FilterFoodGrid();
        }

        private void SetupFoodGridColumns()
        {
            dgvFoodItems.Columns.Clear();
            dgvFoodItems.AutoGenerateColumns = false;

            dgvFoodItems.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ServiceId",
                HeaderText = "ID",
                DataPropertyName = "ServiceId",
                FillWeight = 30
            });
            dgvFoodItems.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ServiceName",
                HeaderText = "Item Name",
                DataPropertyName = "ServiceName",
                FillWeight = 140
            });
            dgvFoodItems.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Category",
                HeaderText = "Category",
                DataPropertyName = "Category",
                FillWeight = 60
            });
            dgvFoodItems.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "UnitPrice",
                HeaderText = "Unit Price (VND)",
                DataPropertyName = "UnitPrice",
                DefaultCellStyle = new DataGridViewCellStyle { Format = "N0" },
                FillWeight = 60
            });
            dgvFoodItems.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "StockQuantity",
                HeaderText = "Stock",
                DataPropertyName = "StockQuantity",
                FillWeight = 40
            });
        }

        private static bool MatchesFoodCategory(string? itemCategory, string selectedCategory)
        {
            if (string.Equals(selectedCategory, "All", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(selectedCategory, "Tất cả", StringComparison.OrdinalIgnoreCase))
                return true;

            string cat = itemCategory ?? string.Empty;
            if (cat.Contains(selectedCategory, StringComparison.OrdinalIgnoreCase))
                return true;

            return selectedCategory switch
            {
                "Drinks" => cat.Contains("Drink", StringComparison.OrdinalIgnoreCase)
                            || cat.Contains("Beverage", StringComparison.OrdinalIgnoreCase)
                            || cat.Contains("Đồ uống", StringComparison.OrdinalIgnoreCase),
                "Food" => cat.Contains("Food", StringComparison.OrdinalIgnoreCase)
                          || cat.Contains("Meal", StringComparison.OrdinalIgnoreCase)
                          || cat.Contains("Đồ ăn", StringComparison.OrdinalIgnoreCase)
                          || cat.Contains("Món ăn", StringComparison.OrdinalIgnoreCase),
                "Snacks" => cat.Contains("Snack", StringComparison.OrdinalIgnoreCase)
                            || cat.Contains("Ăn vặt", StringComparison.OrdinalIgnoreCase),
                _ => false
            };
        }

        private void FilterFoodGrid()
        {
            var query = AvailableServiceItems.AsEnumerable();

            if (!string.Equals(_currentFoodCategory, "All", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(_currentFoodCategory, "Tất cả", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => MatchesFoodCategory(i.Category, _currentFoodCategory));
            }

            string search = txtSearchFood.Text.Trim();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(i => i.ServiceName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                         i.Category.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            var list = query.ToList();
            dgvFoodItems.DataSource = null;
            dgvFoodItems.DataSource = list;

            if (list.Count > 0)
            {
                dgvFoodItems.Rows[0].Selected = true;
                SelectFoodItem(list[0]);
            }
            else
            {
                SelectFoodItem(null);
            }
        }

        private void DgvFoodItems_SelectionChanged(object? sender, EventArgs e)
        {
            if (dgvFoodItems.CurrentRow?.DataBoundItem is ServiceItem item)
            {
                SelectFoodItem(item);
            }
        }

        private void SelectFoodItem(ServiceItem? item)
        {
            _selectedFoodItem = item;
            if (item == null)
            {
                lblSelectedFoodName.Text = "No item selected";
                lblSelectedFoodPrice.Text = "Unit Price: 0 VND | Stock: 0";
                nudFoodQty.Maximum = 1;
                nudFoodQty.Value = 1;
                nudFoodQty.Enabled = false;
                btnOrderFood.Enabled = false;
                lblOrderTotal.Text = "ORDER TOTAL: 0 VND";
                return;
            }

            lblSelectedFoodName.Text = item.ServiceName;
            lblSelectedFoodPrice.Text = $"Unit Price: {item.UnitPrice:N0} VND | Category: {item.Category} | Stock: {item.StockQuantity}";
            nudFoodQty.Enabled = item.StockQuantity > 0;
            nudFoodQty.Maximum = Math.Max(1, item.StockQuantity);
            nudFoodQty.Value = 1;
            btnOrderFood.Enabled = item.StockQuantity > 0;
            UpdateOrderTotalCalculation();
        }

        private void UpdateOrderTotalCalculation()
        {
            if (_selectedFoodItem == null)
            {
                lblOrderTotal.Text = "ORDER TOTAL: 0 VND";
                return;
            }

            decimal total = _selectedFoodItem.UnitPrice * nudFoodQty.Value;
            lblOrderTotal.Text = $"ORDER TOTAL: {total:N0} VND";
        }

        private void BtnOrderFood_Click(object? sender, EventArgs e)
        {
            if (_selectedFoodItem == null)
            {
                ShowNotification("Please select an F&B item from the menu first.", "No Item Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int qty = (int)nudFoodQty.Value;
            string? note = string.IsNullOrWhiteSpace(txtFoodNote.Text) ? null : txtFoodNote.Text.Trim();

            if (TryOrderFood(_selectedFoodItem.ServiceId, qty, note, out string message))
            {
                ShowNotification(message, "F&B Order Placed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtFoodNote.Clear();
            }
            else
            {
                ShowNotification(message, "Order Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public decimal CalculateCurrentRemainingBalance()
        {
            if (CurrentSession == null) return CurrentBalance;

            DateTime now = DateTime.Now;
            DateTime start = CurrentSession.StartTime;
            if (now < start) now = start;

            TariffCalculatorBase calculator = DBBilling.CreateTariffCalculator(CurrentSession.TariffType, MemberTier);
            decimal estimatedPlayCost = calculator.CalculateCost(start, now, BasePricePerHour);
            decimal totalCost = estimatedPlayCost + CurrentSession.ServiceCost;

            return Math.Max(0m, CurrentBalance - totalCost);
        }

        public bool TryOrderFood(int serviceId, int quantity, string? note, out string message)
        {
            if (CurrentSession == null)
            {
                message = "Session has not been initialized.";
                return false;
            }

            var item = AvailableServiceItems.FirstOrDefault(i => i.ServiceId == serviceId);
            if (item == null)
            {
                message = "F&B item does not exist.";
                return false;
            }

            if (quantity <= 0)
            {
                message = "Order quantity must be greater than 0.";
                return false;
            }

            if (quantity > item.StockQuantity)
            {
                message = $"Only {item.StockQuantity} of '{item.ServiceName}' remaining in stock.";
                return false;
            }

            decimal lineTotal = item.UnitPrice * quantity;
            decimal remainingBal = CalculateCurrentRemainingBalance();
            if (CurrentBalance > 0m && lineTotal > remainingBal)
            {
                message = $"Insufficient wallet balance to place order (need {(lineTotal - remainingBal):N0} VND more). Please top up at the cashier desk.";
                return false;
            }

            try
            {
                bool success = false;
                if (!IsPreviewMode)
                {
                    success = _dbBilling.OrderServiceForSession(CurrentSession.SessionId, serviceId, quantity, note);
                }
                else
                {
                    success = true;
                }

                if (success)
                {
                    var updatedSession = _dbBilling.GetActiveSession(CurrentStation?.StationId ?? CurrentSession.StationId);
                    if (updatedSession != null)
                    {
                        CurrentSession.ServiceCost = updatedSession.ServiceCost;
                        CurrentSession.TotalCost = updatedSession.TotalCost;
                    }
                    else
                    {
                        CurrentSession.ServiceCost += lineTotal;
                        CurrentSession.TotalCost += lineTotal;
                    }

                    item.StockQuantity = Math.Max(0, item.StockQuantity - quantity);

                    _inMemorySessionOrders.Add(new SessionServiceDetail
                    {
                        SessionServiceId = _inMemorySessionOrders.Count + 1,
                        SessionId = CurrentSession.SessionId,
                        ServiceId = item.ServiceId,
                        ServiceName = item.ServiceName,
                        Category = item.Category,
                        Quantity = quantity,
                        UnitPrice = item.UnitPrice,
                        TotalPrice = lineTotal,
                        OrderedAt = DateTime.Now,
                        Note = note
                    });

                    // Reload Session Orders & Refresh UI
                    LoadSessionOrders();
                    UpdateRealtimeHud();
                    FilterFoodGrid();
                    SelectFoodItem(item);

                    string noteText = string.IsNullOrEmpty(note) ? string.Empty : $"\nNote: {note}";
                    message = $"Successfully ordered {quantity}x {item.ServiceName}!\nF&B Total: {lineTotal:N0} VND.{noteText}\nYour order is being prepared at the counter!";
                    return true;
                }

                message = "The counter system could not accept this order.";
                return false;
            }
            catch (Exception ex)
            {
                message = $"Order error: {ex.Message}";
                return false;
            }
        }

        public void LoadSessionOrders()
        {
            if (CurrentSession == null) return;

            try
            {
                SessionServices = _dbBilling.GetSessionServices(CurrentSession.SessionId);
            }
            catch
            {
                SessionServices = new List<SessionServiceDetail>();
            }

            if ((SessionServices == null || SessionServices.Count == 0) && _inMemorySessionOrders.Count > 0)
            {
                SessionServices = new List<SessionServiceDetail>(_inMemorySessionOrders);
            }

            dgvSessionOrders.DataSource = null;
            dgvSessionOrders.AutoGenerateColumns = false;
            dgvSessionOrders.Columns.Clear();

            dgvSessionOrders.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ServiceName",
                HeaderText = "Item",
                DataPropertyName = "ServiceName",
                FillWeight = 110
            });
            dgvSessionOrders.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Quantity",
                HeaderText = "Qty",
                DataPropertyName = "Quantity",
                FillWeight = 30
            });
            dgvSessionOrders.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "TotalPrice",
                HeaderText = "Total (VND)",
                DataPropertyName = "TotalPrice",
                DefaultCellStyle = new DataGridViewCellStyle { Format = "N0" },
                FillWeight = 60
            });
            dgvSessionOrders.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "OrderedAt",
                HeaderText = "Time",
                DataPropertyName = "OrderedAt",
                DefaultCellStyle = new DataGridViewCellStyle { Format = "HH:mm" },
                FillWeight = 50
            });
            dgvSessionOrders.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Note",
                HeaderText = "Note",
                DataPropertyName = "Note",
                FillWeight = 70
            });
            dgvSessionOrders.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "OrderStatus",
                HeaderText = "Status",
                DataPropertyName = "OrderStatusDisplay",
                FillWeight = 55
            });

            dgvSessionOrders.DataSource = SessionServices;
        }

        public void UpdateRealtimeHud()
        {
            // Update Hardware Specs and Network Latency HUD
            string pingLabel = NetworkPingMs < 30 ? "Stable" : (NetworkPingMs < 80 ? "Moderate" : "High");
            lblHardwareLatencyHud.Text = $"{HardwareSpecs} | Ping {NetworkPingMs}ms ({pingLabel})";

            if (CurrentSession == null) return;

            DateTime now = DateTime.Now;
            DateTime start = CurrentSession.StartTime;
            if (now < start) now = start;

            TimeSpan elapsed = now - start;
            lblPlayedTime.Text = $"Elapsed: {(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";

            // Calculate Play Cost (synced with Happy Hours & TariffCalculator in POS and CloseStationSession)
            string memberTier = MemberTier;
            decimal effectiveRate = DBBilling.ResolveEffectiveHourlyRate(CurrentSession.TariffType, BasePricePerHour, now, out _);
            TariffCalculatorBase calculator = DBBilling.CreateTariffCalculator(CurrentSession.TariffType, memberTier, configuredPlan: null, referenceTime: now);
            decimal estimatedPlayCost = calculator.CalculateCost(start, now, effectiveRate);

            lblPlayCost.Text = $"Play Fee: {estimatedPlayCost:N0} VND";
            lblServiceCost.Text = $"F&B Services: {CurrentSession.ServiceCost:N0} VND";

            decimal totalCost = estimatedPlayCost + CurrentSession.ServiceCost;
            decimal remainingBalance = Math.Max(0m, CurrentBalance - totalCost);
            lblRemainingBalance.Text = $"Est. Remaining Balance: {remainingBalance:N0} VND";
            lblWalletBalance.Text = $"Wallet: {CurrentBalance:N0} VND";

            // Estimate Remaining Time
            decimal discount = MemberTierTariff.GetDefaultDiscountRate(memberTier);
            decimal hourlyRate = effectiveRate * (1m - discount);
            if (hourlyRate <= 0m) hourlyRate = 8000m;

            if (remainingBalance > 0m)
            {
                _isOutOfTimeLocked = false;
                double remainingHours = (double)(remainingBalance / hourlyRate);
                TimeSpan remainingTime = TimeSpan.FromHours(remainingHours);
                lblRemainingTime.Text = $"Remaining: {(int)remainingTime.TotalHours:D2}:{remainingTime.Minutes:D2}:{remainingTime.Seconds:D2}";
                lblRemainingTime.ForeColor = Color.FromArgb(0, 220, 255);
            }
            else
            {
                lblRemainingTime.Text = "Remaining: 00:00:00 (Out of Time / Top Up)";
                lblRemainingTime.ForeColor = Color.FromArgb(255, 99, 99);

                // Enforce out-of-time protection
                if (IsGameRunning)
                {
                    StopGame();
                }

                if (!IsScreenLocked && !_isOutOfTimeLocked)
                {
                    _isOutOfTimeLocked = true;
                    LockStation();
                    lblLockSubtitle.Text = $"OUT OF PLAY TIME!\nCustomer: {MemberFullName} ({MemberUsername}) | Station: {CurrentStation?.StationName ?? "PC-01"}\nAccount balance is depleted (0 VND). Please top up at the cashier desk to continue!";
                    lblUnlockError.Text = "Out of play time! Please top up your wallet at the cashier desk.";
                    lblUnlockError.Visible = true;
                }
            }
        }

        public void LockStation()
        {
            IsScreenLocked = true;
            pnlLockOverlay.Visible = true;
            pnlLockOverlay.BringToFront();
            lblLockSubtitle.Text = $"Customer: {MemberFullName} ({MemberUsername}) | Station: {CurrentStation?.StationName ?? "PC-01"}\nYour session timer is still running and your account data is safely protected.";
            lblUnlockError.Visible = false;
            txtUnlockPassword.Clear();
            txtUnlockPassword.Focus();
        }

        public bool TryUnlockStation(string password, out string message)
        {
            if (_isServerForceLocked)
            {
                message = "This workstation was force-locked by the Cashier Server. Please contact front desk staff to unlock.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                message = "Please enter your password to unlock.";
                return false;
            }

            try
            {
                // Allow member password, admin master unlock, or current user session
                bool valid = _dbUser.TryAuthenticate(MemberUsername, password, out var authUser, out string authError)
                             || _dbUser.TryAuthenticate("admin", password, out authUser, out _)
                             || _dbUser.TryAuthenticate(CurrentUserSession.Username, password, out authUser, out _);

                if (valid)
                {
                    decimal remaining = CalculateCurrentRemainingBalance();
                    if (_isOutOfTimeLocked && remaining <= 0m && authUser?.Role != "Admin" && authUser?.Role != "Staff")
                    {
                        var freshUser = _dbUser.GetById(MemberUserId);
                        if (freshUser != null && freshUser.Balance > CurrentBalance)
                        {
                            CurrentBalance = freshUser.Balance;
                            _isOutOfTimeLocked = false;
                        }
                        else
                        {
                            message = "Wallet balance is still 0 VND. Please top up at the cashier desk before unlocking.";
                            return false;
                        }
                    }

                    IsScreenLocked = false;
                    _isOutOfTimeLocked = false;
                    pnlLockOverlay.Visible = false;
                    txtUnlockPassword.Clear();
                    lblUnlockError.Visible = false;
                    message = "Station unlocked successfully!";
                    UpdateRealtimeHud();
                    return true;
                }

                message = string.IsNullOrWhiteSpace(authError) ? "Incorrect password." : authError;
                return false;
            }
            catch (Exception ex)
            {
                message = $"Authentication error: {ex.Message}";
                return false;
            }
        }

        private void TryUnlockStationFromUi()
        {
            if (TryUnlockStation(txtUnlockPassword.Text, out string message))
            {
                lblUnlockError.Visible = false;
            }
            else
            {
                lblUnlockError.Text = message;
                lblUnlockError.Visible = true;
                txtUnlockPassword.SelectAll();
                txtUnlockPassword.Focus();
            }
        }

        private void ApplyClientBranding()
        {
            var profile = CenterProfileService.Current;
            lblCenterBranding.Text = $"{profile.DisplayCenterName.ToUpperInvariant()} CLIENT";
            Text = $"{profile.DisplayCenterName} Client HUD — Workstation Dashboard";
        }

        public void ForceLockByServer(string reason)
        {
            _isServerForceLocked = true;
            IsScreenLocked = true;
            pnlLockOverlay.Visible = true;
            pnlLockOverlay.BringToFront();
            lblLockTitle.Text = "STATION LOCKED BY SERVER";
            lblLockSubtitle.Text = $"Customer: {MemberFullName} ({MemberUsername}) | Station: {CurrentStation?.StationName ?? "PC-01"}\n" +
                                  $"Reason: {(string.IsNullOrWhiteSpace(reason) ? "Gaming center policy violation" : reason)}\n" +
                                  $"Please contact the Cashier Desk ({CenterProfileService.Current.FullVenueLabel}) for assistance.";
            txtUnlockPassword.Visible = false;
            btnUnlock.Visible = false;
            lblUnlockError.Text = "Force-locked by Server. Self-unlock is disabled.";
            lblUnlockError.ForeColor = Color.FromArgb(239, 68, 68);
            lblUnlockError.Visible = true;
        }

        public void UnlockByServer()
        {
            _isServerForceLocked = false;
            IsScreenLocked = false;
            _isOutOfTimeLocked = false;
            pnlLockOverlay.Visible = false;
            txtUnlockPassword.Visible = true;
            btnUnlock.Visible = true;
            lblLockTitle.Text = "STATION LOCKED — AWAY FROM KEYBOARD";
            lblUnlockError.Visible = false;
            UpdateRealtimeHud();
        }

        public void KillAppByServer(string appOrProcess)
        {
            if (RunningGame != null)
            {
                string stoppedName = RunningGame.Name;
                StopGame();
                ShowNotification(
                    $"Game [{stoppedName}] was remotely closed by the Cashier Server!",
                    "Remote App Termination",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        public void CaptureClientScreenshot()
        {
            try
            {
                if (Width <= 0 || Height <= 0) return;
                var bmp = new Bitmap(Width, Height);
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                StationRemoteControlService.ReportScreenshot(CurrentStation?.StationId ?? 1, bmp);
            }
            catch
            {
                // Suppress non-interactive test headless errors
            }
        }

        private void HandleRemoteCommand(RemoteCommand cmd)
        {
            if (cmd == null || IsDisposed || Disposing) return;
            int myStationId = CurrentStation?.StationId ?? 1;
            if (cmd.TargetStationId != 0 && cmd.TargetStationId != myStationId)
                return;

            if (InvokeRequired)
            {
                try
                {
                    if (IsHandleCreated)
                    {
                        BeginInvoke(new Action(() => HandleRemoteCommand(cmd)));
                    }
                }
                catch
                {
                    // Disposed
                }
                return;
            }

            switch (cmd.CommandType)
            {
                case RemoteCommandType.ForceLock:
                    ForceLockByServer(cmd.Payload);
                    break;

                case RemoteCommandType.Unlock:
                    UnlockByServer();
                    break;

                case RemoteCommandType.KillRunningApp:
                    KillAppByServer(cmd.Payload);
                    break;

                case RemoteCommandType.AlertPopup:
                case RemoteCommandType.BroadcastPopup:
                    ShowNotification(
                        cmd.Payload,
                        string.IsNullOrWhiteSpace(cmd.AdditionalInfo) ? "MESSAGE FROM CASHIER DESK" : cmd.AdditionalInfo,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    break;

                case RemoteCommandType.TransferStation:
                    if (cmd.TargetStationId == myStationId)
                    {
                        ShowNotification(
                            $"Your session has been transferred to [{cmd.AdditionalInfo}]. This station will now sign out automatically.",
                            "Station Transferred",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        IsLogoutRequested = true;
                        EndSessionAndLogout();
                    }
                    break;

                case RemoteCommandType.Shutdown:
                case RemoteCommandType.Restart:
                    string actionText = (cmd.CommandType == RemoteCommandType.Restart) ? "Restart" : "Shutdown";
                    ShowNotification(
                        $"This station received a {actionText} command from the Cashier Desk. Closing session...",
                        "Server Command",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    IsLogoutRequested = true;
                    EndSessionAndLogout();
                    break;

                case RemoteCommandType.CaptureScreenshot:
                    CaptureClientScreenshot();
                    break;
            }
        }

        public void OpenChangePasswordDialog()
        {
            using var dlg = new FormChangePasswordDialog(_dbUser, MemberUsername);
            dlg.ShowDialog(this);
        }

        public void CallStaff(string reason)
        {
            LastStaffCallReason = reason;
            string stName = CurrentStation?.StationName ?? "PC-01";

            StaffCallQueue.Enqueue(new StaffCallNotification
            {
                StationId = CurrentStation?.StationId ?? 1,
                StationName = stName,
                MemberUsername = MemberUsername,
                MemberFullName = MemberFullName,
                Reason = reason,
                Timestamp = DateTime.Now
            });

            StationChatService.SendMessage(
                CurrentStation?.StationId ?? 1,
                stName,
                "Member",
                MemberUsername,
                MemberFullName,
                $"[Desk Call Request]: {reason}",
                "CallStaff");

            ShowNotification(
                $"Support request sent to the cashier desk for {stName}!\nDetails: {reason}\nStaff will assist you shortly.",
                "Desk Notified",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void PromptCallStaff()
        {
            using var dlg = new Form();
            dlg.Text = "Call Staff / Desk Support";
            dlg.Size = new Size(420, 310);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.BackColor = Color.FromArgb(20, 26, 38);
            dlg.ForeColor = Color.White;

            var lblPrompt = new Label
            {
                Text = "Select a support request to send to the cashier desk:",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 15),
                Size = new Size(360, 25)
            };

            var cboReason = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 10F),
                Location = new Point(20, 48),
                Size = new Size(360, 30),
                BackColor = Color.FromArgb(30, 38, 52),
                ForeColor = Color.White
            };
            cboReason.Items.AddRange(new object[]
            {
                "Top up member wallet at station",
                "Check F&B order status",
                "Hardware issue (Mouse / Keyboard / Headset / Monitor)",
                "Game error / Patch update needed",
                "Other support request"
            });
            cboReason.SelectedIndex = 0;

            var txtCustom = new TextBox
            {
                Font = new Font("Segoe UI", 9.5F),
                Location = new Point(20, 90),
                Size = new Size(360, 26),
                BackColor = Color.FromArgb(30, 38, 52),
                ForeColor = Color.White,
                PlaceholderText = "Additional notes (optional)..."
            };

            var btnOpenChatDirectly = new Button
            {
                Text = "OPEN LIVE TWO-WAY CHAT TAB",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = Color.FromArgb(13, 148, 136),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(20, 130),
                Size = new Size(360, 34)
            };
            btnOpenChatDirectly.Click += (s, e) =>
            {
                dlg.DialogResult = DialogResult.Ignore;
                dlg.Close();
                SwitchToChatTab();
            };

            var btnSend = new Button
            {
                Text = "SEND REQUEST",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                BackColor = Color.FromArgb(217, 119, 6),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(190, 180),
                Size = new Size(190, 42),
                DialogResult = DialogResult.OK
            };

            var btnCancel = new Button
            {
                Text = "CANCEL",
                Font = new Font("Segoe UI", 9.5F),
                BackColor = Color.FromArgb(50, 60, 80),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(70, 180),
                Size = new Size(100, 42),
                DialogResult = DialogResult.Cancel
            };

            dlg.Controls.Add(lblPrompt);
            dlg.Controls.Add(cboReason);
            dlg.Controls.Add(txtCustom);
            dlg.Controls.Add(btnOpenChatDirectly);
            dlg.Controls.Add(btnSend);
            dlg.Controls.Add(btnCancel);
            dlg.AcceptButton = btnSend;
            dlg.CancelButton = btnCancel;

            var result = dlg.ShowDialog(this);
            if (result == DialogResult.OK)
            {
                string baseReason = cboReason.SelectedItem?.ToString() ?? "Station customer support";
                string extra = txtCustom.Text.Trim();
                string finalReason = string.IsNullOrEmpty(extra) ? baseReason : $"{baseReason} - {extra}";
                CallStaff(finalReason);
            }
        }

        public bool EndSessionAndLogout()
        {
            if (CurrentStation == null)
            {
                IsLogoutRequested = true;
                Close();
                return true;
            }

            if (IsPreviewMode)
            {
                ShowNotification("Closed client workstation preview.", "Preview Closed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                IsLogoutRequested = true;
                Close();
                return true;
            }

            DateTime endTime = DateTime.Now;
            DateTime start = CurrentSession?.StartTime ?? endTime.AddHours(-1);
            TimeSpan elapsed = endTime - start;
            string memberTier = MemberTier;
            var calc = DBBilling.CreateTariffCalculator(CurrentSession?.TariffType ?? "MemberTier", memberTier);
            decimal playCost = calc.CalculateCost(start, endTime, BasePricePerHour);
            decimal serviceCost = CurrentSession?.ServiceCost ?? 0m;
            decimal total = playCost + serviceCost;

            try
            {
                var result = _dbBilling.CloseStationSession(
                    CurrentStation.StationId,
                    BasePricePerHour,
                    endTime,
                    allowCashSupplement: false,
                    fallbackUserId: MemberUserId,
                    fallbackTariffType: CurrentSession?.TariffType,
                    fallbackStartTime: start,
                    processedByUserId: MemberUserId);

                string msg =
                    $"SESSION CHECKOUT SUMMARY — STATION {result.StationName}\n" +
                    $"----------------------------------------\n" +
                    $"• Customer: {MemberFullName} ({MemberUsername})\n" +
                    $"• Session Time: {result.StartTime:HH:mm:ss} -> {result.EndTime:HH:mm:ss} ({(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2})\n" +
                    $"• Play Fee: {result.PlayCost:N0} VND\n" +
                    $"• F&B Services: {result.ServiceCost:N0} VND\n" +
                    $"• TOTAL DEDUCTED: {result.TotalCost:N0} VND\n" +
                    $"• REMAINING WALLET: {(result.RemainingBalance.HasValue ? result.RemainingBalance.Value.ToString("N0") : "0")} VND\n" +
                    $"----------------------------------------\n" +
                    $"Thank you for gaming at {CenterProfileService.Current.DisplayCenterName}!";

                ShowNotification(msg, "Session Ended", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ShowNotification($"Session closed with estimated balance: {ex.Message}", "Session Ended", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            IsLogoutRequested = true;
            Close();
            return true;
        }

        private void ConfirmEndSessionAndLogout()
        {
            var confirm = ShowNotification(
                $"Are you sure you want to end your session and sign out of {CurrentStation?.StationName ?? "PC"}?",
                "Confirm Sign Out",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm == DialogResult.Yes)
            {
                EndSessionAndLogout();
            }
        }
    }
}
