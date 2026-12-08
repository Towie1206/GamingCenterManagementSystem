using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public partial class FormOrderServiceDialog : Form
    {
        private readonly DBBilling _dbBilling;
        private readonly int _sessionId;
        private readonly string _stationName;
        private List<ServiceItem> _availableItems = new();
        private ServiceItem? _selectedItem = null;

        public ServiceItem? SelectedItem => _selectedItem;
        public int SelectedQuantity => (int)nudQuantity.Value;
        public decimal CalculatedTotal => (_selectedItem?.UnitPrice ?? 0m) * nudQuantity.Value;

        public FormOrderServiceDialog(DBBilling dbBilling, int sessionId, string stationName)
        {
            ArgumentNullException.ThrowIfNull(dbBilling);
            if (sessionId <= 0)
                throw new ArgumentOutOfRangeException(nameof(sessionId), "Invalid session ID (must be greater than 0).");
            _dbBilling = dbBilling;
            _sessionId = sessionId;
            _stationName = string.IsNullOrWhiteSpace(stationName) ? "Station" : stationName;

            InitializeComponent();
            UiThemeHelper.StyleSecondaryForm(this);
            pnlHeader.BackColor = UiThemeHelper.HeaderDark;
            pnlSummary.BackColor = UiThemeHelper.SurfaceWhite;
            SetupForm();
            LoadFoodItems();
        }

        public FormOrderServiceDialog(DBBilling dbBilling, GamingSession session, ComputerStation station)
            : this(dbBilling, session?.SessionId ?? throw new ArgumentNullException(nameof(session)), station?.StationName ?? "Station")
        {
        }

        private void SetupForm()
        {
            lblTitle.Text = $"ORDER F&B - {_stationName.ToUpperInvariant()}";
            lblSubtitle.Text = $"Session #{_sessionId} | Direct F&B ordering from Dashboard";

            cboFood.SelectedIndexChanged += CboFood_SelectedIndexChanged;
            nudQuantity.ValueChanged += (s, e) => UpdateCalculations();
            btnConfirm.Click += BtnConfirm_Click;
            btnPreviewReceipt.Click += BtnPreviewReceipt_Click;
        }

        internal FormPosThermalReceiptDialog? CreateSessionReceiptPreview()
        {
            var items = _dbBilling.GetSessionServices(_sessionId).Select(order => new ReceiptItem
            {
                ItemName = order.ServiceName,
                Quantity = order.Quantity,
                UnitPrice = order.UnitPrice
            }).ToList();
            if (items.Count == 0) return null;

            return new FormPosThermalReceiptDialog(
                $"FB-{_sessionId}", _stationName, CurrentUserSession.Username, items);
        }

        private void BtnPreviewReceipt_Click(object? sender, EventArgs e)
        {
            try
            {
                using var receipt = CreateSessionReceiptPreview();
                if (receipt == null)
                {
                    MessageBox.Show(this, "No confirmed items in this session yet.", "POS Receipt",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                receipt.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Unable to open session receipt. {ex.Message}", "POS Receipt",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void LoadFoodItems()
        {
            try
            {
                var all = _dbBilling.GetAllServiceItems(activeOnly: true);
                _availableItems = all.Where(x => x.StockQuantity > 0).ToList();

                cboFood.Items.Clear();
                if (_availableItems.Count == 0)
                {
                    cboFood.Items.Add("No items currently in stock!");
                    cboFood.SelectedIndex = 0;
                    cboFood.Enabled = false;
                    nudQuantity.Enabled = false;
                    txtNote.Enabled = false;
                    btnConfirm.Enabled = false;
                    return;
                }

                cboFood.Enabled = true;
                nudQuantity.Enabled = true;
                txtNote.Enabled = true;
                btnConfirm.Enabled = true;

                foreach (var item in _availableItems)
                {
                    cboFood.Items.Add($"{item.ServiceName} ({item.Category}) - {item.UnitPrice:N0} VND [Stock: {item.StockQuantity}]");
                }

                cboFood.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load service menu: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CboFood_SelectedIndexChanged(object? sender, EventArgs e)
        {
            int idx = cboFood.SelectedIndex;
            if (idx >= 0 && idx < _availableItems.Count)
            {
                _selectedItem = _availableItems[idx];
                nudQuantity.Maximum = Math.Max(1, _selectedItem.StockQuantity);
                nudQuantity.Value = 1;
                lblItemCategory.Text = $"Category: {_selectedItem.Category} | Stock: {_selectedItem.StockQuantity}";
                lblUnitPrice.Text = $"Unit Price: {_selectedItem.UnitPrice:N0} VND";
                UpdateCalculations();
            }
            else
            {
                _selectedItem = null;
                lblItemCategory.Text = "Category: -- | Stock: --";
                lblUnitPrice.Text = "Unit Price: 0 VND";
                lblTotalAmount.Text = "0 VND";
            }
        }

        private void UpdateCalculations()
        {
            if (_selectedItem != null)
            {
                decimal total = _selectedItem.UnitPrice * nudQuantity.Value;
                lblTotalAmount.Text = $"{total:N0} VND";
            }
            else
            {
                lblTotalAmount.Text = "0 VND";
            }
        }

        private void BtnConfirm_Click(object? sender, EventArgs e)
        {
            if (_selectedItem == null)
            {
                MessageBox.Show("Please select an F&B item to order!", "No Item Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int qty = (int)nudQuantity.Value;
            if (qty <= 0)
            {
                MessageBox.Show("Order quantity must be greater than 0!", "Invalid Quantity", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (qty > _selectedItem.StockQuantity)
            {
                MessageBox.Show($"Only {_selectedItem.StockQuantity} left in stock for '{_selectedItem.ServiceName}'!", "Insufficient Stock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string? note = string.IsNullOrWhiteSpace(txtNote.Text) ? null : txtNote.Text.Trim();

            try
            {
                bool success = _dbBilling.OrderServiceForSession(_sessionId, _selectedItem.ServiceId, qty, note);
                if (success)
                {
                    decimal total = _selectedItem.UnitPrice * qty;
                    MessageBox.Show(
                        $"Successfully ordered {qty}x {_selectedItem.ServiceName} for {_stationName}!\n" +
                        $"Service Total: {total:N0} VND\n" +
                        (string.IsNullOrEmpty(note) ? string.Empty : $"Note: {note}\n") +
                        "Session billing has been updated live.",
                        "Order Confirmed",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);

                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show("Unable to add item to this session.", "Order Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to place order: {ex.Message}", "Order Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
