using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-demo-seed R22: a random walk from the generator that stays within 40 % of the opening value.
public class RichSeedMarketTests
{
    private static readonly DateOnly Anchor = RichSeedMarket.AnchorDay;

    [Test]
    public void Factor_IsOneOnTheAnchorDay()
    {
        RichSeedMarket.Factor(2026, "VTI", Anchor).ShouldBe(1m);
    }

    [Test]
    public void Factor_StaysWithinFortyPercent_OverThreeYearsEachWay()
    {
        foreach (var key in new[] { "VTI", "7203", "NZD|USD" })
        {
            for (var day = Anchor.AddDays(-3 * 365); day <= Anchor.AddDays(3 * 365); day = day.AddDays(1))
            {
                var factor = RichSeedMarket.Factor(2026, key, day);
                factor.ShouldBeGreaterThanOrEqualTo(0.6m);
                factor.ShouldBeLessThanOrEqualTo(1.4m);
            }
        }
    }

    [Test]
    public void Factor_DependsOnlyOnSeedKeyAndDay()
    {
        var day = Anchor.AddDays(200);

        RichSeedMarket.Factor(2026, "VTI", day).ShouldBe(RichSeedMarket.Factor(2026, "VTI", day));
        RichSeedMarket.Factor(2026, "AAPL", day).ShouldNotBe(RichSeedMarket.Factor(2026, "VTI", day));
        RichSeedMarket.Factor(7, "VTI", day).ShouldNotBe(RichSeedMarket.Factor(2026, "VTI", day));
    }

    [Test]
    public void Factor_Moves_AndNextDaysAreClose()
    {
        var factors = Enumerable.Range(1, 120)
            .Select(offset => RichSeedMarket.Factor(2026, "VTI", Anchor.AddDays(offset)))
            .ToList();

        factors.Distinct().Count().ShouldBeGreaterThan(100);
        factors.Zip(factors.Skip(1)).ShouldAllBe(pair => Math.Abs(pair.First - pair.Second) <= 0.05m);
    }
}
