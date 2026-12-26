using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund dealing R13 (docs/features/fund-dealing.md): the last day a fund is dealt through.</summary>
public class ManagedFundDealingTests
{
    private static readonly DateOnly Start = new(2027, 2, 1);

    [Test]
    public void TheDealtDay_StartsWithThePricedDay_WhenTheUnitsAreSetUp()
    {
        var fresh = Fund();
        (fresh.DealtThrough, fresh.WaitsForDealing).ShouldBe((null, false));

        var valued = Fund(withUnit: false);
        valued.MarkValued(Start);
        (valued.DealtThrough, valued.WaitsForDealing).ShouldBe((null, false));
        valued.SetUpUnit(1m, 4);
        (valued.PricedThrough, valued.DealtThrough, valued.WaitsForDealing).ShouldBe((Start, Start, false));
    }

    [Test]
    public void TheDealtDay_FollowsThePricedDay()
    {
        var fund = Fund();
        fund.MarkValued(Start);
        fund.WaitsForDealing.ShouldBeFalse();
        fund.MarkPriced(Start);
        fund.WaitsForDealing.ShouldBeTrue();

        fund.MarkDealt(Start);

        (fund.DealtThrough, fund.WaitsForDealing).ShouldBe((Start, false));
    }

    /// <summary>R13: only to the priced day, and only forward.</summary>
    [Test]
    public void NoOtherDay_IsDealt()
    {
        var fund = Fund();
        Should.Throw<DomainException>(() => fund.MarkDealt(Start));
        fund.MarkValued(Start);
        Should.Throw<DomainException>(() => fund.MarkDealt(Start));

        fund.MarkPriced(Start);
        Should.Throw<DomainException>(() => fund.MarkDealt(Start.AddDays(-1)));
        Should.Throw<DomainException>(() => fund.MarkDealt(Start.AddDays(1)));
        fund.DealtThrough.ShouldBeNull();

        fund.MarkDealt(Start);
        Should.Throw<DomainException>(() => fund.MarkDealt(Start));
        Should.Throw<DomainException>(() => Fund(withUnit: false).MarkDealt(Start));
    }

    /// <summary>R13: the instructions of a day are dealt before the next day is valued, and so before it is priced.</summary>
    [Test]
    public void TheNextDay_IsNotValued_WhileTheLastOneIsNotDealt()
    {
        var fund = Fund();
        fund.MarkValued(Start);
        fund.MarkPriced(Start);

        Should.Throw<DomainException>(() => fund.MarkValued(Start.AddDays(1)));
        fund.ValuedThrough.ShouldBe(Start);

        fund.MarkDealt(Start);
        fund.MarkValued(Start.AddDays(1));
        fund.MarkPriced(Start.AddDays(1));
        (fund.ValuedThrough, fund.PricedThrough, fund.DealtThrough).ShouldBe((Start.AddDays(1), Start.AddDays(1), Start));
    }
}
