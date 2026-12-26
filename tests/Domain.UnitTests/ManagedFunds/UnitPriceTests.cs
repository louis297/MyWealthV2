using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund units R20 to R25 and R28 to R31 (docs/features/fund-units.md): a unit price as it is worked out, and the
/// ways out of a held one, with the figures of §1.1.</summary>
public class UnitPriceTests
{
    private const int Alex = 31;
    private const int Blair = 32;
    private const decimal Units = 1_000_000.0000m;
    private static readonly DateTimeOffset At = new(2027, 2, 13, 13, 0, 52, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = At.AddDays(2);

    private static readonly ManagedFund Fund = NewFund();
    private static readonly UnitPricingSettings Settings = UnitPricingSettings.First(Fund, UnitPricingTerms.Starting);

    private static ManagedFund NewFund(decimal launchPrice = 1.0000m)
    {
        var fund = ManagedFund.Open(
            7, "North Balanced Fund", Currency.Create("NZD", "New Zealand Dollar", 2), February(1), null, null, new DateOnly(2027, 1, 20));
        fund.Id = 3;
        fund.SetUpUnit(launchPrice, 4);
        return fund;
    }

    private static DateOnly February(int day) => new(2027, 2, day);

    private static FundValuation Valuation(int day, decimal netAssetValue, bool complete = true)
    {
        IReadOnlyList<ValuationLine> holdings = complete
            ? []
            : [new ValuationLine(10, 100m, 100m, ValuationLineStatus.NoPrice, null, null, null, null)];
        var stored = StoredValuation.From(
            7, 11, new AccountValuation(February(day), "NZD", netAssetValue, holdings, 0m, netAssetValue, complete, holdings.Count), 21, At);
        return FundValuation.From(
            Fund, February(day), [FundValuationLine.ForAccount(stored, new FundLineFold(FundValuationLineStatus.Counted, null, netAssetValue))], 21, At);
    }

    private static UnitPrice WorkOut(
        int day, decimal netAssetValue, UnitPrice? previous = null, bool complete = true, decimal units = Units, bool differs = false,
        UnitPricingSettings? settings = null) =>
        UnitPrice.WorkOut(Fund, Valuation(day, netAssetValue, complete), units, settings ?? Settings, previous, differs, At);

    private static UnitPrice Wednesday() => WorkOut(10, 1_025_109.04m);

    /// <summary>§1.1, 02-11: <c>NEWCO.SIM</c> has no price, so the fund valuation leaves it out.</summary>
    private static UnitPrice Incomplete() => WorkOut(11, 1_006_746.14m, Wednesday(), complete: false);

    /// <summary>§1.1, 02-12: 6.59% above the price before it.</summary>
    private static UnitPrice Moved()
    {
        var before = Incomplete();
        before.StateValue(1_012_560.34m, 2, "The broker's contract note", Alex, Later);
        before.ApproveStatedValue(Blair, Later);
        return WorkOut(12, 1_079_300.00m, before);
    }

    [Test]
    public void APriceThatNothingHoldsBack_IsPublishedAtOnce()
    {
        var price = WorkOut(3, 1_020_291.54m, WorkOut(2, 1_004_180.00m));

        (price.Status, price.Basis, price.Price, price.WorkedOutPrice).ShouldBe(
            (UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1.0203m, 1.0203m));
        (price.PreviousPrice, price.PreviousPriceDate, price.MovePercent).ShouldBe((1.0042m, February(2), 1.60m));
        (price.UnitsOnIssue, price.NetAssetValue, price.PriceDecimals, price.HoldReasons).ShouldBe(
            (Units, 1_020_291.54m, 4, UnitPriceHoldReasons.None));
        (price.TenantId, price.ManagedFundId, price.Date, price.ValuationRunId).ShouldBe((7, 3, February(3), 21));
        (price.WorkedOutAt, price.PublishedAt, price.DecisionKind).ShouldBe((At, At, null));
        price.Allowed.ShouldBeEmpty();
        price.PublicId.ShouldNotBe(Guid.Empty);
        price.DomainEvents.ShouldBeEmpty();
    }

    /// <summary>R22: with no unit on issue nothing is divided and nothing is checked, whatever the fund holds.</summary>
    [Test]
    public void WithNoUnitOnIssue_ThePrice_IsTheLaunchPrice()
    {
        var price = WorkOut(1, 1_000_000.00m, units: 0m, complete: false);

        (price.Status, price.Basis, price.Price, price.WorkedOutPrice, price.MovePercent, price.HoldReasons).ShouldBe(
            (UnitPriceStatus.Published, UnitPriceBasis.Launch, 1.0000m, null, null, UnitPriceHoldReasons.None));

        // R22: rounded to the decimals of the day, which a later row of the settings may have fewer of.
        var settings = UnitPricingSettings.First(Fund, UnitPricingTerms.Starting with { PriceDecimals = 1 });
        UnitPrice.WorkOut(NewFund(1.2500m), Valuation(1, 0m), 0m, settings, null, false, At).Price.ShouldBe(1.3m);
    }

    [Test]
    public void AHeldPrice_ShowsWhatWasWorkedOut_AndHasNoPrice()
    {
        var price = Incomplete();

        (price.Status, price.Basis, price.WorkedOutPrice, price.MovePercent, price.Price, price.PublishedAt).ShouldBe(
            (UnitPriceStatus.Held, UnitPriceBasis.NetAssetValue, 1.0067m, -1.79m, null, null));
        price.HoldReasons.ShouldBe(UnitPriceHoldReasons.IncompleteValuation);
        price.Allowed.ShouldBe([UnitPriceWayOut.StateValue, UnitPriceWayOut.PassOver]);
    }

    [Test]
    public void EveryReasonThatApplies_IsOnTheRecord()
    {
        WorkOut(12, 0m, Wednesday(), complete: false, differs: true).HoldReasons.ShouldBe(
            UnitPriceHoldReasons.IncompleteValuation | UnitPriceHoldReasons.NoValue
            | UnitPriceHoldReasons.PriceMove | UnitPriceHoldReasons.RegisterDiffers);

        var launch = WorkOut(1, 0m, units: 0m, differs: true);
        (launch.Status, launch.Basis, launch.HoldReasons).ShouldBe(
            (UnitPriceStatus.Held, UnitPriceBasis.Launch, UnitPriceHoldReasons.RegisterDiffers));
        launch.Allowed.ShouldBe([UnitPriceWayOut.Release, UnitPriceWayOut.PassOver]);
    }

    [Test]
    public void ThePriceBefore_IsAPublishedOne_OfAnEarlierDayOfTheFund()
    {
        Should.Throw<DomainException>(() => WorkOut(12, 1_000_000m, Incomplete()));
        Should.Throw<DomainException>(() => WorkOut(10, 1_000_000m, Wednesday()));
    }

    /// <summary>R29, §1.1 on 02-15 at 14:05.</summary>
    [Test]
    public void ARelease_PublishesThePriceAsItWasWorkedOut()
    {
        var price = Moved();
        (price.HoldReasons, price.WorkedOutPrice, price.MovePercent, price.PreviousPrice).ShouldBe(
            (UnitPriceHoldReasons.PriceMove, 1.0793m, 6.59m, 1.0126m));
        price.Allowed.ShouldBe([UnitPriceWayOut.Release, UnitPriceWayOut.StateValue, UnitPriceWayOut.PassOver]);
        price.StateValue(1_050_000m, 2, "Another view", Blair, Later);

        price.Release(Fund, "  Checked against the vendor's close ", Alex, Later);

        (price.Status, price.Basis, price.Price, price.PublishedAt).ShouldBe(
            (UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1.0793m, Later));
        (price.DecisionKind, price.DecisionReason, price.DecidedByUserId, price.DecidedAt).ShouldBe(
            (UnitPriceDecisionKind.Released, "Checked against the vendor's close", Alex, Later));
        price.HoldReasons.ShouldBe(UnitPriceHoldReasons.PriceMove);
        price.Allowed.ShouldBeEmpty();
        ShouldHaveNoStatedValue(price);
    }

    [Test]
    public void ARelease_OfAPriceOnTheBasisLaunch_IsTheLaunchPrice()
    {
        var price = WorkOut(1, 0m, units: 0m, differs: true);

        price.Release(Fund, "The register was checked", Alex, Later);

        (price.Status, price.Basis, price.Price).ShouldBe((UnitPriceStatus.Published, UnitPriceBasis.Launch, 1.0000m));
    }

    [Test]
    public void ARelease_IsRefused_ForAnIncompleteValue_AndForNoValue()
    {
        Should.Throw<UnitPriceStatusException>(() => Incomplete().Release(Fund, "Fine", Alex, Later))
            .Message.ShouldBe("The net asset value of this day is incomplete. State a value or pass the day over.");
        Should.Throw<UnitPriceStatusException>(() => WorkOut(11, 0m).Release(Fund, "Fine", Alex, Later))
            .Message.ShouldBe("No price above 0 was worked out for this day. State a value or pass the day over.");
        Should.Throw<UnitPriceStatusException>(() => WorkOut(11, 0m, complete: false).Release(Fund, "Fine", Alex, Later))
            .Message.ShouldStartWith("The net asset value of this day is incomplete.");
    }

    /// <summary>R30, §1.1 on 02-15 from 09:20 to 10:30.</summary>
    [Test]
    public void AStatedValue_WaitsForASecondPerson_AndIsThenPublished()
    {
        var price = Incomplete();

        price.StateValue(1_012_560.34m, 2, " NEWCO.SIM: 100 shares at 35.00 USD ", Alex, Later);

        (price.Status, price.Basis, price.Price).ShouldBe((UnitPriceStatus.Held, UnitPriceBasis.NetAssetValue, null));
        (price.StatedNetAssetValue, price.StatedPrice, price.StatedMovePercent).ShouldBe((1_012_560.34m, 1.0126m, -1.22m));
        (price.StatedReason, price.StatedByUserId, price.StatedAt).ShouldBe(("NEWCO.SIM: 100 shares at 35.00 USD", Alex, Later));
        Should.Throw<UnitPriceStatusException>(() => price.ApproveStatedValue(Alex, Later))
            .Message.ShouldBe("A stated value is approved by a second person.");
        price.Status.ShouldBe(UnitPriceStatus.Held);

        price.ApproveStatedValue(Blair, Later.AddHours(1));

        (price.Status, price.Basis, price.Price, price.PublishedAt, price.MovePercent).ShouldBe(
            (UnitPriceStatus.Published, UnitPriceBasis.StatedValue, 1.0126m, Later.AddHours(1), -1.22m));
        (price.DecisionKind, price.DecisionReason, price.DecidedByUserId, price.DecidedAt).ShouldBe(
            (UnitPriceDecisionKind.StatedValueApproved, "NEWCO.SIM: 100 shares at 35.00 USD", Blair, Later.AddHours(1)));
        // What was worked out, and who stated the value, stay on the record.
        (price.WorkedOutPrice, price.NetAssetValue, price.HoldReasons).ShouldBe(
            (1.0067m, 1_006_746.14m, UnitPriceHoldReasons.IncompleteValuation));
        (price.StatedByUserId, price.StatedPrice).ShouldBe((Alex, 1.0126m));
    }

    /// <summary>R30: a second call replaces the first, and its person is the one who cannot approve.</summary>
    [Test]
    public void ASecondStatedValue_ReplacesTheFirst()
    {
        var price = Incomplete();
        price.StateValue(1_012_560.34m, 2, "First", Alex, Later);

        price.StateValue(1_020_000m, 2, "Second", Blair, Later.AddMinutes(5));

        (price.StatedNetAssetValue, price.StatedPrice, price.StatedReason, price.StatedByUserId).ShouldBe((1_020_000m, 1.0200m, "Second", Blair));
        Should.Throw<UnitPriceStatusException>(() => price.ApproveStatedValue(Blair, Later));
        Should.NotThrow(() => price.ApproveStatedValue(Alex, Later));
    }

    /// <summary>R30: no check is run on a stated value, whatever its move.</summary>
    [Test]
    public void AStatedValue_IsNotHeldBack_ByItsMove()
    {
        var price = Incomplete();
        price.StateValue(2_000_000m, 2, "Checked", Alex, Later);
        price.ApproveStatedValue(Blair, Later);

        (price.Price, price.MovePercent).ShouldBe((2.0000m, 95.10m));
    }

    [Test]
    public void AStatedValue_IsWithdrawn_AndTheRecordStaysHeld()
    {
        var price = Incomplete();
        price.StateValue(1_012_560.34m, 2, "First", Alex, Later);

        price.WithdrawStatedValue();

        price.Status.ShouldBe(UnitPriceStatus.Held);
        ShouldHaveNoStatedValue(price);
        foreach (var action in new Action[] { price.WithdrawStatedValue, () => price.ApproveStatedValue(Blair, Later) })
        {
            Should.Throw<UnitPriceStatusException>(action).Message.ShouldBe("No stated value waits for approval.");
        }
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(1_000_000.001)]
    [TestCase(100_000_000_000_000.0)]
    [TestCase(49.99)]
    public void AStatedValue_IsAnAmountOfTheBaseCurrency_ThatGivesAPrice(decimal netAssetValue)
    {
        var price = Incomplete();

        Should.Throw<UnitPriceStatedValueException>(() => price.StateValue(netAssetValue, 2, "Checked", Alex, Later));
        ShouldHaveNoStatedValue(price);
    }

    [Test]
    public void ARecordOnTheBasisLaunch_TakesNoStatedValue() =>
        Should.Throw<UnitPriceStatusException>(() => WorkOut(1, 0m, units: 0m, differs: true).StateValue(1m, 2, "Checked", Alex, Later))
            .Message.ShouldBe("No unit is on issue, so no value can be stated.");

    [Test]
    public void APassedDay_HasNoPrice_AndDropsTheStatedValue()
    {
        var price = Incomplete();
        price.StateValue(1_012_560.34m, 2, "First", Alex, Later);

        price.PassOver(" No quote until Monday ", Alex, Later);

        (price.Status, price.Price, price.PublishedAt, price.MovePercent).ShouldBe((UnitPriceStatus.NotPriced, null, null, -1.79m));
        (price.DecisionKind, price.DecisionReason, price.DecidedByUserId).ShouldBe(
            (UnitPriceDecisionKind.PassedOver, "No quote until Monday", Alex));
        ShouldHaveNoStatedValue(price);
    }

    /// <summary>R26, R28: a record that is settled takes no decision.</summary>
    [Test]
    public void ASettledRecord_NeverChanges()
    {
        var passed = Incomplete();
        passed.PassOver("No quote", Alex, Later);
        foreach (var price in new[] { Wednesday(), passed })
        {
            var (status, amount, decided) = (price.Status, price.Price, price.DecidedAt);
            foreach (var action in new Action[]
                     {
                         () => price.Release(Fund, "Again", Blair, Later.AddDays(1)),
                         () => price.StateValue(1_000_000m, 2, "Again", Blair, Later.AddDays(1)),
                         () => price.ApproveStatedValue(Blair, Later.AddDays(1)),
                         price.WithdrawStatedValue,
                         () => price.PassOver("Again", Blair, Later.AddDays(1))
                     })
            {
                Should.Throw<UnitPriceStatusException>(action).Message.ShouldBe("This price is not held.");
            }

            (price.Status, price.Price, price.DecidedAt).ShouldBe((status, amount, decided));
        }
    }

    [Test]
    public void AReason_Is1To500Characters()
    {
        foreach (var reason in new[] { "", "   ", new string('a', 501) })
        {
            Should.Throw<DomainException>(() => Moved().Release(Fund, reason, Alex, Later));
            Should.Throw<DomainException>(() => Moved().StateValue(1_000_000m, 2, reason, Alex, Later));
            Should.Throw<DomainException>(() => Moved().PassOver(reason, Alex, Later));
        }

        var price = Moved();
        price.PassOver(new string('a', 500), Alex, Later);
        price.DecisionReason!.Length.ShouldBe(500);
    }

    private static void ShouldHaveNoStatedValue(UnitPrice price) =>
        (price.StatedNetAssetValue, price.StatedPrice, price.StatedReason, price.StatedByUserId, price.StatedAt)
        .ShouldBe((null, null, null, null, null));

    /// <summary>Fund-dealing R33: released at the launch price or passed over, and no value is stated.</summary>
    [Test]
    public void AFundWithValueAndNoUnit_IsHeld_OnlyWhenAnApplicationWaits()
    {
        UnitPrice Launch(decimal netAssetValue, bool applicationsWait) =>
            UnitPrice.WorkOut(Fund, Valuation(1, netAssetValue, true), 0m, Settings, null, false, At, applicationsWait);

        Launch(1_000m, applicationsWait: false).Status.ShouldBe(UnitPriceStatus.Published);
        Launch(0m, applicationsWait: true).Status.ShouldBe(UnitPriceStatus.Published);
        var held = Launch(1_000m, applicationsWait: true);
        (held.Status, held.HoldReasons).ShouldBe((UnitPriceStatus.Held, UnitPriceHoldReasons.ValueWithoutUnits));
        held.Allowed.ShouldBe([UnitPriceWayOut.Release, UnitPriceWayOut.PassOver]);

        held.Release(Fund, "Checked", Alex, Later);

        (held.Status, held.Price).ShouldBe((UnitPriceStatus.Published, Fund.LaunchPrice));
    }

    /// <summary>Fund-dealing R33: every unit was redeemed and the fund still owes the money, so who comes in would owe it.</summary>
    [Test]
    public void AFundThatOwesMoreThanItHolds_AndHasNoUnit_IsHeldToo()
    {
        var owed = DealingSettlement.ForRedemptions(Fund, February(1), 1m, null, null);
        var valuation = FundValuation.From(
            Fund, February(2),
            [FundValuationLine.ForSettlement(owed, 7, new FundLineFold(FundValuationLineStatus.Counted, null, 1m))], 21, At);
        valuation.NetAssetValue.ShouldBe(-1m);

        var held = UnitPrice.WorkOut(Fund, valuation, 0m, Settings, null, false, At, applicationsWait: true);

        (held.Status, held.HoldReasons).ShouldBe((UnitPriceStatus.Held, UnitPriceHoldReasons.ValueWithoutUnits));
    }
}
