using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GamingCenterManagementSystem.Models
{
    public sealed class ReceiptItem
    {
        public string ItemName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Subtotal => Quantity * UnitPrice;
    }

    public static class ThermalReceiptFormatter
    {
        private const int Width = 40;
        private static readonly CultureInfo ReceiptCulture = CultureInfo.InvariantCulture;

        private static string Money(decimal amount) => amount.ToString("#,0.############################", ReceiptCulture);

        public static string FormatReceipt(string? cyberName, string? invoiceNumber, string? stationOrCustomer,
            string? cashierName, List<ReceiptItem> items, decimal vatPercent = 8m)
        {
            ArgumentNullException.ThrowIfNull(items);
            if (vatPercent < 0 || vatPercent > 100)
                throw new ArgumentOutOfRangeException(nameof(vatPercent));

            string safeCyberName = string.IsNullOrWhiteSpace(cyberName) ? "CYBER GAME" : cyberName.Trim();
            string safeInvoiceNumber = invoiceNumber ?? string.Empty;
            string safeStationOrCustomer = stationOrCustomer ?? string.Empty;
            string safeCashierName = cashierName ?? string.Empty;

            var receipt = new StringBuilder();
            string rule = new string('-', Width);
            string border = new string('=', Width);
            receipt.AppendLine(border);
            WriteLine(receipt, safeCyberName.ToUpperInvariant());
            receipt.AppendLine("PROFESSIONAL GAMING CENTER SERVICES");
            receipt.AppendLine(border);
            WriteLine(receipt, $"Invoice No: {safeInvoiceNumber}");
            WriteLine(receipt, $"Date: {DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss", ReceiptCulture)}");
            WriteLine(receipt, $"Customer: {safeStationOrCustomer}");
            WriteLine(receipt, $"Cashier: {safeCashierName}");
            receipt.AppendLine(rule);
            receipt.AppendLine("Item             Qty     Price    Amount");

            decimal subtotal = 0m;
            foreach (var item in items)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(items), "Receipt item cannot be null.");
                if (item.Quantity <= 0 || item.UnitPrice < 0)
                    throw new ArgumentException("Quantity must be positive and unit price cannot be negative.", nameof(items));

                string itemName = item.ItemName ?? string.Empty;
                decimal lineTotal = item.Subtotal;
                string amounts = string.Format(ReceiptCulture, "{0,3} {1,9} {2,9}", item.Quantity, Money(item.UnitPrice), Money(lineTotal));
                if (itemName.Length + 1 + amounts.Length <= Width)
                    receipt.AppendLine(itemName.PadRight(Width - amounts.Length) + amounts);
                else
                {
                    WriteLine(receipt, itemName);
                    WriteLine(receipt, amounts.Length < Width ? amounts.PadLeft(Width) : amounts);
                }
                subtotal += lineTotal;
            }

            decimal vat = Math.Round(subtotal * (vatPercent / 100m), 0, MidpointRounding.AwayFromZero);
            receipt.AppendLine(rule);
            WriteLine(receipt, "Subtotal: " + Money(subtotal) + " VND");
            WriteLine(receipt, "VAT (" + vatPercent.ToString("G29", ReceiptCulture) + "%): " + Money(vat) + " VND");
            WriteLine(receipt, "GRAND TOTAL: " + Money(subtotal + vat) + " VND");
            receipt.AppendLine(border);
            receipt.AppendLine("THANK YOU - SEE YOU AGAIN!");
            receipt.AppendLine("Wi-Fi Password: cybergamevip2026");
            return receipt.ToString();
        }

        /// <summary>
        /// Formats a full 80mm POS thermal receipt for a completed gaming session:
        /// playtime cost, itemized F&amp;B services, VAT, wallet deduction, and cash due.
        /// </summary>
        public static string FormatSessionReceipt(
            DAL.SessionCloseResult result,
            IEnumerable<DAL.SessionServiceDetail>? sessionServices,
            string? cashierName,
            CenterProfile? profile = null,
            decimal? vatPercentOverride = null)
        {
            ArgumentNullException.ThrowIfNull(result);

            var p = profile ?? CenterProfileService.Current;
            decimal vatPercent = vatPercentOverride ?? (result.VatPercent >= 0m ? result.VatPercent : p.DefaultVatPercent);
            if (vatPercent < 0m || vatPercent > 100m)
                throw new ArgumentOutOfRangeException(nameof(vatPercentOverride));

            string invoiceNo = result.SessionId > 0
                ? $"INV-{result.SessionId:D6}"
                : $"INV-{result.EndTime:yyyyMMddHHmmss}";
            string customerLabel = result.UserId.HasValue
                ? (string.IsNullOrWhiteSpace(result.Username) ? $"Member #{result.UserId.Value}" : result.Username)
                : "Walk-in Guest";
            string safeCashier = string.IsNullOrWhiteSpace(cashierName) ? "Cashier" : cashierName.Trim();

            var receipt = new StringBuilder();
            string rule = new string('-', Width);
            string border = new string('=', Width);

            receipt.AppendLine(border);
            WriteLine(receipt, p.ReceiptHeader.ToUpperInvariant());
            if (!string.IsNullOrWhiteSpace(p.Address))
                WriteLine(receipt, p.DisplayAddress);
            if (!string.IsNullOrWhiteSpace(p.Hotline))
                WriteLine(receipt, $"Hotline: {p.Hotline}");
            receipt.AppendLine(border);
            WriteLine(receipt, "SESSION CHECKOUT RECEIPT");
            WriteLine(receipt, $"Invoice No: {invoiceNo}");
            WriteLine(receipt, $"Date: {result.EndTime.ToString("dd/MM/yyyy HH:mm:ss", ReceiptCulture)}");
            WriteLine(receipt, $"Station: {result.StationName}");
            WriteLine(receipt, $"Customer: {customerLabel}");
            WriteLine(receipt, $"Cashier: {safeCashier}");
            WriteLine(receipt, $"Session: {result.StartTime:HH:mm} - {result.EndTime:HH:mm}");
            WriteLine(receipt, $"Tariff: {(string.IsNullOrWhiteSpace(result.TariffDisplayName) ? result.TariffType : result.TariffDisplayName)}");
            receipt.AppendLine(rule);
            receipt.AppendLine("Item             Qty     Price    Amount");

            // 1. Play time line
            AppendItemLine(receipt, $"Playtime {result.StationName}", 1, result.PlayCost, result.PlayCost);

            // 2. Itemized F&B lines (non-cancelled)
            var activeServices = new List<DAL.SessionServiceDetail>();
            if (sessionServices != null)
            {
                foreach (var svc in sessionServices)
                {
                    if (svc != null && !string.Equals(svc.OrderStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                        activeServices.Add(svc);
                }
            }

            if (activeServices.Count > 0)
            {
                foreach (var svc in activeServices)
                {
                    AppendItemLine(receipt, svc.ServiceName, svc.Quantity, svc.UnitPrice, svc.TotalPrice);
                }
            }
            else if (result.ServiceCost > 0m)
            {
                AppendItemLine(receipt, "F&B Services", 1, result.ServiceCost, result.ServiceCost);
            }

            decimal total = result.TotalCost;
            decimal vatAmount = vatPercent > 0m
                ? Math.Round(total * vatPercent / (100m + vatPercent), 0, MidpointRounding.AwayFromZero)
                : 0m;
            decimal preTax = total - vatAmount;

            receipt.AppendLine(rule);
            WriteLine(receipt, "Playtime Cost: " + Money(result.PlayCost) + " VND");
            WriteLine(receipt, "F&B Services: " + Money(result.ServiceCost) + " VND");
            WriteLine(receipt, "Subtotal (Pre-VAT): " + Money(preTax) + " VND");
            WriteLine(receipt, $"VAT ({vatPercent.ToString("G29", ReceiptCulture)}% incl.): {Money(vatAmount)} VND");
            WriteLine(receipt, "GRAND TOTAL: " + Money(total) + " VND");
            receipt.AppendLine(rule);
            WriteLine(receipt, "Wallet Deducted: " + Money(result.WalletDeducted) + " VND");
            WriteLine(receipt, "Cash Due: " + Money(result.CashDue) + " VND");
            if (result.UserId.HasValue && result.RemainingBalance.HasValue)
            {
                WriteLine(receipt, "Remaining Balance: " + Money(result.RemainingBalance.Value) + " VND");
            }
            receipt.AppendLine(border);
            receipt.AppendLine("THANK YOU - SEE YOU AGAIN!");
            return receipt.ToString();
        }

        private static void AppendItemLine(StringBuilder receipt, string name, int qty, decimal unitPrice, decimal lineTotal)
        {
            string itemName = string.IsNullOrWhiteSpace(name) ? "Service" : name.Trim();
            string amounts = string.Format(ReceiptCulture, "{0,3} {1,9} {2,9}", qty, Money(unitPrice), Money(lineTotal));
            if (itemName.Length + 1 + amounts.Length <= Width)
                receipt.AppendLine(itemName.PadRight(Width - amounts.Length) + amounts);
            else
            {
                WriteLine(receipt, itemName);
                WriteLine(receipt, amounts.Length < Width ? amounts.PadLeft(Width) : amounts);
            }
        }

        private static void WriteLine(StringBuilder receipt, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                receipt.AppendLine();
                return;
            }

            for (int start = 0; start < text.Length; start += Width)
                receipt.AppendLine(text.Substring(start, Math.Min(Width, text.Length - start)));
        }
    }
}
