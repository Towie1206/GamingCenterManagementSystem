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
        private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

        private static string Money(decimal amount) => amount.ToString("#,0.############################", Vietnamese);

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
            WriteLine(receipt, safeCyberName.ToUpper(Vietnamese));
            receipt.AppendLine("DỊCH VỤ PHÒNG GAME CHUYÊN NGHIỆP");
            receipt.AppendLine(border);
            WriteLine(receipt, $"Số HĐ: {safeInvoiceNumber}");
            WriteLine(receipt, $"Ngày: {DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss", Vietnamese)}");
            WriteLine(receipt, $"Khách: {safeStationOrCustomer}");
            WriteLine(receipt, $"Thu ngân: {safeCashierName}");
            receipt.AppendLine(rule);
            receipt.AppendLine("Tên món          SL    Đơn giá    T.Tiền");

            decimal subtotal = 0m;
            foreach (var item in items)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(items), "Mục thanh toán không được rỗng.");
                if (item.Quantity <= 0 || item.UnitPrice < 0)
                    throw new ArgumentException("Số lượng phải dương và đơn giá phải không âm.", nameof(items));

                string itemName = item.ItemName ?? string.Empty;
                decimal lineTotal = item.Subtotal;
                string amounts = string.Format(Vietnamese, "{0,3} {1,9} {2,9}", item.Quantity, Money(item.UnitPrice), Money(lineTotal));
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
            WriteLine(receipt, "Cộng tiền hàng: " + Money(subtotal) + " đ");
            WriteLine(receipt, "Thuế GTGT (" + vatPercent.ToString("G29", Vietnamese) + "%): " + Money(vat) + " đ");
            WriteLine(receipt, "TỔNG CỘNG: " + Money(subtotal + vat) + " đ");
            receipt.AppendLine(border);
            receipt.AppendLine("CẢM ƠN QUÝ KHÁCH - HẸN GẶP LẠI!");
            receipt.AppendLine("Wifi pass: cybergamevip2026");
            return receipt.ToString();
        }

        /// <summary>
        /// Định dạng hóa đơn nhiệt POS 80mm đầy đủ cho phiên chơi đã chốt:
        /// tiền giờ + chi tiết F&amp;B + thuế GTGT (VAT) + khấu trừ ví / thu tiền mặt.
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
                ? $"HD-{result.SessionId:D6}"
                : $"HD-{result.EndTime:yyyyMMddHHmmss}";
            string customerLabel = result.UserId.HasValue
                ? (string.IsNullOrWhiteSpace(result.Username) ? $"Hội viên #{result.UserId.Value}" : result.Username)
                : "Khách vãng lai";
            string safeCashier = string.IsNullOrWhiteSpace(cashierName) ? "Thu ngân" : cashierName.Trim();

            var receipt = new StringBuilder();
            string rule = new string('-', Width);
            string border = new string('=', Width);

            receipt.AppendLine(border);
            WriteLine(receipt, p.ReceiptHeader.ToUpper(Vietnamese));
            if (!string.IsNullOrWhiteSpace(p.Address))
                WriteLine(receipt, p.DisplayAddress);
            if (!string.IsNullOrWhiteSpace(p.Hotline))
                WriteLine(receipt, $"Hotline: {p.Hotline}");
            receipt.AppendLine(border);
            WriteLine(receipt, "HÓA ĐƠN THANH TOÁN PHIÊN CHƠI");
            WriteLine(receipt, $"Số HĐ: {invoiceNo}");
            WriteLine(receipt, $"Ngày: {result.EndTime.ToString("dd/MM/yyyy HH:mm:ss", Vietnamese)}");
            WriteLine(receipt, $"Máy: {result.StationName}");
            WriteLine(receipt, $"Khách: {customerLabel}");
            WriteLine(receipt, $"Thu ngân: {safeCashier}");
            WriteLine(receipt, $"Giờ chơi: {result.StartTime:HH:mm} - {result.EndTime:HH:mm}");
            WriteLine(receipt, $"Gói: {(string.IsNullOrWhiteSpace(result.TariffDisplayName) ? result.TariffType : result.TariffDisplayName)}");
            receipt.AppendLine(rule);
            receipt.AppendLine("Nội dung         SL    Đơn giá    T.Tiền");

            // 1. Play time line
            AppendItemLine(receipt, $"Tiền giờ {result.StationName}", 1, result.PlayCost, result.PlayCost);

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
                AppendItemLine(receipt, "Dịch vụ F&B", 1, result.ServiceCost, result.ServiceCost);
            }

            decimal total = result.TotalCost;
            decimal vatAmount = vatPercent > 0m
                ? Math.Round(total * vatPercent / (100m + vatPercent), 0, MidpointRounding.AwayFromZero)
                : 0m;
            decimal preTax = total - vatAmount;

            receipt.AppendLine(rule);
            WriteLine(receipt, "Tiền giờ chơi: " + Money(result.PlayCost) + " đ");
            WriteLine(receipt, "Tiền dịch vụ F&B: " + Money(result.ServiceCost) + " đ");
            WriteLine(receipt, "Tiền trước thuế: " + Money(preTax) + " đ");
            WriteLine(receipt, $"Thuế GTGT ({vatPercent.ToString("G29", Vietnamese)}% đã gồm): {Money(vatAmount)} đ");
            WriteLine(receipt, "TỔNG THANH TOÁN: " + Money(total) + " đ");
            receipt.AppendLine(rule);
            WriteLine(receipt, "Trừ ví hội viên: " + Money(result.WalletDeducted) + " đ");
            WriteLine(receipt, "Thu tiền mặt: " + Money(result.CashDue) + " đ");
            if (result.UserId.HasValue && result.RemainingBalance.HasValue)
            {
                WriteLine(receipt, "Số dư ví còn lại: " + Money(result.RemainingBalance.Value) + " đ");
            }
            receipt.AppendLine(border);
            receipt.AppendLine("CẢM ƠN QUÝ KHÁCH - HẸN GẶP LẠI!");
            return receipt.ToString();
        }

        private static void AppendItemLine(StringBuilder receipt, string name, int qty, decimal unitPrice, decimal lineTotal)
        {
            string itemName = string.IsNullOrWhiteSpace(name) ? "Dịch vụ" : name.Trim();
            string amounts = string.Format(Vietnamese, "{0,3} {1,9} {2,9}", qty, Money(unitPrice), Money(lineTotal));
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
