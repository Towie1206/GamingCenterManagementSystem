using System;

namespace GamingCenterManagementSystem.Models
{
    /// <summary>
    /// Manages loyalty point earning and point-to-wallet redemption for members.
    /// Supports both standard tiers (Standard / Silver / Gold) and legacy labels (Member / VIP / Tournament).
    /// </summary>
    public class LoyaltyReward
    {
        public const decimal BasePointsRate = 1000m; // 1,000 VND top-up = 1 base point
        public const int MinimumRedeemPoints = 50;   // Minimum 50 points required for redemption
        public const decimal DefaultPointToCashRate = 100m; // 1 point = 100 VND
        public const string RedemptionPaymentMethod = "Loyalty Points Redemption";

        /// <summary>
        /// Point earning multiplier by member tier (Standard x1.0, Silver x1.5, Gold x2.0;
        /// backward-compatible with VIP x1.5 and Tournament x2.0).
        /// </summary>
        public static double GetTierMultiplier(string? tierOrRole)
        {
            string normalized = tierOrRole?.Trim().ToUpperInvariant() ?? string.Empty;
            return normalized switch
            {
                "SILVER" or "VIP" => 1.5,
                "GOLD" or "TOURNAMENT" => 2.0,
                _ => 1.0
            };
        }

        /// <summary>
        /// Calculates loyalty points earned based on top-up amount and member tier.
        /// </summary>
        public static int CalculatePoints(decimal topUpAmount, string? tierOrRole)
        {
            if (topUpAmount <= 0) return 0;
            int basePoints = (int)(topUpAmount / BasePointsRate);
            double multiplier = GetTierMultiplier(tierOrRole);

            return (int)Math.Round(basePoints * multiplier, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Converts loyalty points to wallet cash credit (default 1 point = 100 VND, minimum 50 points).
        /// </summary>
        public static decimal RedeemPointsToCash(int points, decimal pointToCashRate = DefaultPointToCashRate)
        {
            if (pointToCashRate <= 0m)
                throw new ArgumentOutOfRangeException(nameof(pointToCashRate), "Points-to-cash conversion rate must be greater than 0.");

            if (points < MinimumRedeemPoints) return 0m;
            return points * pointToCashRate;
        }
    }
}
