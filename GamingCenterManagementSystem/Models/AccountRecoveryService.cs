using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace GamingCenterManagementSystem.Models
{
    public class RecoveryToken
    {
        public int UserId { get; set; }
        public string OtpCode { get; set; } = string.Empty;
        public DateTime ExpireAt { get; set; }
        public int FailedAttempts { get; set; }
        public bool IsUsed { get; set; }
    }

    /// <summary>
    /// Generates and validates 6-digit OTP codes for member account recovery and password resets.
    /// </summary>
    public class AccountRecoveryService
    {
        private readonly ConcurrentDictionary<int, RecoveryToken> _tokens = new();

        /// <summary>
        /// Generates a new OTP valid for 5 minutes by default.
        /// </summary>
        public string GenerateOtp(int userId, int validityMinutes = 5)
        {
            if (userId <= 0)
                throw new ArgumentOutOfRangeException(nameof(userId), "Invalid user ID.");
            if (validityMinutes <= 0)
                throw new ArgumentOutOfRangeException(nameof(validityMinutes), "Validity duration must be greater than 0 minutes.");

            string code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
            var token = new RecoveryToken
            {
                UserId = userId,
                OtpCode = code,
                ExpireAt = DateTime.Now.AddMinutes(validityMinutes),
                FailedAttempts = 0,
                IsUsed = false
            };
            _tokens[userId] = token;
            return code;
        }

        /// <summary>
        /// Validates an OTP code. Rejects expired codes or more than 3 failed attempts.
        /// </summary>
        public bool ValidateOtp(int userId, string? inputOtp, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (userId <= 0)
            {
                errorMessage = "Invalid user ID.";
                return false;
            }

            if (!_tokens.TryGetValue(userId, out var token))
            {
                errorMessage = "No OTP verification request found.";
                return false;
            }

            lock (token)
            {
                if (token.IsUsed)
                {
                    errorMessage = "This OTP code has already been used.";
                    return false;
                }

                if (DateTime.Now > token.ExpireAt)
                {
                    errorMessage = "OTP code has expired (exceeded 5-minute limit).";
                    return false;
                }

                if (token.FailedAttempts >= 3)
                {
                    errorMessage = "Too many invalid OTP attempts (3). Please contact the front desk.";
                    return false;
                }

                string cleanInput = inputOtp?.Trim() ?? string.Empty;
                if (!string.Equals(token.OtpCode, cleanInput, StringComparison.Ordinal))
                {
                    token.FailedAttempts++;
                    int remaining = 3 - token.FailedAttempts;
                    errorMessage = remaining > 0
                        ? $"Incorrect OTP code. {remaining} attempt(s) remaining."
                        : "Too many invalid OTP attempts (3). Please contact the front desk.";
                    return false;
                }

                token.IsUsed = true;
                return true;
            }
        }
    }
}
