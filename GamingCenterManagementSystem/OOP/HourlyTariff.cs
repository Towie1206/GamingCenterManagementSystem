using System;

namespace GamingCenterManagementSystem.OOP
{
    public class HourlyTariff : TariffCalculatorBase
    {
        private readonly string _tariffName;
        public decimal DiscountRate { get; }

        public HourlyTariff() : this(0d, null)
        {
        }

        public HourlyTariff(double discountRate, string? customName = null)
        {
            if (!double.IsFinite(discountRate) || discountRate < 0d || discountRate > 1d)
                throw new ArgumentOutOfRangeException(nameof(discountRate), "Discount rate must be between 0 and 1.");

            DiscountRate = (decimal)discountRate;
            _tariffName = string.IsNullOrWhiteSpace(customName) ? "Standard Hourly Rate" : customName.Trim();
        }

        public override string TariffName => _tariffName;

        public override decimal CalculateCost(DateTime startTime, DateTime endTime, decimal basePricePerHour)
        {
            double totalHours = CalculateTotalHours(startTime, endTime);
            decimal rawCost = (decimal)totalHours * basePricePerHour;
            return Math.Round(rawCost * (1m - DiscountRate), 0);
        }
    }
}
