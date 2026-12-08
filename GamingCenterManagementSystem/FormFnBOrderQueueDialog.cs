using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Counter F&amp;B order approval queue (Pending -&gt; Served / Cancelled with stock restore).
    /// Allows Staff and Admin to process food and drink orders from client stations or POS.
    /// </summary>
    public sealed class FormFnBOrderQueueDialog : Form
    {
        private readonly DBBilling _dbBilling;
        private readonly DataGridView _dgvOrders = new();
        private readonly CheckBox _chkShowAll = new();
        private readonly Label _lblSummary = new();
        private readonly Button _btnServed = new();
        private readonly Button _btnCancelOrder = new();
        private readonly Button _btnRefresh = new();
        private readonly Button _btnClose = new();

        private List<PendingServiceOrderDetail> _orders = new();

        public event Action? OrderStatusUpdated;
        public IReadOnlyList<PendingServiceOrderDetail> CurrentOrders => _orders;

        public FormFnBOrderQueueDialog() : this(new DBBilling())
        {
        }

        public FormFnBOrderQueueDialog(DBBilling dbBilling)
        {
            ArgumentNullException.ThrowIfNull(dbBilling);
            _dbBilling = dbBilling;

            InitializeLayout();
            UiThemeHelper.StyleSecondaryForm(this);
            UiThemeHelper.StylePrimaryButton(_btnServed);
            UiThemeHelper.StyleDangerButton(_btnCancelOrder);
            UiThemeHelper.StyleSecondaryButton(_btnRefresh);
            UiThemeHelper.StyleSecondaryButton(_btnClose);
            Load += (_, _) =>
            {
                if (CurrentUserSession.IsLoggedIn && !CurrentUserSession.CanManageOperations)
                {
                    MessageBox.Show(
                        this,
                        "Only Administrators (Admin) or Cashiers (Staff) are authorized to manage F&B orders!",
                        "Access Denied",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
            ReloadOrders();
        }

        private void InitializeLayout()
        {
            Text = "F&B Counter Order Queue";
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(920, 560);
            MinimumSize = new Size(820, 480);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiThemeHelper.CanvasLight;
            Font = new Font("Segoe UI", 9F);

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = UiThemeHelper.HeaderDark
            };
            var lblTitle = new Label
            {
                Text = "F&B ORDER QUEUE (PENDING / SERVED / CANCELLED)",
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(16, 10)
            };
            var lblSub = new Label
            {
                Text = "Confirm delivery to stations or cancel pending orders to automatically restore stock and deduct session charges",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(17, 36)
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(14, 10, 14, 6)
            };
            _lblSummary.Name = "lblOrderQueueSummary";
            _lblSummary.AutoSize = true;
            _lblSummary.Location = new Point(14, 14);
            _lblSummary.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            _lblSummary.ForeColor = UiThemeHelper.TextPrimary;
            _lblSummary.Text = "Loading F&B orders...";

            _chkShowAll.Name = "chkShowAllActiveOrders";
            _chkShowAll.Text = "Show served / cancelled orders in active sessions";
            _chkShowAll.AutoSize = true;
            _chkShowAll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _chkShowAll.Location = new Point(550, 14);
            _chkShowAll.CheckedChanged += (_, _) => ReloadOrders();

            pnlTop.Controls.Add(_lblSummary);
            pnlTop.Controls.Add(_chkShowAll);

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = UiThemeHelper.SurfaceWhite,
                Padding = new Padding(14, 10, 14, 10)
            };

            _btnServed.Name = "btnMarkOrderServed";
            _btnServed.Text = "Mark as Served";
            _btnServed.Location = new Point(14, 10);
            _btnServed.Size = new Size(195, 36);
            _btnServed.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnServed.Click += (_, _) => ProcessSelectedOrder("Served");

            _btnCancelOrder.Name = "btnCancelOrderRefundStock";
            _btnCancelOrder.Text = "Cancel & Restock";
            _btnCancelOrder.Location = new Point(218, 10);
            _btnCancelOrder.Size = new Size(165, 36);
            _btnCancelOrder.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnCancelOrder.Click += (_, _) => ProcessSelectedOrder("Cancelled");

            _btnRefresh.Name = "btnRefreshOrderQueue";
            _btnRefresh.Text = "Refresh";
            _btnRefresh.Location = new Point(392, 10);
            _btnRefresh.Size = new Size(100, 36);
            _btnRefresh.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnRefresh.Click += (_, _) => ReloadOrders();

            _btnClose.Name = "btnCloseOrderQueue";
            _btnClose.Text = "Close";
            _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnClose.Location = new Point(806, 10);
            _btnClose.Size = new Size(100, 36);
            _btnClose.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnClose.DialogResult = DialogResult.Cancel;
            _btnClose.Click += (_, _) => Close();

            pnlBottom.Controls.AddRange(new Control[] { _btnServed, _btnCancelOrder, _btnRefresh, _btnClose });

            var pnlGrid = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 8, 14, 8)
            };
            _dgvOrders.Name = "dgvFnBOrderQueue";
            _dgvOrders.Dock = DockStyle.Fill;
            _dgvOrders.ReadOnly = true;
            _dgvOrders.AllowUserToAddRows = false;
            _dgvOrders.AllowUserToDeleteRows = false;
            _dgvOrders.MultiSelect = false;
            _dgvOrders.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvOrders.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _dgvOrders.SelectionChanged += (_, _) => UpdateActionButtonStates();
            pnlGrid.Controls.Add(_dgvOrders);

            Controls.Add(pnlGrid);
            Controls.Add(pnlTop);
            Controls.Add(pnlBottom);
            Controls.Add(pnlHeader);
            CancelButton = _btnClose;
        }

        public void ReloadOrders()
        {
            try
            {
                _orders = _dbBilling.GetPendingServiceOrders(includeAllActiveSessionOrders: _chkShowAll.Checked);
                _dgvOrders.DataSource = _orders.Select(o => new
                {
                    MaDon = o.SessionServiceId,
                    MayTram = o.StationName,
                    MaPhien = $"#{o.SessionId}",
                    TenMon = o.ServiceName,
                    SoLuong = o.Quantity,
                    ThanhTien = $"{o.TotalPrice:N0} VND",
                    ThoiGian = o.OrderedAt.ToString("HH:mm:ss dd/MM"),
                    GhiChu = o.Note ?? string.Empty,
                    TrangThai = SessionService.GetOrderStatusDisplay(o.OrderStatus)
                }).ToList();

                SetHeader("MaDon", "Order ID");
                SetHeader("MayTram", "Station");
                SetHeader("MaPhien", "Session");
                SetHeader("TenMon", "F&B Item");
                SetHeader("SoLuong", "Qty");
                SetHeader("ThanhTien", "Amount");
                SetHeader("ThoiGian", "Ordered At");
                SetHeader("GhiChu", "Note");
                SetHeader("TrangThai", "Status");

                foreach (DataGridViewRow row in _dgvOrders.Rows)
                {
                    string st = row.Cells["TrangThai"].Value?.ToString() ?? string.Empty;
                    if (st.Contains("Pending", StringComparison.OrdinalIgnoreCase)
                        || st.Contains("Chờ", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(255, 247, 237);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(154, 52, 18);
                    }
                    else if (st.Contains("Served", StringComparison.OrdinalIgnoreCase)
                        || st.Contains("Đã phục vụ", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(240, 253, 244);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(22, 101, 52);
                    }
                    else if (st.Contains("Cancelled", StringComparison.OrdinalIgnoreCase)
                        || st.Contains("Đã hủy", StringComparison.OrdinalIgnoreCase))
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 242, 242);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
                    }
                }

                int pendingCount = _orders.Count(o => string.Equals(o.OrderStatus, "Pending", StringComparison.OrdinalIgnoreCase));
                _lblSummary.Text = pendingCount > 0
                    ? $"{pendingCount} pending F&B order(s) (Showing: {_orders.Count})"
                    : $"No pending F&B orders (Showing: {_orders.Count})";

                UpdateActionButtonStates();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Unable to load F&B order queue: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetHeader(string colName, string text)
        {
            if (_dgvOrders.Columns[colName] is DataGridViewColumn col)
                col.HeaderText = text;
        }

        private PendingServiceOrderDetail? GetSelectedOrder()
        {
            if (_dgvOrders.CurrentRow == null || !_dgvOrders.Columns.Contains("MaDon"))
                return null;

            object? val = _dgvOrders.CurrentRow.Cells["MaDon"].Value;
            if (val == null) return null;
            int id = Convert.ToInt32(val);
            return _orders.FirstOrDefault(o => o.SessionServiceId == id);
        }

        private void UpdateActionButtonStates()
        {
            var selected = GetSelectedOrder();
            bool isPending = selected != null && string.Equals(selected.OrderStatus, "Pending", StringComparison.OrdinalIgnoreCase);
            _btnServed.Enabled = isPending;
            _btnCancelOrder.Enabled = isPending;
        }

        private void ProcessSelectedOrder(string targetStatus)
        {
            var selected = GetSelectedOrder();
            if (selected == null)
            {
                MessageBox.Show(this, "Please select a pending F&B order.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.Equals(targetStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                var confirm = MessageBox.Show(
                    this,
                    $"Confirm cancellation of order #{selected.SessionServiceId} ({selected.Quantity}x {selected.ServiceName} - {selected.StationName})?\n" +
                    $"This will automatically return {selected.Quantity} to stock and deduct {selected.TotalPrice:N0} VND from the session.",
                    "Confirm Cancel & Restock",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes)
                    return;
            }

            try
            {
                bool ok = _dbBilling.UpdateSessionServiceStatus(selected.SessionServiceId, targetStatus, out string msg);
                MessageBox.Show(
                    this,
                    msg,
                    ok ? "Order Updated" : "Unable to Update Order",
                    MessageBoxButtons.OK,
                    ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);

                if (ok)
                {
                    ReloadOrders();
                    OrderStatusUpdated?.Invoke();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Error updating F&B order status: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
