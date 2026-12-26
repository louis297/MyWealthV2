using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund charges R4 to R6 (docs/features/fund-charges.md): the shape of a management fee rate, the rate of a day, a
/// row in effect and a pending one.</summary>
public class ManagementFeeRateTests
{
    private static readonly DateOnly Today = new(2027, 2, 22);
    private static readonly DateOnly March = new(2027, 3, 1);

    private static ManagementFeeRate Rate(DateOnly from, decimal percent = 1m) =>
        ManagementFeeRate.From(DealingFixtures.Fund(), from, percent, from.AddDays(-1));

    [Test]
    public void ARate_IsOfItsFund_FromADayToCome()
    {
        var rate = ManagementFeeRate.From(DealingFixtures.Fund(), March, 1.25m, Today);

        (rate.TenantId, rate.ManagedFundId).ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId));
        (rate.EffectiveFrom, rate.RatePercent).ShouldBe((March, 1.25m));
        rate.PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void AFundWithNoUnit_MayHaveARate() =>
        ManagementFeeRate.From(DealingFixtures.Fund(withUnit: false), March, 1m, Today).RatePercent.ShouldBe(1m);

    [TestCase(0)]
    [TestCase(0.0001)]
    [TestCase(100)]
    public void TheEndsOfTheShape_AreTaken(decimal percent) =>
        ManagementFeeRate.From(DealingFixtures.Fund(), March, percent, Today).RatePercent.ShouldBe(percent);

    [TestCase(-0.0001)]
    [TestCase(100.0001)]
    [TestCase(1.00001)]
    public void ARateOutsideItsShape_IsRefused(decimal percent)
    {
        Should.Throw<DomainException>(() => ManagementFeeRate.From(DealingFixtures.Fund(), March, percent, Today))
            .Message.ShouldBe(ManagementFeeRate.RatePercentMessage);
        var pending = Rate(March);
        Should.Throw<DomainException>(() => pending.Change(March, percent, Today));
        pending.RatePercent.ShouldBe(1m);
    }

    [Test]
    public void ARateFromToday_OrFromADayThatHasPassed_IsRefused()
    {
        foreach (var day in new[] { Today, Today.AddDays(-1) })
        {
            Should.Throw<DomainException>(() => ManagementFeeRate.From(DealingFixtures.Fund(), day, 1m, Today))
                .Message.ShouldBe(ManagementFeeRate.EffectiveFromMessage);
        }

        ManagementFeeRate.From(DealingFixtures.Fund(), Today.AddDays(1), 1m, Today).EffectiveFrom.ShouldBe(Today.AddDays(1));
    }

    [Test]
    public void APendingRow_IsChanged_ToADayAfterTodayOnly()
    {
        var rate = Rate(March);

        rate.IsInEffect(Today).ShouldBeFalse();
        rate.Change(March.AddDays(5), 0.9m, Today);
        (rate.EffectiveFrom, rate.RatePercent).ShouldBe((March.AddDays(5), 0.9m));

        Should.Throw<DomainException>(() => rate.Change(Today, 0.8m, Today)).Message.ShouldBe(ManagementFeeRate.EffectiveFromMessage);
        rate.RatePercent.ShouldBe(0.9m);
    }

    [Test]
    public void ARowInEffect_FromItsFirstDay_IsNeverChanged()
    {
        var rate = Rate(March);

        rate.EnsurePending(March.AddDays(-1));
        rate.IsInEffect(March).ShouldBeTrue();
        Should.Throw<ManagementFeeRateInEffectException>(() => rate.EnsurePending(March));
        Should.Throw<ManagementFeeRateInEffectException>(() => rate.Change(March.AddDays(9), 2m, March));
        (rate.EffectiveFrom, rate.RatePercent).ShouldBe((March, 1m));
    }

    [Test]
    public void TheRateOfADay_IsTheLatestOnOrBeforeIt_AndThereIsNoneBeforeTheFirst()
    {
        var rows = new[] { Rate(March.AddMonths(1), 0.5m), Rate(March), Rate(March.AddMonths(2), 0m) };

        ManagementFeeRate.On(rows, March.AddDays(-1)).ShouldBeNull();
        ManagementFeeRate.On(rows, March)!.RatePercent.ShouldBe(1m);
        ManagementFeeRate.On(rows, new DateOnly(2027, 3, 31))!.RatePercent.ShouldBe(1m);
        ManagementFeeRate.On(rows, new DateOnly(2027, 4, 1))!.RatePercent.ShouldBe(0.5m);
        ManagementFeeRate.On(rows, new DateOnly(2029, 1, 1))!.RatePercent.ShouldBe(0m);
        ManagementFeeRate.On([], March).ShouldBeNull();
    }
}
