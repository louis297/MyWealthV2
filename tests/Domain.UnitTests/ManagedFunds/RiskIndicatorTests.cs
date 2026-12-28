using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R26 (docs/features/fund-update.md): the risk indicator of a fund.</summary>
public class RiskIndicatorTests
{
    private static readonly DateOnly QuarterEnd = new(2028, 3, 31);

    /// <summary>A price on each Friday back from the quarter end, up and down by turns.</summary>
    private static FundPriceSeries Weekly(int weeks, decimal up = 1.01m) => FundPriceSeries.Of(
        Enumerable.Range(0, weeks + 1).Select(week => new FundPriceOfDay(QuarterEnd.AddDays(-7 * week), week % 2 == 0 ? 1m : up)));

    /// <summary>§1.1: nine prices, and the standard deviation of their eight returns.</summary>
    [Test]
    public void TheShortCaseOfTheExample()
    {
        decimal[] prices = [1.0000m, 1.0100m, 1.0050m, 1.0200m, 1.0180m, 1.0300m, 1.0250m, 1.0400m, 1.0420m];

        var returns = prices.Zip(prices.Skip(1), RiskIndicator.WeeklyReturn).ToList();

        returns.Select(value => decimal.Round(value * 100m, 4, MidpointRounding.AwayFromZero))
            .ShouldBe([1.0000m, -0.4950m, 1.4925m, -0.1961m, 1.1788m, -0.4854m, 1.4634m, 0.1923m]);
        var deviation = RiskIndicator.AnnualisedStandardDeviation(returns);
        Math.Round(deviation * 100d, 2, MidpointRounding.AwayFromZero).ShouldBe(6.19d);
        RiskIndicator.CategoryOf(deviation).ShouldBe(4);
    }

    /// <summary>R26: a bound belongs to the category above it.</summary>
    [TestCase(0, 1)]
    [TestCase(0.004999, 1)]
    [TestCase(0.005, 2)]
    [TestCase(0.019999, 2)]
    [TestCase(0.02, 3)]
    [TestCase(0.049999, 3)]
    [TestCase(0.05, 4)]
    [TestCase(0.099999, 4)]
    [TestCase(0.10, 5)]
    [TestCase(0.149999, 5)]
    [TestCase(0.15, 6)]
    [TestCase(0.249999, 6)]
    [TestCase(0.25, 7)]
    [TestCase(3, 7)]
    public void TheCategory_IsTheBandOfTheDeviation(double deviation, int category) => RiskIndicator.CategoryOf(deviation).ShouldBe(category);

    [TestCase(300, 260, RiskIndicatorBasis.FundReturns, Description = "Five years at most")]
    [TestCase(260, 260, RiskIndicatorBasis.FundReturns)]
    [TestCase(259, 259, RiskIndicatorBasis.FundReturnsShort)]
    [TestCase(52, 52, RiskIndicatorBasis.FundReturnsShort)]
    public void TheBasis_IsByTheNumberOfReturns(int history, int weeks, RiskIndicatorBasis basis)
    {
        var indicator = RiskIndicator.Of(Weekly(history), QuarterEnd);

        (indicator.Weeks, indicator.Basis, indicator.From, indicator.To).ShouldBe((weeks, basis, QuarterEnd.AddDays(-7 * weeks), QuarterEnd));
        indicator.Category.ShouldBe(4);
        indicator.AnnualisedStandardDeviationPercent!.Value.ShouldBeInRange(7.17m, 7.26m);
        indicator.PriceDays.Count.ShouldBe(weeks + 1);
    }

    [TestCase(51)]
    [TestCase(0)]
    public void FewerThan52Returns_HaveNoCategory(int weeks)
    {
        var indicator = RiskIndicator.Of(Weekly(weeks), QuarterEnd);

        (indicator.Category, indicator.AnnualisedStandardDeviationPercent, indicator.Weeks, indicator.Basis, indicator.From)
            .ShouldBe((null, null, weeks, RiskIndicatorBasis.NotAvailable, QuarterEnd.AddDays(-7 * weeks)));
    }

    /// <summary>R26: the last point is on or after the first price day, and a point on a day with no price reads the one before it.</summary>
    [Test]
    public void APointWithNoPrice_ReadsTheDayBefore()
    {
        var firstPriceDay = QuarterEnd.AddDays((-7 * 52) - 6);
        var prices = FundPriceSeries.Of(
            Enumerable.Range(0, 366 + 5).Select(day => firstPriceDay.AddDays(day)).Where(day => day.DayOfWeek == DayOfWeek.Wednesday || day == firstPriceDay)
                .Select(day => new FundPriceOfDay(day, 1m)));

        var indicator = RiskIndicator.Of(prices, QuarterEnd);

        (indicator.Weeks, indicator.From, indicator.Category, indicator.AnnualisedStandardDeviationPercent).ShouldBe((52, QuarterEnd.AddDays(-7 * 52), 1, 0m));
        indicator.PriceDays[0].ShouldBe(QuarterEnd.AddDays(-2));
        indicator.PriceDays.ShouldAllBe(day => day.DayOfWeek == DayOfWeek.Wednesday);
    }

    [Test]
    public void AFundWithNoPriceYet_HasNoIndicator()
    {
        Should.Throw<DomainException>(() => RiskIndicator.Of(FundPriceSeries.Of([]), QuarterEnd));
        Should.Throw<DomainException>(() => RiskIndicator.Of(Weekly(5), QuarterEnd.AddDays(-36)));
    }
}
