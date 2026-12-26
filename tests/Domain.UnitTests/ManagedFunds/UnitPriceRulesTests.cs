using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund units R22 and R23: the price of a unit, its move from the last published price and what holds it back, with
/// the figures of §1.1 (docs/features/fund-units.md).</summary>
public class UnitPriceRulesTests
{
    private const decimal Units = 1_000_000.0000m;

    /// <summary>§1.1: each priced day of the example, with the move from the price that was published before it.</summary>
    [TestCase(1_004_180.00, 1.0042, 1.0000, 0.42)]
    [TestCase(1_020_291.54, 1.0203, 1.0042, 1.60)]
    [TestCase(1_019_870.25, 1.0199, 1.0203, -0.04)]
    [TestCase(1_021_402.10, 1.0214, 1.0199, 0.15)]
    [TestCase(1_023_950.40, 1.0240, 1.0214, 0.25)]
    [TestCase(1_024_300.00, 1.0243, 1.0240, 0.03)]
    [TestCase(1_025_109.04, 1.0251, 1.0243, 0.08)]
    [TestCase(1_006_746.14, 1.0067, 1.0251, -1.79)]
    [TestCase(1_012_560.34, 1.0126, 1.0251, -1.22)]
    [TestCase(1_079_300.00, 1.0793, 1.0126, 6.59)]
    public void ThePricedDaysOfTheExample(decimal netAssetValue, decimal price, decimal previous, decimal move)
    {
        UnitPriceRules.Price(netAssetValue, Units, 4).ShouldBe(price);
        UnitPriceRules.MovePercent(price, previous).ShouldBe(move);
    }

    [TestCase(1.00005, 1, 4, 1.0001)]
    [TestCase(-1.00005, 1, 4, -1.0001)]
    [TestCase(10, 3, 0, 3)]
    [TestCase(10, 3, 8, 3.33333333)]
    [TestCase(0.00004, 1, 4, 0)]
    public void ThePrice_IsRoundedHalfAwayFromZero_ToTheDecimalsOfTheDay(decimal netAssetValue, decimal units, int decimals, decimal price) =>
        UnitPriceRules.Price(netAssetValue, units, decimals).ShouldBe(price);

    [TestCase(0)]
    [TestCase(-1)]
    public void APrice_NeedsAUnitOnIssue(decimal units) =>
        Should.Throw<DomainException>(() => UnitPriceRules.Price(100m, units, 4));

    /// <summary>R23: exactly the limit is inside it, up and down; one step of the price above it is not.</summary>
    [TestCase(1.0500, 1.0000, 5, false)]
    [TestCase(1.0501, 1.0000, 5, true)]
    [TestCase(0.9500, 1.0000, 5, false)]
    [TestCase(0.9499, 1.0000, 5, true)]
    [TestCase(1.0793, 1.0126, 5, true)]
    [TestCase(1.0126, 1.0251, 5, false)]
    [TestCase(3.0300, 3.0000, 1, false)]
    [TestCase(4.0000, 3.0000, 33.33, true)]
    [TestCase(4.0000, 3.0000, 33.34, false)]
    public void AMove_IsHeldOnlyAboveTheLimit(decimal price, decimal previous, decimal limit, bool exceeds) =>
        UnitPriceRules.ExceedsMoveLimit(price, previous, limit).ShouldBe(exceeds);

    /// <summary>R23: a move of 5.004% is shown as 5.00% and is above a limit of 5%.</summary>
    [Test]
    public void TheComparison_IsNotMadeOnTheRoundedMove()
    {
        UnitPriceRules.MovePercent(1.05004m, 1m).ShouldBe(5.00m);
        UnitPriceRules.ExceedsMoveLimit(1.05004m, 1m, 5m).ShouldBeTrue();
    }

    private static UnitPriceHoldReasons Reasons(
        decimal? price, decimal? previous = 1.0000m, bool complete = true, bool differs = false,
        UnitPriceBasis basis = UnitPriceBasis.NetAssetValue) =>
        UnitPriceRules.HoldReasons(basis, complete, price, previous, 5m, differs);

    [Test]
    public void ACompletePrice_InsideTheLimit_IsNotHeld()
    {
        Reasons(1.0042m).ShouldBe(UnitPriceHoldReasons.None);
        Reasons(9.0000m, previous: null).ShouldBe(UnitPriceHoldReasons.None);
    }

    [Test]
    public void EachRow_HoldsThePrice()
    {
        Reasons(1.0067m, 1.0251m, complete: false).ShouldBe(UnitPriceHoldReasons.IncompleteValuation);
        Reasons(1.0793m, 1.0126m).ShouldBe(UnitPriceHoldReasons.PriceMove);
        Reasons(1.0042m, differs: true).ShouldBe(UnitPriceHoldReasons.RegisterDiffers);
    }

    /// <summary>R23: a net asset value of 0 or less, and a price that rounds to 0.</summary>
    [TestCase(0)]
    [TestCase(-0.5)]
    public void APriceThatIsNotAboveZero_IsNoValue(decimal price) =>
        Reasons(price, previous: null).ShouldBe(UnitPriceHoldReasons.NoValue);

    [Test]
    public void EveryReasonThatApplies_IsKept() =>
        Reasons(0m, 1.0000m, complete: false, differs: true).ShouldBe(
            UnitPriceHoldReasons.IncompleteValuation | UnitPriceHoldReasons.NoValue
            | UnitPriceHoldReasons.PriceMove | UnitPriceHoldReasons.RegisterDiffers);

    /// <summary>R22, R23: with no unit on issue nothing was divided, so only the register is asked.</summary>
    [Test]
    public void OnTheBasisLaunch_OnlyTheRegister_HoldsThePrice()
    {
        Reasons(null, 5.0000m, complete: false, basis: UnitPriceBasis.Launch).ShouldBe(UnitPriceHoldReasons.None);
        Reasons(null, 5.0000m, complete: false, differs: true, basis: UnitPriceBasis.Launch)
            .ShouldBe(UnitPriceHoldReasons.RegisterDiffers);
    }

    /// <summary>Fund-dealing R33: value that belongs to nobody, on a day somebody comes in.</summary>
    [Test]
    public void ValueWithoutUnits_HoldsTheLaunchPrice_AndNoOther()
    {
        UnitPriceRules.HoldReasons(UnitPriceBasis.Launch, true, null, null, 5m, registerDiffers: false, valueWithoutUnits: true)
            .ShouldBe(UnitPriceHoldReasons.ValueWithoutUnits);
        UnitPriceRules.HoldReasons(UnitPriceBasis.Launch, true, null, null, 5m, registerDiffers: true, valueWithoutUnits: true)
            .ShouldBe(UnitPriceHoldReasons.ValueWithoutUnits | UnitPriceHoldReasons.RegisterDiffers);
        UnitPriceRules.HoldReasons(UnitPriceBasis.NetAssetValue, true, 1m, 1m, 5m, registerDiffers: false, valueWithoutUnits: true)
            .ShouldBe(UnitPriceHoldReasons.None);
    }
}
