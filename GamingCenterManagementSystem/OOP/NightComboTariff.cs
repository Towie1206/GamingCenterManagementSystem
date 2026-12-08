using System;

namespace GamingCenterManagementSystem.OOP
{
    public class NightComboTariff : TariffCalculatorBase
    {
        public const decimal DefaultFixedPrice = 45000m;
        public const int DefaultStartHour = 22;
        public const int DefaultEndHour = 6;

        private readonly string _tariffName;

        public decimal FixedPrice { get; }
        public int StartHour { get; }
        public int EndHour { get; }

        public NightComboTariff() : this(DefaultFixedPrice, DefaultStartHour, DefaultEndHour, null)
        {
        }

        public NightComboTariff(decimal fixedPrice, int startHour = DefaultStartHour, int endHour = DefaultEndHour, string? customName = null)
        {
            if (fixedPrice < 0m)
                throw new ArgumentOutOfRangeException(nameof(fixedPrice), "Night combo fixed price cannot be negative.");
            if (startHour < 0 || startHour > 23 || endHour < 0 || endHour > 23)
                throw new ArgumentOutOfRangeException(nameof(startHour), "Night combo hour window must be between 0 and 23.");

            FixedPrice = fixedPrice;
            StartHour = startHour;
            EndHour = endHour;
            _tariffName = string.IsNullOrWhiteSpace(customName) ? "Night Combo Flat Rate" : customName.Trim();
        }

        public override string TariffName => _tariffName;

        public override decimal CalculateCost(DateTime startTime, DateTime endTime, decimal basePricePerHour)
        {
            DateTime morningLimit = new DateTime(endTime.Year, endTime.Month, endTime.Day, EndHour, 0, 0);

            if (endTime > morningLimit && endTime.Hour < StartHour)
            {
                double extraHours = (endTime - morningLimit).TotalHours;
                return FixedPrice + Math.Round((decimal)extraHours * basePricePerHour, 0);
            }
            return FixedPrice;
        }
    }
}
