using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund valuation R10 and R12: the fold of a line, the ex day of a dividend and the days its entitlement counts,
/// with the figures of §1.1.</summary>
public class FundValuationRulesTests
{
    private static readonly DateOnly Day = new(2027, 2, 3);

    private static StoredRate Rate(decimal rate, DateOnly asOf) => new(rate, asOf, "Frankfurter");

    private static FundLineFold Fold(decimal amount, string currency, StoredRate? rate, DateOnly? day = null) =>
        FundValuationRules.Fold(amount, currency, "NZD", 2, rate, day ?? Day);

    [Test]
    public void TheBaseCurrency_IsCountedAsItIs_WithNoRate() =>
        Fold(606_000.00m, "NZD", Rate(9m, Day)).ShouldBe(new FundLineFold(FundValuationLineStatus.Counted, null, 606_000.00m));

    [Test]
    public void AnAmountOfZero_NeedsNoRate()
    {
        var counted = new FundLineFold(FundValuationLineStatus.Counted, null, 0m);

        Fold(0m, "USD", null).ShouldBe(counted);
        Fold(0m, "USD", Rate(1.6537m, Day.AddDays(-30))).ShouldBe(counted);
    }

    [Test]
    public void AnotherCurrency_WithNoRow_IsNoRate() =>
        Fold(1_224.00m, "USD", null).ShouldBe(new FundLineFold(FundValuationLineStatus.NoRate, null, null));

    [TestCase(0, FundValuationLineStatus.Counted)]
    [TestCase(4, FundValuationLineStatus.Counted)]
    [TestCase(5, FundValuationLineStatus.StaleRate)]
    public void ARow_IsFreshForFourDays_AndAStaleOneIsNamedWithNoValue(int age, FundValuationLineStatus status)
    {
        var row = Rate(1.6537m, Day.AddDays(-age));

        Fold(1_224.00m, "USD", row)
            .ShouldBe(new FundLineFold(status, row, status == FundValuationLineStatus.Counted ? 2_024.13m : null));
    }

    [TestCase(1_224.00, 1.6537, 2_024.13)]
    [TestCase(249_300.00, 1.6537, 412_267.41)]
    [TestCase(1_224.00, 1.6490, 2_018.38)]
    [TestCase(250_120.00, 1.6490, 412_447.88)]
    [TestCase(252_004.00, 1.6612, 418_629.04)]
    [TestCase(240_950.00, 1.6612, 400_266.14)]
    [TestCase(1.00, 1.005, 1.01)]
    public void TheValue_IsTheAmountAtTheRate_RoundedAwayFromZero(decimal amount, decimal rate, decimal value) =>
        Fold(amount, "USD", Rate(rate, Day)).Value.ShouldBe(value);

    [Test]
    public void TheValue_IsRoundedToThePlacesOfTheBaseCurrency() =>
        FundValuationRules.Fold(1_224.00m, "USD", "JPY", 0, Rate(155.1234m, Day), Day).Value.ShouldBe(189_871m);

    private static readonly DividendTerms Terms = DividendTerms.Create(0.72m, DividendTaxSource.Foreign, null, 15m, null);

    /// <summary>The dividend becomes effective on 2027-02-04 at 02:00 UTC, a day after its ex-date.</summary>
    private static CorporateAction Dividend(CorporateActionOrigin origin, bool effective = true)
    {
        var action = origin == CorporateActionOrigin.Manual
            ? CorporateAction.EnterDividend(1, 10, Terms, Day, null, null, null)
            : CorporateAction.AnnounceDividend(1, 10, "simulator", "w-CA3", 1, Terms, Day, null, null);
        if (effective)
        {
            action.MakeEffective(new DateTimeOffset(2027, 2, 4, 2, 0, 0, TimeSpan.Zero));
        }

        return action;
    }

    [Test]
    public void TheExDay_IsTheExDateOfAHandEnteredDividend_AndTheDayAFeedDividendBecameEffective()
    {
        FundValuationRules.ExDay(Dividend(CorporateActionOrigin.Manual)).ShouldBe(Day);
        FundValuationRules.ExDay(Dividend(CorporateActionOrigin.Feed)).ShouldBe(new DateOnly(2027, 2, 4));
    }

    [Test]
    public void TheExDay_OfAFeedDividendThatIsNotEffective_OrOfAnotherKind_IsRefused()
    {
        Should.Throw<DomainException>(() => FundValuationRules.ExDay(Dividend(CorporateActionOrigin.Feed, effective: false)));
        Should.Throw<DomainException>(() => FundValuationRules.ExDay(CorporateAction.Enter(
            1, 10, CorporateActionKind.Split, new CorporateActionRatio(2, 1), Day, null, null, null)));
    }

    private static CorporateActionEntitlement Entitlement() => CorporateActionEntitlement.CreateDividend(
        1, 5, 7, 2_000m, new DividendSourceAmounts(1_440.00m, 0m, 216.00m), false, null, new DateTimeOffset(2027, 2, 3, 12, 1, 0, TimeSpan.Zero));

    [Test]
    public void APendingEntitlement_CountsFromTheExDay()
    {
        FundValuationRules.CountsOn(Entitlement(), Day, null, Day.AddDays(-1)).ShouldBeFalse();
        FundValuationRules.CountsOn(Entitlement(), Day, null, Day).ShouldBeTrue();
        FundValuationRules.CountsOn(Entitlement(), Day, null, Day.AddDays(40)).ShouldBeTrue();
    }

    [Test]
    public void APostedEntitlement_CountsThroughTheDayBeforeItsTransactionWasBooked()
    {
        var entitlement = Entitlement();
        var paid = new DateOnly(2027, 2, 10);
        var bookedAt = new DateTimeOffset(2027, 2, 10, 1, 10, 0, TimeSpan.Zero);
        entitlement.MarkDividendPosted(9, 1_224.00m, "USD", bookedAt);

        FundValuationRules.CountsOn(entitlement, Day, bookedAt, Day.AddDays(-1)).ShouldBeFalse();
        FundValuationRules.CountsOn(entitlement, Day, bookedAt, paid.AddDays(-1)).ShouldBeTrue();
        FundValuationRules.CountsOn(entitlement, Day, bookedAt, paid).ShouldBeFalse();
    }

    /// <summary>A day ends at 00:00 UTC of the next: a Transaction booked at that instant is of the next day.</summary>
    [Test]
    public void ATransactionBookedAtMidnight_IsOfTheNextDay()
    {
        var entitlement = Entitlement();
        var midnight = LedgerDay.End(Day);
        entitlement.MarkDividendPosted(9, 1_224.00m, "USD", midnight);

        FundValuationRules.CountsOn(entitlement, Day, midnight, Day).ShouldBeTrue();
        FundValuationRules.CountsOn(entitlement, Day, midnight.AddTicks(-1), Day).ShouldBeFalse();
    }

    [Test]
    public void AnEntitlementThatWasNotApplied_NeverCounts()
    {
        var entitlement = Entitlement();
        entitlement.MarkNotApplied(EntitlementReason.NoHolding, LedgerDay.End(Day.AddDays(5)));

        FundValuationRules.CountsOn(entitlement, Day, null, Day).ShouldBeFalse();
    }

    [Test]
    public void APostedEntitlement_WithNoBookedAt_IsRefused()
    {
        var entitlement = Entitlement();
        entitlement.MarkDividendPosted(9, 1_224.00m, "USD", LedgerDay.End(Day));

        Should.Throw<DomainException>(() => FundValuationRules.CountsOn(entitlement, Day, null, Day));
    }
}
