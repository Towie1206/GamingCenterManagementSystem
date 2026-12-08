using System;

namespace GamingCenterManagementSystem.OOP
{
    // ABSTRACT CLASS - Core abstraction and inheritance base for tariff strategies
    public abstract class TariffCalculatorBase
    {
        public abstract string TariffName { get; }

        // Abstract method: Derived classes must override cost calculation (Polymorphism)
        public abstract decimal CalculateCost(DateTime startTime, DateTime endTime, decimal basePricePerHour);

        // Shared virtual duration helper
        public virtual double CalculateTotalHours(DateTime startTime, DateTime endTime)
        {
            TimeSpan duration = endTime - startTime;
            // Minimum billable duration: 0.1 hours (6 minutes)
            return Math.Max(0.1, duration.TotalHours);
        }
    }
}
