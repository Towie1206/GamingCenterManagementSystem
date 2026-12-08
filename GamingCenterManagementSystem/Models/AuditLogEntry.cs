using System;

namespace GamingCenterManagementSystem.Models
{
    public static class AuditActionType
    {
        public const string LoginSuccess = "LoginSuccess";
        public const string LoginFailed = "LoginFailed";
        public const string WalletTopUp = "WalletTopUp";
        public const string WalletDeduct = "WalletDeduct";
        public const string LoyaltyRedeem = "LoyaltyRedeem";
        public const string SessionOpen = "SessionOpen";
        public const string SessionClose = "SessionClose";
        public const string PricingChanged = "PricingChanged";
        public const string SettingsChanged = "SettingsChanged";
        public const string AccountLockToggle = "AccountLockToggle";
        public const string PasswordReset = "PasswordReset";
        public const string ShiftHandover = "ShiftHandover";
        public const string DatabaseBackup = "DatabaseBackup";
        public const string DatabaseRestore = "DatabaseRestore";
        public const string OrderStatusChanged = "OrderStatusChanged";

        public static readonly string[] All =
        {
            LoginSuccess,
            LoginFailed,
            WalletTopUp,
            WalletDeduct,
            LoyaltyRedeem,
            SessionOpen,
            SessionClose,
            PricingChanged,
            SettingsChanged,
            AccountLockToggle,
            PasswordReset,
            ShiftHandover,
            DatabaseBackup,
            DatabaseRestore,
            OrderStatusChanged
        };

        public static string GetDisplayLabel(string? actionType) => actionType switch
        {
            LoginSuccess => "Login Success",
            LoginFailed => "Login Failed",
            WalletTopUp => "Wallet Top-Up",
            WalletDeduct => "Wallet Deduction / Adj.",
            LoyaltyRedeem => "Loyalty Redemption",
            SessionOpen => "Session Opened",
            SessionClose => "Session Checkout",
            PricingChanged => "Pricing / Tariff Update",
            SettingsChanged => "Center Settings Update",
            AccountLockToggle => "Account Lock / Unlock",
            PasswordReset => "Password Reset",
            ShiftHandover => "Shift Handover",
            DatabaseBackup => "Database Backup",
            DatabaseRestore => "Database Restore",
            OrderStatusChanged => "F&B Order Action",
            _ => string.IsNullOrWhiteSpace(actionType) ? "Other" : actionType
        };
    }

    public sealed class AuditLogEntry
    {
        public int AuditId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public int? ActorUserId { get; set; }
        public string ActorUsername { get; set; } = "system";
        public string ActorRole { get; set; } = "System";
        public string ActionType { get; set; } = string.Empty;
        public string? TargetEntity { get; set; }
        public string? TargetId { get; set; }
        public string Details { get; set; } = string.Empty;
        public string Severity { get; set; } = "Info"; // Info, Warning, Critical
    }
}
