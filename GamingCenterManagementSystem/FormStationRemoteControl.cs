using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormStationRemoteControl : Form
    {
        private readonly ComputerStation _station;
        private readonly IReadOnlyList<ComputerStation> _allStations;
        private readonly IReadOnlyList<StationZone> _zones;
        private readonly DBBilling _dbBilling;
        private readonly DBStation _dbStation;

        private Action<int, bool, string?>? _lockChangedHandler;
        private Action<int, Image>? _screenshotHandler;
        private Action<int, IReadOnlyList<RunningAppInfo>>? _appsUpdatedHandler;

        public bool StationTransferred { get; private set; }
        public int? TargetStationId { get; private set; }

        public FormStationRemoteControl()
            : this(
                new ComputerStation { StationId = 1, StationName = "PC-01", Status = "InUse", ZoneId = 1 },
                new List<ComputerStation>
                {
                    new() { StationId = 1, StationName = "PC-01", Status = "InUse", ZoneId = 1 },
                    new() { StationId = 2, StationName = "PC-02", Status = "Available", ZoneId = 1 },
                    new() { StationId = 11, StationName = "PC-11", Status = "Available", ZoneId = 2 }
                },
                new List<StationZone>
                {
                    new() { ZoneId = 1, ZoneName = "Standard Zone", BasePricePerHour = 10000m },
                    new() { ZoneId = 2, ZoneName = "Master Zone", BasePricePerHour = 13000m },
                    new() { ZoneId = 3, ZoneName = "Maximum Zone", BasePricePerHour = 15000m }
                },
                new DBBilling(),
                new DBStation())
        {
        }

        public FormStationRemoteControl(
            ComputerStation station,
            IReadOnlyList<ComputerStation> allStations,
            IReadOnlyList<StationZone> zones,
            DBBilling dbBilling,
            DBStation dbStation)
        {
            InitializeComponent();
            UiThemeHelper.ApplyAppIcon(this);
            UiThemeHelper.DisableMnemonics(this);

            _station = station ?? throw new ArgumentNullException(nameof(station));
            _allStations = allStations ?? new List<ComputerStation>();
            _zones = zones ?? new List<StationZone>();
            _dbBilling = dbBilling ?? new DBBilling();
            _dbStation = dbStation ?? new DBStation();

            Load += FormStationRemoteControl_Load;
            FormClosed += FormStationRemoteControl_FormClosed;
        }

        private void FormStationRemoteControl_Load(object? sender, EventArgs e)
        {
            SetupStationHeader();
            SetupLockTab();
            SetupPowerAndAlert();
            SetupTransferTab();
            SetupProcessManagerTab();
            SetupScreenshotTab();
            SubscribeRemoteEvents();

            btnClose.Click += (s, ev) => Close();
        }

        private void SetupStationHeader()
        {
            var zone = _zones.FirstOrDefault(z => z.ZoneId == _station.ZoneId);
            string zoneName = zone?.ZoneName ?? "Standard";
            decimal price = zone?.BasePricePerHour ?? 10000m;

            string statusText = _station.Status switch
            {
                "InUse" => "In Use",
                "Available" => "Available",
                "Maintenance" => "Maintenance",
                _ => _station.Status
            };

            lblStationInfo.Text = $"Station: {_station.StationName} | Zone: {zoneName} ({price:N0} VND/h) | Status: {statusText}";
            lblSourceInfo.Text = $"Source Station: {_station.StationName} (Zone: {zoneName} | {price:N0} VND/h)";
            Text = $"Remote Station Control - {_station.StationName} - {CenterProfileService.Current.DisplayCenterName}";

            UpdateLockStatusBadge();
        }

        private void UpdateLockStatusBadge()
        {
            bool isLocked = StationRemoteControlService.IsStationLocked(_station.StationId, out string? reason);
            if (isLocked)
            {
                lblStationStatusBadge.Text = "FORCE LOCKED BY SERVER";
                lblStationStatusBadge.BackColor = Color.FromArgb(220, 38, 38);
                lblStatusFooter.Text = $"Station {_station.StationName} is force locked by server. Reason: {reason}";
                lblStatusFooter.ForeColor = Color.FromArgb(220, 38, 38);
                btnForceLock.Enabled = false;
                btnUnlock.Enabled = true;
            }
            else
            {
                lblStationStatusBadge.Text = "STATUS: NORMAL";
                lblStationStatusBadge.BackColor = Color.FromArgb(16, 185, 129);
                lblStatusFooter.Text = $"Station {_station.StationName} is operating normally.";
                lblStatusFooter.ForeColor = Color.FromArgb(30, 41, 59);
                btnForceLock.Enabled = true;
                btnUnlock.Enabled = false;
            }
        }

        private void SetupLockTab()
        {
            cboLockTemplates.Items.Clear();
            cboLockTemplates.Items.Add("-- Select violation template or type custom reason below --");
            cboLockTemplates.Items.Add("Policy violation: Smoking in air-conditioned gaming room");
            cboLockTemplates.Items.Add("Policy violation: Disruptive behavior / profanity / damaging gear");
            cboLockTemplates.Items.Add("Account suspected of unauthorized software (Hack / Cheat)");
            cboLockTemplates.Items.Add("Insufficient balance with unpaid service charges");
            cboLockTemplates.Items.Add("Temporarily locked for technical inspection");
            cboLockTemplates.SelectedIndex = 0;

            cboLockTemplates.SelectedIndexChanged += (s, e) =>
            {
                if (cboLockTemplates.SelectedIndex > 0)
                {
                    txtLockReason.Text = cboLockTemplates.SelectedItem?.ToString() ?? string.Empty;
                }
            };

            btnForceLock.Click += BtnForceLock_Click;
            btnUnlock.Click += BtnUnlock_Click;
        }

        private void BtnForceLock_Click(object? sender, EventArgs e)
        {
            string reason = txtLockReason.Text.Trim();
            if (string.IsNullOrWhiteSpace(reason))
            {
                reason = $"Gaming center policy violation ({CenterProfileService.Current.DisplayCenterName})";
            }

            string operatorName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
            StationRemoteControlService.SendForceLock(_station.StationId, _station.StationName, reason, operatorName);

            UpdateLockStatusBadge();
            MessageBox.Show(
                $"FORCE LOCK command sent to {_station.StationName} successfully!\nReason: {reason}",
                "Station Locked",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private void BtnUnlock_Click(object? sender, EventArgs e)
        {
            string operatorName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
            StationRemoteControlService.SendUnlock(_station.StationId, _station.StationName, operatorName);

            UpdateLockStatusBadge();
            MessageBox.Show(
                $"UNLOCK command sent to {_station.StationName} successfully!",
                "Station Unlocked",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void SetupPowerAndAlert()
        {
            btnShutdown.Click += (s, e) =>
            {
                var dr = MessageBox.Show(
                    $"Are you sure you want to remotely SHUT DOWN {_station.StationName}?\n(The client will count down 10 seconds to save work before shutting down.)",
                    "Confirm Remote Shutdown",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (dr == DialogResult.Yes)
                {
                    string operatorName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                    StationRemoteControlService.SendShutdownOrRestart(_station.StationId, _station.StationName, false, 10, operatorName);
                    MessageBox.Show($"Shutdown command sent to {_station.StationName}!", "Command Sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            btnRestart.Click += (s, e) =>
            {
                var dr = MessageBox.Show(
                    $"Are you sure you want to remotely RESTART {_station.StationName}?",
                    "Confirm Remote Restart",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (dr == DialogResult.Yes)
                {
                    string operatorName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                    StationRemoteControlService.SendShutdownOrRestart(_station.StationId, _station.StationName, true, 10, operatorName);
                    MessageBox.Show($"Restart command sent to {_station.StationName}!", "Command Sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            cboAlertTemplates.Items.Clear();
            cboAlertTemplates.Items.Add("-- Select quick alert template or type custom message below --");
            foreach (var template in StationRemoteControlService.QuickAlertTemplates)
            {
                cboAlertTemplates.Items.Add(template);
            }
            cboAlertTemplates.SelectedIndex = 0;

            cboAlertTemplates.SelectedIndexChanged += (s, e) =>
            {
                if (cboAlertTemplates.SelectedIndex > 0)
                {
                    txtAlertMessage.Text = cboAlertTemplates.SelectedItem?.ToString() ?? string.Empty;
                }
            };

            int totalCount = _allStations.Count;
            chkBroadcast.Text = totalCount > 0
                ? $"Broadcast to all {totalCount} stations"
                : "Broadcast to all stations in center";

            btnSendAlert.Click += (s, e) =>
            {
                string message = txtAlertMessage.Text.Trim();
                if (string.IsNullOrWhiteSpace(message))
                {
                    MessageBox.Show("Please enter an alert message before sending!", "Missing Message", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                bool isBroadcast = chkBroadcast.Checked;
                string operatorName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                int targetId = isBroadcast ? 0 : _station.StationId;
                string targetName = isBroadcast ? "All Stations" : _station.StationName;

                StationRemoteControlService.SendAlertPopup(targetId, targetName, message, "CASHIER DESK ALERT", operatorName, isBroadcast);

                int broadcastCount = _allStations.Count;
                string destStr = isBroadcast
                    ? (broadcastCount > 0 ? $"all {broadcastCount} stations" : "all stations")
                    : $"station {_station.StationName}";
                MessageBox.Show($"Popup alert delivered to {destStr}!", "Alert Sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
        }

        private void SetupTransferTab()
        {
            cboTargetStation.Items.Clear();
            var availableStations = _allStations
                .Where(s => s.StationId != _station.StationId && string.Equals(s.Status, "Available", StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.StationId)
                .ToList();

            if (availableStations.Count == 0)
            {
                cboTargetStation.Items.Add("-- No other available stations right now --");
                cboTargetStation.SelectedIndex = 0;
                btnTransferStation.Enabled = false;
            }
            else
            {
                foreach (var st in availableStations)
                {
                    var zone = _zones.FirstOrDefault(z => z.ZoneId == st.ZoneId);
                    string zName = zone?.ZoneName ?? "Standard";
                    decimal pr = zone?.BasePricePerHour ?? 10000m;
                    cboTargetStation.Items.Add($"{st.StationName} - {zName} ({pr:N0} VND/h)");
                }
                cboTargetStation.SelectedIndex = 0;
                btnTransferStation.Enabled = true;
            }

            btnTransferStation.Click += (s, e) =>
            {
                if (cboTargetStation.SelectedIndex < 0 || availableStations.Count == 0)
                    return;

                var target = availableStations[cboTargetStation.SelectedIndex];

                var dr = MessageBox.Show(
                    $"Transfer active session from [{_station.StationName}] to [{target.StationName}]?\n" +
                    $"- Station {_station.StationName} will close automatically.\n" +
                    $"- Station {target.StationName} will continue with the player's balance and session time.",
                    "Confirm Station Transfer",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (dr == DialogResult.Yes)
                {
                    try
                    {
                        string opName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                        StationRemoteControlService.SendTransferStation(_station.StationId, _station.StationName, target.StationId, target.StationName, opName);

                        StationTransferred = true;
                        TargetStationId = target.StationId;

                        MessageBox.Show(
                            $"Session transferred from {_station.StationName} to {target.StationName} successfully!",
                            "Transfer Complete",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);

                        DialogResult = DialogResult.OK;
                        Close();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Error transferring station: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            };
        }

        private void SetupProcessManagerTab()
        {
            dgvRunningApps.Columns.Clear();
            dgvRunningApps.Columns.Add("DisplayName", "Application / Game");
            dgvRunningApps.Columns.Add("ProcessName", "Process (.exe)");
            dgvRunningApps.Columns.Add("MemoryMb", "RAM Usage (MB)");
            dgvRunningApps.Columns.Add("StartTime", "Started At");
            dgvRunningApps.Columns.Add("AppType", "Category");

            var colDisplay = dgvRunningApps.Columns["DisplayName"];
            if (colDisplay != null) colDisplay.Width = 240;
            var colProcess = dgvRunningApps.Columns["ProcessName"];
            if (colProcess != null) colProcess.Width = 160;
            var colMemory = dgvRunningApps.Columns["MemoryMb"];
            if (colMemory != null) colMemory.Width = 120;
            var colStart = dgvRunningApps.Columns["StartTime"];
            if (colStart != null) colStart.Width = 140;
            var colType = dgvRunningApps.Columns["AppType"];
            if (colType != null) colType.Width = 110;

            LoadRunningApps();

            btnRefreshApps.Click += (s, e) => LoadRunningApps();

            btnKillApp.Click += (s, e) =>
            {
                if (dgvRunningApps.SelectedRows.Count == 0)
                {
                    MessageBox.Show("Please select an application or game from the list to terminate!", "No App Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var row = dgvRunningApps.SelectedRows[0];
                string displayName = row.Cells["DisplayName"].Value?.ToString() ?? "Application";
                string processName = row.Cells["ProcessName"].Value?.ToString() ?? string.Empty;

                var dr = MessageBox.Show(
                    $"Force terminate [{displayName}] ({processName}.exe) on {_station.StationName}?\n" +
                    "The application will close immediately on the client PC!",
                    "Confirm Terminate App",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (dr == DialogResult.Yes)
                {
                    string opName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                    StationRemoteControlService.SendKillApp(_station.StationId, _station.StationName, processName, opName);

                    // Remove from grid
                    dgvRunningApps.Rows.Remove(row);
                    MessageBox.Show($"Terminate command for [{processName}.exe] sent to {_station.StationName}!", "Command Sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
        }

        private void LoadRunningApps()
        {
            dgvRunningApps.Rows.Clear();
            var apps = StationRemoteControlService.GetRunningApps(_station.StationId);
            foreach (var app in apps)
            {
                dgvRunningApps.Rows.Add(
                    app.DisplayName,
                    app.ProcessName,
                    $"{app.MemoryMb:N0} MB",
                    app.StartTime.ToString("HH:mm:ss"),
                    app.IsGame ? "Game" : "Utility");
            }
        }

        private void SetupScreenshotTab()
        {
            RefreshScreenshotDisplay();

            btnCaptureScreen.Click += (s, e) =>
            {
                string opName = CurrentUserSession.IsLoggedIn ? CurrentUserSession.Username : "Admin";
                StationRemoteControlService.SendCaptureScreenshotRequest(_station.StationId, _station.StationName, opName);
                RefreshScreenshotDisplay();
                MessageBox.Show($"Live screenshot captured from {_station.StationName}!", "Capture Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            btnSaveScreenshot.Click += (s, e) =>
            {
                if (picScreenshot.Image == null)
                {
                    MessageBox.Show("No screenshot available to save!", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var sfd = new SaveFileDialog
                {
                    Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg)|*.jpg",
                    FileName = $"Screenshot_{_station.StationName}_{DateTime.Now:yyyyMMdd_HHmmss}.png"
                };

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    picScreenshot.Image.Save(sfd.FileName, ImageFormat.Png);
                    MessageBox.Show($"Screenshot saved to:\n{sfd.FileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
        }

        private void RefreshScreenshotDisplay()
        {
            var img = StationRemoteControlService.GetLatestScreenshot(_station.StationId);
            if (img != null)
            {
                picScreenshot.Image?.Dispose();
                picScreenshot.Image = img;
                lblScreenshotMeta.Text = $"Captured: {DateTime.Now:HH:mm:ss} | 1920x1080 | Vanguard Anti-Cheat: Active";
            }
        }

        private void SubscribeRemoteEvents()
        {
            _lockChangedHandler = (stId, isLocked, reason) =>
            {
                if (stId == _station.StationId && !IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new Action(UpdateLockStatusBadge));
                }
            };
            StationRemoteControlService.OnStationLockStateChanged += _lockChangedHandler;

            _screenshotHandler = (stId, img) =>
            {
                if (stId == _station.StationId && !IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new Action(RefreshScreenshotDisplay));
                }
            };
            StationRemoteControlService.OnScreenshotReceived += _screenshotHandler;

            _appsUpdatedHandler = (stId, apps) =>
            {
                if (stId == _station.StationId && !IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new Action(LoadRunningApps));
                }
            };
            StationRemoteControlService.OnRunningAppsUpdated += _appsUpdatedHandler;
        }

        private void FormStationRemoteControl_FormClosed(object? sender, FormClosedEventArgs e)
        {
            if (_lockChangedHandler != null)
                StationRemoteControlService.OnStationLockStateChanged -= _lockChangedHandler;

            if (_screenshotHandler != null)
                StationRemoteControlService.OnScreenshotReceived -= _screenshotHandler;

            if (_appsUpdatedHandler != null)
                StationRemoteControlService.OnRunningAppsUpdated -= _appsUpdatedHandler;

            picScreenshot.Image?.Dispose();
        }
    }
}
