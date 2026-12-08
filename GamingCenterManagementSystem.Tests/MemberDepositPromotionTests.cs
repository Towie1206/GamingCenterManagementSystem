using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using GamingCenterManagementSystem.DAL;
using GamingCenterManagementSystem.Models;
using Xunit;

namespace GamingCenterManagementSystem.Tests
{
    [Collection("GamingCenterSequential")]
    public class MemberDepositPromotionTests
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // ---------- Mốc phần trăm ----------

        [Theory]
        [InlineData(-1000, 0)]
        [InlineData(0, 0)]
        [InlineData(1, 0)]
        [InlineData(100_000, 0)]
        [InlineData(499_999, 0)]
        [InlineData(500_000, 20)]
        [InlineData(750_000, 20)]
        [InlineData(999_999, 20)]
        [InlineData(1_000_000, 50)]
        [InlineData(1_500_000, 50)]
        [InlineData(1_999_999, 50)]
        [InlineData(2_000_000, 100)]
        [InlineData(5_000_000, 100)]
        [InlineData(50_000_000, 100)]
        public void GetBonusPercent_ReturnsExpectedTier(int cashAmount, int expectedPercent)
        {
            Assert.Equal((decimal)expectedPercent, DepositPromotionEngine.GetBonusPercent(cashAmount));
        }

        // ---------- Tính tiền thưởng ----------

