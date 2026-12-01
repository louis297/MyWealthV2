using MyWealthV2.Domain.AdvisoryFees;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R2, R5–R7, R12, R14, R16: the schedule, one day's accrual and the preview, on the
/// figures of §1.1 and §8.1.</summary>
public class AdvisoryFeeScheduleTests
{
    private static readonly Currency Nzd = Currency.Create("NZD", "New Zealand Dollar", 2);
    private static readonly DateOnly Today = new(2027, 2, 3);

    /// <summary>S1 of §1.1: 1.00 % from 0; 0.75 % from 500,000.</summary>
    internal static readonly FeeBand[] S1 = [new(0m, 1m), new(500_000m, 0.75m)];

    /// <summary>S2 of §1.1: 0.90 % from 0; 0.70 % from 500,000; 0.50 % from 1,000,000.</summary>
    internal static readonly FeeBand[] S2 = [new(0m, 0.9m), new(500_000m, 0.7m), new(1_000_000m, 0.5m)];

    private static AdvisoryFeeSchedule Schedule(IReadOnlyList<FeeBand>? bands = null, DateOnly? from = null) =>
        AdvisoryFeeSchedule.Create(1, Nzd, from ?? Today.AddDays(5), bands ?? S2, Today);

    [Test]
    public void Create_SetsFields()
    {
        var schedule = Schedule(S2);

        schedule.TenantId.ShouldBe(1);
        schedule.Currency.ShouldBe("NZD");
        schedule.EffectiveFrom.ShouldBe(new DateOnly(2027, 2, 8));
        schedule.Bands.ShouldBe(S2);
        schedule.BandRows.Select(band => band.TenantId).ShouldAllBe(tenant => tenant == 1);
        schedule.PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void Create_OnOrBeforeToday_IsRefused()
    {
        Should.Throw<DomainException>(() => Schedule(from: Today));
        Should.Throw<DomainException>(() => Schedule(from: Today.AddDays(-1)));
    }

    [TestCaseSource(nameof(InvalidShapes))]
    public void Create_WithAnInvalidShape_IsRefused(FeeBand[] bands)
    {
        Should.Throw<DomainException>(() => Schedule(bands));
    }

    private static IEnumerable<TestCaseData> InvalidShapes()
    {
        yield return new TestCaseData((object)Array.Empty<FeeBand>()).SetName("No band");
        yield return new TestCaseData((object)new FeeBand[] { new(1m, 1m) }).SetName("First band not at 0");
        yield return new TestCaseData((object)new FeeBand[] { new(0m, 1m), new(0m, 0.5m) }).SetName("Repeated from");
        yield return new TestCaseData((object)new FeeBand[] { new(0m, -1m) }).SetName("Negative rate");
        yield return new TestCaseData((object)new FeeBand[] { new(0m, 100.5m) }).SetName("Rate above 100");
        yield return new TestCaseData((object)new FeeBand[] { new(0m, 1.00001m) }).SetName("Five decimals");
        yield return new TestCaseData((object)new FeeBand[] { new(0m, 1m), new(500_000.001m, 0.5m) }).SetName("Too many decimals for NZD");
    }

    [TestCase(-1, false)]
    [TestCase(0, true)]
    [TestCase(1, true)]
    public void IsInEffect_FromItsFirstDay(int daysAfterFirst, bool inEffect)
    {
        var schedule = Schedule(from: new DateOnly(2027, 2, 8));

        schedule.IsInEffect(new DateOnly(2027, 2, 8).AddDays(daysAfterFirst)).ShouldBe(inEffect);
    }

    [Test]
    public void Update_APendingRow_ReplacesTheDateAndTheBands()
    {
        var schedule = Schedule([new(0m, 0.9m), new(500_000m, 0.8m)]);

        schedule.Update(Today.AddDays(6), S2, 2, Today);

        schedule.EffectiveFrom.ShouldBe(Today.AddDays(6));
        schedule.Bands.ShouldBe(S2);
    }

    [Test]
    public void Update_ARowInEffect_IsRefused_AndChangesNothing()
    {
        var schedule = Schedule(from: new DateOnly(2027, 2, 8));

        Should.Throw<AdvisoryFeeScheduleInEffectException>(
            () => schedule.Update(new DateOnly(2027, 3, 1), S1, 2, new DateOnly(2027, 2, 8)));

        schedule.EffectiveFrom.ShouldBe(new DateOnly(2027, 2, 8));
        schedule.Bands.ShouldBe(S2);
    }

    [Test]
    public void Update_ToADateOnOrBeforeToday_IsRefused()
    {
        var schedule = Schedule();

        Should.Throw<DomainException>(() => schedule.Update(Today, S2, 2, Today));
    }

    [Test]
    public void EnsureDeletable_ARowInEffect_IsRefused()
    {
        var schedule = Schedule(from: new DateOnly(2027, 2, 8));

        Should.NotThrow(() => schedule.EnsureDeletable(new DateOnly(2027, 2, 7)));
        Should.Throw<AdvisoryFeeScheduleInEffectException>(() => schedule.EnsureDeletable(new DateOnly(2027, 2, 8)));
    }

    /// <summary>R14, R16: every stretch of §1.1, and roadmap §4.1.</summary>
    [TestCase("S1", "600000.00", "15.75342466", "0.9583")]
    [TestCase("S1", "598800.00", "15.72876712", "0.9588")]
    [TestCase("S1", "612400.00", "16.00821918", "0.9541")]
    [TestCase("S1", "1062400.00", "25.25479452", "0.8677")]
    [TestCase("S2", "1062400.00", "22.77260274", "0.7824")]
    [TestCase("S2", "648800.00", "15.18246575", "0.8541")]
    [TestCase("S2", "1068800.00", "22.86027397", "0.7807")]
    [TestCase("S1", "800000.00", "19.86301370", "0.9063")]
    public void AccrualFor_ATotal_IsTheMarginalFeeOfAYearOver365(string bands, string total, string amount, string rate)
    {
        var schedule = Schedule(bands == "S1" ? S1 : S2);

        schedule.AccrualFor(decimal.Parse(total))
            .ShouldBe(new DailyAdvisoryFee(decimal.Parse(amount), decimal.Parse(rate)));
    }

    [Test]
    public void AccrualFor_AZeroTotal_OrAZeroRate_IsZero()
    {
        Schedule(S1).AccrualFor(0m).ShouldBe(new DailyAdvisoryFee(0m, 0m));
        Schedule([new(0m, 0m)]).AccrualFor(600_000m).Amount.ShouldBe(0m);
    }

    /// <summary>R12: the preview of §8.1, with the same calculation as an accrual.</summary>
    [Test]
    public void Preview_TheTwoValuesOfTheExample()
    {
        var bands = FeeBands.Create(S2, 2);

        var low = AdvisoryFeeSchedule.Preview(bands, 250_000m);
        low.Value.ShouldBe(250_000m);
        low.Bands.ShouldBe([new FeeBandSlice(0m, 0.9m, 250_000m, 2_250m)]);
        low.AnnualFee.ShouldBe(2_250m);
        low.EffectiveRatePercent.ShouldBe(0.9000m);
        low.DailyAccrual.ShouldBe(6.16438356m);

        var high = AdvisoryFeeSchedule.Preview(bands, 800_000m);
        high.Bands.ShouldBe([new FeeBandSlice(0m, 0.9m, 500_000m, 4_500m), new FeeBandSlice(500_000m, 0.7m, 300_000m, 2_100m)]);
        high.AnnualFee.ShouldBe(6_600m);
        high.EffectiveRatePercent.ShouldBe(0.8250m);
        high.DailyAccrual.ShouldBe(18.08219178m);
    }
}
