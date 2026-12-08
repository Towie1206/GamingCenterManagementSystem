using System;
using System.Globalization;

namespace GamingCenterManagementSystem
{
    /// <summary>
    /// Promotional bonus calculation result for a wallet top-up.
    /// CashAmount     = actual amount paid by the member.
    /// BonusAmount    = promotional bonus credited by the center.
    /// TotalCredited  = total amount credited to the member wallet.
    /// </summary>
    public readonly record struct DepositPromotionResult(
        decimal CashAmount,
        decimal BonusPercent,
        decimal BonusAmount,
        decimal TotalCredited)
    {
        public bool HasBonus => BonusAmount > 0;
    }

    /// <summary>
    /// Wallet top-up promotional bonus tiers:
    ///   &lt; 500,000 VND              : 0%
    ///   500,000 - 999,999 VND      : +20%
    ///   1,000,000 - 1,999,999 VND  : +50%
    ///   &gt;= 2,000,000 VND           : +100%
    /// </summary>
    public static class DepositPromotionEngine
    {
        public const decimal Tier20Minimum = 500_000m;
        public const decimal Tier50Minimum = 1_000_000m;
        public const decimal Tier100Minimum = 2_000_000m;

        /// <summary>Payment method label stored on wallet transactions for promotional bonuses.</summary>
        public const string BonusPaymentMethod = "Top-Up Promotion Bonus";

        // Sorted in ascending threshold order.
        private static readonly (decimal Minimum, decimal Percent)[] Tiers =
        {
            (Tier20Minimum, 20m),
            (Tier50Minimum, 50m),
            (Tier100Minimum, 100m)
        };

        /// <summary>Returns the bonus percentage for the given deposit amount (0 if below the first tier).</summary>
        public static decimal GetBonusPercent(decimal cashAmount)
        {
            if (cashAmount <= 0)
                return 0m;

            for (int i = Tiers.Length - 1; i >= 0; i--)
            {
                if (cashAmount >= Tiers[i].Minimum)
                    return Tiers[i].Percent;
            }

            return 0m;
        }

        /// <summary>Calculates bonus amount and total credited amount for a wallet top-up.</summary>
        public static DepositPromotionResult Calculate(decimal cashAmount)
        {
            if (cashAmount <= 0)
                return new DepositPromotionResult(0m, 0m, 0m, 0m);

            decimal percent = GetBonusPercent(cashAmount);
            decimal bonus = decimal.Round(cashAmount * percent / 100m, 2, MidpointRounding.AwayFromZero);
            return new DepositPromotionResult(cashAmount, percent, bonus, cashAmount + bonus);
        }

        /// <summary>
        /// Preview label displayed in the top-up UI:
        /// "Bonus: +X VND (Y%) | Total: Z VND".
        /// </summary>
        public static string BuildPreviewText(decimal cashAmount, IFormatProvider? provider = null)
        {
            provider ??= CultureInfo.CurrentCulture;
            var result = Calculate(cashAmount);
            return $"Bonus: +{result.BonusAmount.ToString("N0", provider)} VND " +
                   $"({result.BonusPercent.ToString("0.##", provider)}%) | " +
                   $"Total: {result.TotalCredited.ToString("N0", provider)} VND";
        }

        /// <summary>
        /// Cashier hint showing how much more is needed to reach the next bonus tier.
        /// Returns an empty string for invalid amounts.
        /// </summary>
        public static string BuildNextTierHint(decimal cashAmount, IFormatProvider? provider = null)
        {
            if (cashAmount <= 0)
                return string.Empty;

            provider ??= CultureInfo.CurrentCulture;

            foreach (var (minimum, percent) in Tiers)
            {
                if (cashAmount < minimum)
                {
                    return $"Add {(minimum - cashAmount).ToString("N0", provider)} VND more " +
                           $"for {percent.ToString("0.##", provider)}% bonus";
                }
            }

            return $"Maximum bonus tier reached ({Tiers[^1].Percent.ToString("0.##", provider)}%)";
        }
    }
}