        [Theory]
        [InlineData(500_000, 20, 100_000, 600_000)]
        [InlineData(1_000_000, 50, 500_000, 1_500_000)]
        [InlineData(2_000_000, 100, 2_000_000, 4_000_000)]
        [InlineData(999_999, 20, 199_999.8, 1_199_998.8)]
        [InlineData(1_999_999, 50, 999_999.5, 2_999_998.5)]
        public void Calculate_AppliesBonusPerTier(double cash, int percent, double bonus, double total)
        {
            var result = DepositPromotionEngine.Calculate((decimal)cash);

            Assert.Equal((decimal)cash, result.CashAmount);
            Assert.Equal((decimal)percent, result.BonusPercent);
            Assert.Equal((decimal)bonus, result.BonusAmount);
            Assert.Equal((decimal)total, result.TotalCredited);
            Assert.True(result.HasBonus);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(50_000)]
        [InlineData(499_999)]
        public void Calculate_BelowFirstTier_GivesNoBonus(int cash)
        {
            var result = DepositPromotionEngine.Calculate(cash);

            Assert.Equal((decimal)cash, result.CashAmount);
            Assert.Equal(0m, result.BonusPercent);
            Assert.Equal(0m, result.BonusAmount);
            Assert.Equal((decimal)cash, result.TotalCredited);
            Assert.False(result.HasBonus);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-500_000)]
        public void Calculate_NonPositiveAmount_ReturnsAllZero(int cash)
        {
            var result = DepositPromotionEngine.Calculate(cash);

            Assert.Equal(0m, result.CashAmount);
            Assert.Equal(0m, result.BonusPercent);
            Assert.Equal(0m, result.BonusAmount);
            Assert.Equal(0m, result.TotalCredited);
            Assert.False(result.HasBonus);
        }

        [Fact]
        public void Calculate_TotalAlwaysEqualsCashPlusBonus()
        {
            foreach (decimal cash in new[] { 20_000m, 499_999m, 500_000m, 999_999m, 1_000_000m, 1_999_999m, 2_000_000m, 12_345_678m })
            {
                var result = DepositPromotionEngine.Calculate(cash);
                Assert.Equal(result.CashAmount + result.BonusAmount, result.TotalCredited);
            }
        }

        [Fact]
        public void Calculate_KeepsTwoDecimalPlaces()
        {
            var result = DepositPromotionEngine.Calculate(500_000.55m);

            Assert.Equal(20m, result.BonusPercent);
            Assert.Equal(100_000.11m, result.BonusAmount);
            Assert.Equal(600_000.66m, result.TotalCredited);
        }

        // ---------- Nhãn preview ----------

        [Fact]
        public void BuildPreviewText_WithBonus_UsesExpectedFormat()
        {
            string text = DepositPromotionEngine.BuildPreviewText(500_000m, Invariant);

            Assert.Equal("Bonus: +100,000 VND (20%) | Total: 600,000 VND", text);
        }

        [Fact]
        public void BuildPreviewText_TopTier_ShowsDoubleMoney()
        {
            string text = DepositPromotionEngine.BuildPreviewText(2_000_000m, Invariant);

            Assert.Equal("Bonus: +2,000,000 VND (100%) | Total: 4,000,000 VND", text);
        }

        [Fact]
        public void BuildPreviewText_WithoutBonus_ShowsZeroBonus()
        {
            string text = DepositPromotionEngine.BuildPreviewText(200_000m, Invariant);

            Assert.Equal("Bonus: +0 VND (0%) | Total: 200,000 VND", text);
        }

        // ---------- Gợi ý mốc kế tiếp ----------

        [Theory]
        [InlineData(300_000, "Add 200,000 VND more for 20% bonus")]
        [InlineData(600_000, "Add 400,000 VND more for 50% bonus")]
        [InlineData(1_500_000, "Add 500,000 VND more for 100% bonus")]
        [InlineData(2_000_000, "Maximum bonus tier reached (100%)")]
        [InlineData(10_000_000, "Maximum bonus tier reached (100%)")]
        public void BuildNextTierHint_ReturnsExpectedText(int cash, string expected)
        {
            Assert.Equal(expected, DepositPromotionEngine.BuildNextTierHint(cash, Invariant));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void BuildNextTierHint_InvalidAmount_ReturnsEmpty(int cash)
        {
            Assert.Equal(string.Empty, DepositPromotionEngine.BuildNextTierHint(cash, Invariant));
        }

        // ---------- Đợt 5: Biên lai nạp ví, QR cộng đồng, OTP & nút nạp nhanh ----------

        [Fact]
        public void FormDepositReceiptDialog_BuildReceiptText_SeparatesCashBonusAndUsesNeutralVenue()
        {
            string text = FormDepositReceiptDialog.BuildReceiptText(
                username: "gamer01",
                fullName: "Nguyễn Văn A",
                paymentMethod: "Cash at Counter",
                cashAmount: 1_000_000m,
                bonusAmount: 500_000m,
                bonusPercent: 50m,
                balanceAfter: 1_650_000m,
                cashierLabel: "#1",
                time: new DateTime(2026, 12, 5, 10, 30, 0));

            var profile = CenterProfileService.Current;
            Assert.Contains(profile.DisplayCenterName.ToUpperInvariant(), text);
            Assert.Contains(profile.DisplayBranchName.ToUpperInvariant(), text);
            Assert.DoesNotContain("165", text);
            Assert.Contains("1,000,000 VND", text);
            Assert.Contains("500,000 VND", text);
            Assert.Contains("1,500,000 VND", text);
            Assert.Contains("1,650,000 VND", text);
        }

        [Fact]
        public void FormCommunityQrDialog_UsesValidDemoUrlsWithoutPlaceholderOrRealAddress()
        {
            Assert.DoesNotContain("REPLACE_WITH", FormCommunityQrDialog.ZaloGroupUrl, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("165", FormCommunityQrDialog.ZaloGroupUrl, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("165", FormCommunityQrDialog.FanpageUrl, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("https://", FormCommunityQrDialog.ZaloGroupUrl, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("https://", FormCommunityQrDialog.FanpageUrl, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FormDepositReceiptDialog_And_FormMemberQuickButtons_InstantiateCleanlyOnSta()
        {
            Exception? threadEx = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var receipt = new FormDepositReceiptDialog(
                        "gamer01", "Nguyễn Văn A", "Bank Transfer / VietQR", 500_000m, 100_000m, 20m, 600_000m, "#1");
                    Assert.Contains("600,000 VND", receipt.ReceiptText);

                    using var formMember = new FormMember();
                    Assert.NotNull(formMember.Controls.Find("btnCong500k", true).FirstOrDefault());
                    Assert.NotNull(formMember.Controls.Find("btnCong1M", true).FirstOrDefault());
                    Assert.NotNull(formMember.Controls.Find("btnCong2M", true).FirstOrDefault());

                    bool prevShowDemo = FormAccountRecoveryDialog.ShowDemoOtp;
                    try
                    {
                        FormAccountRecoveryDialog.ShowDemoOtp = false;
                        using var recovery = new FormAccountRecoveryDialog();
                        Assert.False(FormAccountRecoveryDialog.ShowDemoOtp);
                    }
                    finally
                    {
                        FormAccountRecoveryDialog.ShowDemoOtp = prevShowDemo;
                    }
                }
                catch (Exception ex)
                {
                    threadEx = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "STA thread timed out");
            Assert.Null(threadEx);
        }

        [Fact]
        public void DBUser_IsPromoBonusTransaction_IdentifiesBonusPaymentMethodCaseInsensitively()
        {
            Assert.True(DBUser.IsPromoBonusTransaction("Top-Up Promotion Bonus"));
            Assert.True(DBUser.IsPromoBonusTransaction("  top-up promotion bonus  "));
            Assert.True(DBUser.IsPromoBonusTransaction("Khuyến mãi nạp ví"));
            Assert.False(DBUser.IsPromoBonusTransaction("Cash at Counter"));
            Assert.False(DBUser.IsPromoBonusTransaction(null));
        }
    }
}