using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Account-performance R22: a return is annualised only for a period of more than 365 days.</summary>
public class AnnualisedReturnTests
{
    /// <summary><paramref name="dayCount"/> days at 1,000.00, the last at 1,100.00: a return of 10 % with no flow.</summary>
    private static AccountReturn TenPercentOver(int dayCount)
    {
        var first = new DateOnly(2024, 1, 1);
        var days = Enumerable.Range(0, dayCount)
            .Select(i => new ReturnDay(first.AddDays(i), i == dayCount - 1 ? 1_100.00m : 1_000.00m, true))
            .ToList();
        return AccountReturn.Compute(1_000.00m, true, days, []);
    }

    [Test]
    public void APeriodOf365Days_IsNotAnnualised()
    {
        var result = TenPercentOver(365);

        (result.TimeWeighted.Net.ReturnPercent, result.TimeWeighted.Net.AnnualisedPercent, result.TimeWeighted.Gross.AnnualisedPercent)
            .ShouldBe((10.0000m, null, null));
        (result.MoneyWeightedNet.AnnualisedPercent, result.MoneyWeightedGross.AnnualisedPercent).ShouldBe((null, null));
    }

    [Test]
    public void APeriodOf366Days_IsAnnualised()
    {
        var result = TenPercentOver(366);

        // 1.1 ^ (365 / 366) − 1
        result.TimeWeighted.Net.AnnualisedPercent.ShouldBe(9.9714m);
        result.MoneyWeightedNet.AnnualisedPercent.ShouldBe(9.9714m);
    }

    [Test]
    public void TenPercentOver730Days_Is4Point8809AYear()
    {
        var result = TenPercentOver(730);

        (result.TimeWeighted.Net.AnnualisedPercent, result.TimeWeighted.Gross.AnnualisedPercent).ShouldBe((4.8809m, 4.8809m));
        (result.MoneyWeightedNet.AnnualisedPercent, result.MoneyWeightedGross.AnnualisedPercent).ShouldBe((4.8809m, 4.8809m));
        (result.TimeWeighted.Net.ReturnPercent, result.MoneyWeightedNet.ReturnPercent).ShouldBe((10.0000m, 10.0000m));
    }
}
