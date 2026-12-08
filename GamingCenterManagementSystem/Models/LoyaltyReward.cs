using System;

namespace GamingCenterManagementSystem.Models
{
    /// <summary>
    /// Quản lý cơ chế tích điểm đổi quà và quy đổi điểm thưởng thành tiền vào ví cho hội viên.
    /// Hỗ trợ đầy đủ cả hạng thẻ chuẩn (Standard / Silver / Gold) lẫn vai trò kế thừa (Member / VIP / Tournament).
    /// </summary>
    public class LoyaltyReward
    {
        public const decimal BasePointsRate = 1000m; // 1,000 VNĐ nạp = 1 Điểm gốc
        public const int MinimumRedeemPoints = 50;   // Tối thiểu 50 điểm mới được quy đổi
        public const decimal DefaultPointToCashRate = 100m; // 1 điểm = 100 VNĐ
        public const string RedemptionPaymentMethod = "Đổi điểm thưởng";

        /// <summary>
        /// Hệ số nhân điểm theo hạng thẻ hội viên (Standard x1.0, Silver x1.5, Gold x2.0;
        /// tương thích ngược với nhãn VIP x1.5, Tournament x2.0).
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
        /// Tính số điểm tích lũy được dựa trên số tiền nạp và hạng thẻ / cấp bậc thành viên.
        /// </summary>
        public static int CalculatePoints(decimal topUpAmount, string? tierOrRole)
        {
            if (topUpAmount <= 0) return 0;
            int basePoints = (int)(topUpAmount / BasePointsRate);
            double multiplier = GetTierMultiplier(tierOrRole);

            return (int)Math.Round(basePoints * multiplier, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Quy đổi điểm thưởng ra tiền cộng vào ví tài khoản (mặc định 1 điểm = 100 VNĐ, tối thiểu 50 điểm).
        /// </summary>
        public static decimal RedeemPointsToCash(int points, decimal pointToCashRate = DefaultPointToCashRate)
        {
            if (pointToCashRate <= 0m)
                throw new ArgumentOutOfRangeException(nameof(pointToCashRate), "Tỷ lệ quy đổi điểm phải lớn hơn 0.");

            if (points < MinimumRedeemPoints) return 0m;
            return points * pointToCashRate;
        }
    }
}
