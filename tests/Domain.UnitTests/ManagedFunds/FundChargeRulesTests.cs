using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund charges R7, R14, R18, R23 and R24 (docs/features/fund-charges.md), with the figures of its §1.1.</summary>
public class FundChargeRulesTests
{
    private const decimal Monday = 1_095_000.00m;
    private const decimal Tuesday = 1_100_000.00m;
    private const decimal Wednesday = 1_098_650.00m;

    /// <summary>The rows of March: 1,095,000.00 on every day but the second and the third.</summary>
    private static IEnumerable<decimal> FeesOfMarch() => Enumerable.Range(1, 31)
        .Select(day => FundChargeRules.ManagementFee(day switch { 2 => Tuesday, 3 => Wednesday, _ => Monday }, 1.00m));

    [TestCase(1_095_000.00, 30.00000000)]
    [TestCase(1_100_000.00, 30.13698630)]
    [TestCase(1_098_650.00, 30.10000000)]
    [TestCase(1_094_069.76, 29.97451397)]
    public void TheFeeOfADay_IsTheRateOfTheAssets_DividedBy365_ToEightDecimals(decimal assets, decimal fee) =>
        FundChargeRules.ManagementFee(assets, 1.00m).ShouldBe(fee);

    [Test]
    public void TheFeeOfTheRoadmap_IsTheOneOfItsWorkedExample() =>
        FundChargeRules.ManagementFee(1_008_000m, 1m).ShouldBe(27.61643836m);

    [TestCase(1_000_000, 0)]
    [TestCase(0, 1)]
    public void ARateOf0_AndAssetsOf0_ChargeNothing(decimal assets, decimal rate) =>
        FundChargeRules.ManagementFee(assets, rate).ShouldBe(0m);

    [Test]
    public void AHalf_IsRoundedAwayFromZero() =>
        // 0.000365 ÷ 100 × 0.5 ÷ 365 is 0.000000005 exactly.
        FundChargeRules.ManagementFee(0.000365m, 0.5m).ShouldBe(0.00000001m);

    [Test]
    public void TheDaysOfAPeriod_CountBothEnds()
    {
        FundChargeRules.Days(new DateOnly(2027, 3, 1), new DateOnly(2028, 2, 29)).ShouldBe(366);
        FundChargeRules.Days(new DateOnly(2027, 3, 1), new DateOnly(2027, 4, 6)).ShouldBe(37);
        FundChargeRules.Days(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1)).ShouldBe(1);
    }

    [Test]
    public void AnExpense_IsSpreadEvenlyOverItsDays()
    {
        FundChargeRules.DailyAmount(7_320.00m, 366).ShouldBe(20.00000000m);
        FundChargeRules.DailyAmount(1_000.00m, 1).ShouldBe(1_000.00m);
    }

    [TestCase(1_000.00, 366)]
    [TestCase(1_000.00, 7)]
    [TestCase(0.01, 366)]
    [TestCase(99_999.99, 365)]
    public void ADailyAmountThatDoesNotEnd_AddsUpToTheAmount_ToTheCent(decimal amount, int days)
    {
        var daily = FundChargeRules.DailyAmount(amount, days);

        daily.ShouldBeGreaterThan(0m);
        daily.ShouldBe(decimal.Round(daily, 8));
        FundChargeRules.Payable(daily * days, 0m, 2).ShouldBe(amount);
    }

    [TestCase(30.00000000, 0, 30.00)]
    [TestCase(60.13698630, 0, 60.14)]
    [TestCase(90.23698630, 0, 90.24)]
    [TestCase(960.23698630, 0, 960.24)]
    [TestCase(990.21150027, 930.24, 59.97)]
    public void WhatIsPayable_IsTheRunningSumToTheCent_LessWhatWasPaid(decimal accrued, decimal paid, decimal payable) =>
        FundChargeRules.Payable(accrued, paid, 2).ShouldBe(payable);

    [Test]
    public void WhatIsPayable_HasTheDecimalPlacesOfTheCurrency()
    {
        FundChargeRules.Payable(960.5m, 0m, 0).ShouldBe(961m);
        FundChargeRules.PaymentAmount(960.5m, 400m, 0).ShouldBe(561m);
    }

    [Test]
    public void ThePaymentOfMarch_IsWhatItsDaysAddUpTo()
    {
        var accrued = FeesOfMarch().Sum();

        accrued.ShouldBe(930.23698630m);
        FundChargeRules.PaymentAmount(accrued, 0m, 2).ShouldBe(930.24m);
    }

    [Test]
    public void TwoPayments_AddUpToTheRunningSum_ToTheCent_AndTheRestIsNeverBelow0()
    {
        var march = FundChargeRules.PaymentAmount(930.23698630m, 0m, 2);
        var april = FundChargeRules.PaymentAmount(930.23698630m + 899.24m, march, 2);

        april.ShouldBe(899.24m);
        (march + april).ShouldBe(1_829.48m);
        FundChargeRules.Payable(930.23698630m, march, 2).ShouldBe(0m);

        // A payment rounded up is made good by the next one: 0.005 + 0.004 is a cent, not two.
        var first = FundChargeRules.PaymentAmount(0.005m, 0m, 2);
        (first, FundChargeRules.PaymentAmount(0.009m, first, 2)).ShouldBe((0.01m, 0m));
    }

    [Test]
    public void TheAverageBase_IsTheSumOfTheBasesOverTheDays_ToFourDecimals() =>
        FundChargeRules.AverageBase((29 * Monday) + Tuesday + Wednesday, 31).ShouldBe(1_095_279.0323m);

    [TestCase("2027-03-31", "2027-03-31")]
    [TestCase("2027-04-01", "2027-03-31")]
    [TestCase("2027-03-30", "2027-02-28")]
    [TestCase("2028-02-29", "2028-02-29")]
    [TestCase("2028-01-15", "2027-12-31")]
    public void TheBillingDate_IsTheLastDayOfTheLatestMonthThatHasEnded(string valuedThrough, string billingDate) =>
        FundChargeRules.BillingDate(DateOnly.Parse(valuedThrough)).ShouldBe(DateOnly.Parse(billingDate));
}
