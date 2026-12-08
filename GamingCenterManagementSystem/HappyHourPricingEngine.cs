using System;
using GamingCenterManagementSystem.Models;

namespace GamingCenterManagementSystem
{
    public enum StationTier
    {
        Standard,
        Master,
        Maximum
    }

    public class HappyHourQuote
    {
        public StationTier Tier { get; set; }
        public string ZoneDisplayName { get; set; } = string.Empty;
        public decimal StandardPricePerHour { get; set; }
        public decimal AppliedPricePerHour { get; set; }
        public bool IsHappyHourActive { get; set; }
        public TimeSpan RemainingHappyHour { get; set; }
        public string BadgeText { get; set; } = string.Empty;
        public decimal DiscountPercent { get; set; }
    }

    /// <summary>
    /// Bộ tính cước Happy Hours động theo cấu hình quán (CenterProfileService.Current: khung giờ & % giảm giá).
    /// </summary>
    public class HappyHourPricingEngine
    {
        public const decimal StandardBasePrice = 10000m;
        public const decimal MasterBasePrice = 13000m;
        public const decimal MaximumBasePrice = 15000m;

        public const decimal StandardHappyHourPrice = 6000m;
        public const decimal MasterHappyHourPrice = 8000m;
        public const decimal MaximumHappyHourPrice = 9000m;

        /// <summary>
        /// Kiểm tra thời điểm truyền vào có thuộc khung giờ Happy Hours cấu hình trong CenterProfile hay không.
        /// Mặc định (23:00 - 11:00): từ 11:01 trở đi đến 22:59 trả về giá gốc.
        /// </summary>
        public static bool IsHappyHour(DateTime timestamp) =>
            IsHappyHour(timestamp, CenterProfileService.Current);

        public static bool IsHappyHour(DateTime timestamp, CenterProfile? profile)
        {
            var effective = profile ?? CenterProfileService.Current;
            if (!effective.HappyHourEnabled || effective.HappyHourDiscountPercent <= 0m)
                return false;

            int startHour = Math.Clamp(effective.HappyHourStartHour, 0, 23);
            int endHour = Math.Clamp(effective.HappyHourEndHour, 0, 23);
            if (startHour == endHour)
                return false;

            var time = timestamp.TimeOfDay;
            var startWindow = new TimeSpan(startHour, 0, 0);
            var endWindowInclusiveMinute = new TimeSpan(endHour, 0, 59);

            if (startHour > endHour)
            {
                // Khung giờ qua đêm (ví dụ: 23:00 - 11:00 hoặc 22:00 - 08:00)
                return time >= startWindow || time <= endWindowInclusiveMinute;
            }

            // Khung giờ trong cùng ngày (ví dụ: 00:00 - 06:00 hoặc 08:00 - 12:00)
            return time >= startWindow && time <= endWindowInclusiveMinute;
        }

        /// <summary>
        /// Tính thời gian còn lại của khung giờ Happy Hours tại thời điểm kiểm tra theo cấu hình quán hiện tại.
        /// </summary>
        public static TimeSpan GetRemainingHappyHour(DateTime timestamp) =>
            GetRemainingHappyHour(timestamp, CenterProfileService.Current);

        public static TimeSpan GetRemainingHappyHour(DateTime timestamp, CenterProfile? profile)
        {
            var effective = profile ?? CenterProfileService.Current;
            if (!IsHappyHour(timestamp, effective))
            {
                return TimeSpan.Zero;
            }

            int startHour = Math.Clamp(effective.HappyHourStartHour, 0, 23);
            int endHour = Math.Clamp(effective.HappyHourEndHour, 0, 23);

            DateTime endWindow = startHour > endHour && timestamp.Hour >= startHour
                ? timestamp.Date.AddDays(1).AddHours(endHour)
                : timestamp.Date.AddHours(endHour);

            return endWindow > timestamp ? endWindow - timestamp : TimeSpan.Zero;
        }

