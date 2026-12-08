using System;

namespace GamingCenterManagementSystem.Models
{
    /// <summary>
    /// Bản ghi đăng ký tham gia giải đấu cộng đồng từ hội viên tại máy trạm hoặc quầy thu ngân.
    /// </summary>
    public class TournamentRegistration
    {
        public int RegistrationId { get; set; }
        public int TournamentId { get; set; }
        public int? UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string PlayerFullName { get; set; } = string.Empty;
        public string TeamName { get; set; } = string.Empty;
        public string ContactPhone { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public string Status { get; set; } = "Registered"; // Registered, Approved, Cancelled
        public DateTime RegisteredAt { get; set; } = DateTime.Now;
    }

    public sealed class TournamentPromotionBroadcast
    {
        public Tournament Tournament { get; init; } = new();
        public string CustomMessage { get; init; } = string.Empty;
        public DateTime BroadcastAt { get; init; } = DateTime.Now;
    }

    /// <summary>
    /// Kênh đồng bộ thời gian thực giữa Admin (FormTournament) và các Máy Trạm (FormClientDashboard)
    /// để phát quảng bá giải đấu cộng đồng và cập nhật danh sách đăng ký tức thì.
    /// </summary>
    public static class TournamentCommunityHub
    {
        private static readonly object _syncLock = new();
        private static TournamentPromotionBroadcast? _latestPromotion;

        public static event Action<TournamentPromotionBroadcast>? OnTournamentPromoted;
        public static event Action<int>? OnRegistrationChanged;

        public static TournamentPromotionBroadcast? LatestPromotion
        {
            get
            {
                lock (_syncLock)
                {
                    return _latestPromotion;
                }
            }
        }

        public static TournamentPromotionBroadcast BroadcastPromotion(Tournament tournament, string? customMessage = null)
        {
            ArgumentNullException.ThrowIfNull(tournament);

            var broadcast = new TournamentPromotionBroadcast
            {
                Tournament = tournament,
                CustomMessage = string.IsNullOrWhiteSpace(customMessage)
                    ? $"Community {tournament.GameTitle} tournament is now open for registration at your station!"
                    : customMessage.Trim(),
                BroadcastAt = DateTime.Now
            };

            lock (_syncLock)
            {
                _latestPromotion = broadcast;
            }

            OnTournamentPromoted?.Invoke(broadcast);
            return broadcast;
        }

        public static void NotifyRegistrationChanged(int tournamentId)
        {
            OnRegistrationChanged?.Invoke(tournamentId);
        }

        public static void ClearLatestPromotion()
        {
            lock (_syncLock)
            {
                _latestPromotion = null;
            }
        }
    }
}
