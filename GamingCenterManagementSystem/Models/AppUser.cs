using System;

namespace GamingCenterManagementSystem.Models
{
    public class AppUser
    {
        private decimal _balance;
        private int _loyaltyPoints;

        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Role { get; set; } = "Member"; // Admin, Staff, Member

        public decimal Balance
        {
            get => _balance;
            set
            {
                if (value < 0)
                    throw new ArgumentException("Wallet balance cannot be negative.", nameof(value));
                _balance = value;
            }
        }

        public string MemberTier { get; set; } = "Standard"; // Standard, Silver, Gold
        public string? PhoneNumber { get; set; } // Mobile phone number (10 digits)
        public string? CitizenId { get; set; } // Citizen ID (12-digit CCCD or 9-digit legacy ID per Decree 72/2013/ND-CP & 27/2018/ND-CP)

        public int LoyaltyPoints
        {
            get => _loyaltyPoints;
            set
            {
                if (value < 0)
                    throw new ArgumentException("Member loyalty points cannot be negative.", nameof(value));
                _loyaltyPoints = value;
            }
        }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public bool IsActive { get; set; } = true;

        // Encapsulation helpers
        public bool HasSufficientBalance(decimal amount) => amount >= 0 && Balance >= amount;

        public static string ResolveUpgradedTier(string? currentTier, decimal balance)
        {
            if (balance >= 500000m)
                return "Gold";

            if (balance >= 200000m && !string.Equals(currentTier, "Gold", StringComparison.OrdinalIgnoreCase))
                return "Silver";

            return string.IsNullOrWhiteSpace(currentTier) ? "Standard" : currentTier;
        }
    }
}
