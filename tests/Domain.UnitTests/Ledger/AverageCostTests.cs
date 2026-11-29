using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Ledger-check R10: the one release function.</summary>
public class AverageCostTests
{
    [Test]
    public void EverythingHeldGoesOut_ReleasesTheWholeCost()
    {
        AverageCost.Release(1000.12345678m, 3m, 3m, 4).ShouldBe(1000.12345678m);
    }

    [Test]
    public void OneOfThree_Releases333_3333_AndTheTwoLeftRelease666_6667()
    {
        var first = AverageCost.Release(1000m, 1m, 3m, 4);
        var left = 1000m - first;

        first.ShouldBe(333.3333m);
        left.ShouldBe(666.6667m);
        AverageCost.Release(left, 2m, 2m, 4).ShouldBe(666.6667m);
    }

    [Test]
    public void AMidpoint_RoundsAwayFromZero()
    {
        // 0.0001 × 1 ÷ 2 = 0.00005: away from zero gives 0.0001, to even would give 0.0000.
        AverageCost.Release(0.0001m, 1m, 2m, 4).ShouldBe(0.0001m);
        AverageCost.Release(-0.0001m, 1m, 2m, 4).ShouldBe(-0.0001m);
    }

    [Test]
    public void TwoDecimalPlaces_ForTheTaxCost()
    {
        AverageCost.Release(100m, 1m, 3m, 2).ShouldBe(33.33m);
        AverageCost.Release(0.01m, 1m, 2m, 2).ShouldBe(0.01m);
    }
}
