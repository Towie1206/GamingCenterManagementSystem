using System;

namespace GamingCenterManagementSystem.Exceptions
{
    public class InsufficientBalanceException : Exception
    {
        public decimal CurrentBalance { get; }
        public decimal RequiredAmount { get; }

        public InsufficientBalanceException(string message) : base(message) { }

        public InsufficientBalanceException(decimal currentBalance, decimal requiredAmount)
            : base($"Insufficient wallet balance (Available: {currentBalance:N0} VND, Required: {requiredAmount:N0} VND).")
        {
            CurrentBalance = currentBalance;
            RequiredAmount = requiredAmount;
        }
    }
}
