using System;

namespace GamingCenterManagementSystem.Models
{
    /// <summary>
    /// Bản ghi chốt ca & bàn giao ca thu ngân lưu trữ trong SQL Server (dbo.ShiftHandoverLog).
    /// </summary>
    public sealed class ShiftHandoverRecord
    {
        public int HandoverId { get; set; }
        public DateTime HandoverTime { get; set; } = DateTime.Now;
        public string ShiftName { get; set; } = string.Empty;
        public int? CashierUserId { get; set; }
        public string CashierName { get; set; } = string.Empty;
        public string? ReceiverName { get; set; }

        public int CompletedSessionCount { get; set; }
        public int ActiveSessionCount { get; set; }

        public decimal PlayRevenue { get; set; }
        public decimal ServiceRevenue { get; set; }
        public decimal TotalSessionRevenue => PlayRevenue + ServiceRevenue;

        public decimal WalletTopUpCashReceived { get; set; }
        public decimal WalletTopUpCashDrawer { get; set; }
        public decimal WalletTopUpTransfer { get; set; }
        public decimal WalletTopUpPromoBonus { get; set; }
        public decimal WalkInCashRevenue { get; set; }

        public decimal ExpectedCash { get; set; }
        public decimal ActualCash { get; set; }
        public decimal Variance { get; set; }
        public string StatusLabel { get; set; } = "Khớp két";
        public string? Notes { get; set; }
    }
}