        /// <summary>
        /// Xác định hạng dàn máy dựa theo tên khu vực hoặc đơn giá gốc.
        /// </summary>
        public static StationTier ResolveTier(string? zoneName, decimal basePrice = 0m)
        {
            string normalized = (zoneName ?? string.Empty).Trim();

            if (normalized.Contains("Maximum", StringComparison.OrdinalIgnoreCase) || basePrice >= 15000m)
                return StationTier.Maximum;

            if (normalized.Contains("Master", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("VIP", StringComparison.OrdinalIgnoreCase) ||
                (basePrice >= 12000m && basePrice < 15000m))
                return StationTier.Master;

            return StationTier.Standard;
        }

        /// <summary>
        /// Tính đơn giá áp dụng thực tế cho bất kỳ đơn giá gốc (BasePricePerHour) nào theo chính sách Happy Hours hiện tại.
        /// Làm tròn bội số 500đ khi giá >= 1,000đ (VD: 10K -40% = 6K, 13K -40% = 8K, 15K -40% = 9K, 25K -30% = 17.5K).
        /// </summary>
        public static decimal GetEffectiveHourlyRate(decimal basePricePerHour, DateTime timestamp, CenterProfile? profile = null)
        {
            if (basePricePerHour <= 0m)
                return 0m;

            var effective = profile ?? CenterProfileService.Current;
            if (!IsHappyHour(timestamp, effective))
                return basePricePerHour;

            decimal discountFactor = Math.Clamp(1m - (effective.HappyHourDiscountPercent / 100m), 0.1m, 1m);
            decimal rawDiscounted = basePricePerHour * discountFactor;

            return basePricePerHour >= 1000m
                ? Math.Round(rawDiscounted / 500m, 0, MidpointRounding.AwayFromZero) * 500m
                : Math.Round(rawDiscounted, 0, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Lấy đơn giá áp dụng theo hạng dàn máy chuẩn và thời điểm hiện tại.
        /// </summary>
        public static decimal GetHourlyRate(StationTier tier, DateTime timestamp) =>
            GetHourlyRate(tier, timestamp, CenterProfileService.Current);

        public static decimal GetHourlyRate(StationTier tier, DateTime timestamp, CenterProfile? profile)
        {
            decimal basePrice = tier switch
            {
                StationTier.Standard => StandardBasePrice,
                StationTier.Master => MasterBasePrice,
                StationTier.Maximum => MaximumBasePrice,
                _ => StandardBasePrice
            };

            return GetEffectiveHourlyRate(basePrice, timestamp, profile);
        }

        /// <summary>
        /// Tính toán chi tiết bảng giá và thông tin hiển thị badge Happy Hours cho khu vực máy trạm.
        /// </summary>
        public HappyHourQuote EvaluateZoneQuote(StationZone zone, DateTime? now = null, CenterProfile? profile = null)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));

            var effective = profile ?? CenterProfileService.Current;
            DateTime checkTime = now ?? DateTime.Now;
            StationTier tier = ResolveTier(zone.ZoneName, zone.BasePricePerHour);
            bool active = IsHappyHour(checkTime, effective);

            decimal standardPrice = zone.BasePricePerHour > 0m
                ? zone.BasePricePerHour
                : tier switch
                {
                    StationTier.Master => MasterBasePrice,
                    StationTier.Maximum => MaximumBasePrice,
                    _ => StandardBasePrice
                };

            decimal appliedPrice = GetEffectiveHourlyRate(standardPrice, checkTime, effective);
            TimeSpan remaining = GetRemainingHappyHour(checkTime, effective);

            string badge;
            if (!effective.HappyHourEnabled || effective.HappyHourDiscountPercent <= 0m)
            {
                badge = "Giờ tiêu chuẩn (Happy Hours đang tắt)";
            }
            else if (active)
            {
                badge = $"Happy Hours (-{effective.HappyHourDiscountPercent:0.##}%) | Còn lại: {(int)remaining.TotalHours:D2}h {remaining.Minutes:D2}p";
            }
            else
            {
                badge = $"Giờ tiêu chuẩn (Happy Hours: {effective.HappyHourStartHour:D2}:00 - {effective.HappyHourEndHour:D2}:00)";
            }

            return new HappyHourQuote
            {
                Tier = tier,
                ZoneDisplayName = zone.ZoneName,
                StandardPricePerHour = standardPrice,
                AppliedPricePerHour = appliedPrice,
                IsHappyHourActive = active,
                RemainingHappyHour = remaining,
                BadgeText = badge,
                DiscountPercent = active ? effective.HappyHourDiscountPercent : 0m
            };
        }
    }
}
