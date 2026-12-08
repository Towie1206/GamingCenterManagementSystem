using System;

namespace GamingCenterManagementSystem.Models
{
    public class SessionService
    {
        private int _quantity = 1;
        private decimal _unitPrice;

        public int SessionServiceId { get; set; }
        public int SessionId { get; set; }
        public int ServiceId { get; set; }

        public int Quantity
        {
            get => _quantity;
            set
            {
                if (value <= 0)
                    throw new ArgumentException("Số lượng dịch vụ phải lớn hơn 0.", nameof(value));
                _quantity = value;
            }
        }

        public decimal UnitPrice
        {
            get => _unitPrice;
            set
            {
                if (value < 0)
                    throw new ArgumentException("Đơn giá dịch vụ không được âm.", nameof(value));
                _unitPrice = value;
            }
        }

        public decimal TotalPrice { get; set; }
        public DateTime OrderedAt { get; set; } = DateTime.Now;
        public string? Note { get; set; }
        public string OrderStatus { get; set; } = "Pending"; // Pending, Served, Cancelled

        public decimal CalculateLineTotal() => Quantity * UnitPrice;

        public static string NormalizeOrderStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return "Pending";

            string trimmed = status.Trim();
            if (trimmed.Equals("Pending", StringComparison.OrdinalIgnoreCase)) return "Pending";
            if (trimmed.Equals("Served", StringComparison.OrdinalIgnoreCase)) return "Served";
            if (trimmed.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)) return "Cancelled";

            throw new ArgumentException("Trạng thái đơn F&B không hợp lệ (Pending, Served, Cancelled).", nameof(status));
        }

        public static string GetOrderStatusDisplay(string? status) => (status ?? "Pending").Trim().ToLowerInvariant() switch
        {
            "served" => "Đã phục vụ",
            "cancelled" => "Đã hủy (Hoàn kho)",
            _ => "Chờ phục vụ"
        };
    }
}
