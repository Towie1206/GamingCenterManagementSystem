using System;

namespace GamingCenterManagementSystem.OOP
{
    public class TournamentTariff : TariffCalculatorBase
    {
        public const double DefaultDiscountRate = 0.5d;
        private readonly string _tariffName;

        public decimal DiscountRate { get; }

        public TournamentTariff() : this(DefaultDiscountRate, null)
        {
        }

        public TournamentTariff(double discountRate, string? customName = null)
        {
            if (!double.IsFinite(discountRate) || discountRate < 0d || discountRate > 1d)
                throw new ArgumentOutOfRangeException(nameof(discountRate), "Tỉ lệ chiết khấu phải nằm trong khoảng từ 0 đến 1.");

            DiscountRate = (decimal)discountRate;
            _tariffName = string.IsNullOrWhiteSpace(customName) ? "Gói Cước Ưu Đãi Giải Đấu" : customName.Trim();
        }

        public override string TariffName => _tariffName;

        public override decimal CalculateCost(DateTime startTime, DateTime endTime, decimal basePricePerHour)
        {
            double totalHours = CalculateTotalHours(startTime, endTime);
            decimal standardCost = (decimal)totalHours * basePricePerHour;
            return Math.Round(standardCost * (1m - DiscountRate), 0);
        }
    }
}
