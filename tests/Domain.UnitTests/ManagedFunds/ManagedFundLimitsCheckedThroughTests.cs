using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-limits R3, R8 (docs/features/fund-limits.md): the day the limits of a fund are checked through, and the days it is
/// taxed on.</summary>
public class ManagedFundLimitsCheckedThroughTests
{
    private static readonly DateOnly Start = new(2027, 2, 1);

    /// <summary>A fund that is dealt for <paramref name="days"/> days from its start day.</summary>
    private static ManagedFund Fund(int days, bool withUnit = true)
    {
        var fund = DealingFixtures.Fund(withUnit);
        for (var day = Start; day < Start.AddDays(days); day = day.AddDays(1))
        {
            fund.MarkValued(day);
            if (withUnit)
            {
                fund.MarkPriced(day);
                fund.MarkDealt(day);
            }
        }

        return fund;
    }

    [Test]
    public void TheLimits_AreCheckedOneDayAtATime_FromTheStartDay()
    {
        var fund = Fund(days: 2);
        fund.LimitsCheckedThrough.ShouldBeNull();
        fund.NextDayToCheckLimits.ShouldBe(Start);

        fund.MarkLimitsChecked(Start);
        fund.LimitsCheckedThrough.ShouldBe(Start);
        fund.NextDayToCheckLimits.ShouldBe(Start.AddDays(1));
        fund.MarkLimitsChecked(Start.AddDays(1));

        fund.LimitsCheckedThrough.ShouldBe(Start.AddDays(1));
    }

    [Test]
    public void AnotherDay_OrOneThatIsNotDealt_IsRefused()
    {
        var fund = Fund(days: 2);
        Should.Throw<DomainException>(() => fund.MarkLimitsChecked(Start.AddDays(-1)));
        Should.Throw<DomainException>(() => fund.MarkLimitsChecked(Start.AddDays(1)));
        fund.MarkLimitsChecked(Start);
        Should.Throw<DomainException>(() => fund.MarkLimitsChecked(Start));
        fund.MarkLimitsChecked(Start.AddDays(1));
        Should.Throw<DomainException>(() => fund.MarkLimitsChecked(Start.AddDays(2)));

        Should.Throw<DomainException>(() => Fund(days: 0).MarkLimitsChecked(Start));
        Should.Throw<DomainException>(() => Fund(days: 2, withUnit: false).MarkLimitsChecked(Start));
    }

    [Test]
    public void AFund_IsTaxedFromTheDayOfItsSettings()
    {
        var settings = FundTaxSettings.State(DealingFixtures.Fund(), Start, 41, Start.AddDays(-9), DealingFixtures.Entered);

        settings.IsTaxedOn(Start.AddDays(-1)).ShouldBeFalse();
        settings.IsTaxedOn(Start).ShouldBeTrue();
        settings.IsTaxedOn(Start.AddYears(3)).ShouldBeTrue();
    }
}
