using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R7, R8 (docs/features/fund-update.md): the rows of a target investment mix, the mix of a day, and a mix in
/// effect.</summary>
public class FundTargetInvestmentMixTests
{
    private const string RowsMessage =
        "Rows must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.";

    private const string RangeMessage =
        "A range needs both Min and Max, each a whole percentage from 0 to 100, with Min not above Percent and Percent not above Max. Only a row with a range may have a Percent of 0.";

    private static readonly DateOnly Today = new(2028, 3, 20);
    private static readonly DateTimeOffset Now = new(2028, 3, 20, 1, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly July = new(2028, 7, 1);

    private static IReadOnlyList<TargetMixRowInput> Rows(params (AssetCategory Category, decimal Percent)[] rows) =>
        [.. rows.Select(row => new TargetMixRowInput(row.Category, row.Percent))];

    /// <summary>The first row of §1.1, not in the order of the categories.</summary>
    private static readonly IReadOnlyList<TargetMixRowInput> Example = Rows(
        (AssetCategory.ListedProperty, 10), (AssetCategory.CashAndCashEquivalents, 10), (AssetCategory.InternationalFixedInterest, 5),
        (AssetCategory.AustralasianEquities, 45), (AssetCategory.InternationalEquities, 30));

    private static readonly IReadOnlyList<TargetMixRowInput> AllCash = Rows((AssetCategory.CashAndCashEquivalents, 100));

    private static FundTargetInvestmentMix First() => FundTargetInvestmentMix.First(Fund(), Example, 41, Now);

    private static FundTargetInvestmentMix From(DateOnly day) => FundTargetInvestmentMix.From(Fund(), day, AllCash, 41, Today, Now);

    [Test]
    public void TheFirstRow_HoldsFromTheFirstDay()
    {
        var mix = First();

        (mix.TenantId, mix.ManagedFundId, mix.EffectiveFrom, mix.CreatedByUserId, mix.CreatedAt).ShouldBe((TenantId, FundId, null, 41, Now));
        mix.PublicId.ShouldNotBe(Guid.Empty);
        mix.Rows.Select(row => (row.TenantId, row.Category, row.Percent)).ShouldBe(
        [
            (TenantId, AssetCategory.CashAndCashEquivalents, 10), (TenantId, AssetCategory.InternationalFixedInterest, 5),
            (TenantId, AssetCategory.AustralasianEquities, 45), (TenantId, AssetCategory.InternationalEquities, 30),
            (TenantId, AssetCategory.ListedProperty, 10)
        ]);
        mix.IsInEffect(DateOnly.MinValue).ShouldBeTrue();
    }

    [Test]
    public void ALaterRow_IsFromADayAfterToday()
    {
        From(Today.AddDays(1)).EffectiveFrom.ShouldBe(Today.AddDays(1));
        Should.Throw<DomainException>(() => From(Today)).Message.ShouldBe("EffectiveFrom must be after today (UTC).");
    }

    private static IEnumerable<IReadOnlyList<TargetMixRowInput>> NotAMix() =>
    [
        [],
        Rows((AssetCategory.Other, 99)),
        Rows((AssetCategory.Other, 60), (AssetCategory.ListedProperty, 41)),
        Rows((AssetCategory.Other, 50), (AssetCategory.Other, 50)),
        Rows((AssetCategory.Other, 100.5m), (AssetCategory.ListedProperty, -0.5m)),
        Rows((AssetCategory.Other, 99.5m), (AssetCategory.ListedProperty, 0.5m)),
        Rows((0, 100)),
        Rows(((AssetCategory)10, 100))
    ];

    [TestCaseSource(nameof(NotAMix))]
    public void RowsThatAreNoWholeMix_AreRefused(IReadOnlyList<TargetMixRowInput> rows)
    {
        FundTargetInvestmentMix.Refusal(rows).ShouldBe(RowsMessage);
        Should.Throw<DomainException>(() => FundTargetInvestmentMix.First(Fund(), rows, 41, Now)).Message.ShouldBe(RowsMessage);
    }

    /// <summary>Fund-limits R5: the six rows of its §1.1.</summary>
    [Test]
    public void ARowWithARange_IsALimit()
    {
        var mix = FundTargetInvestmentMix.First(
            Fund(),
            [
                new(AssetCategory.Other, 0, 0, 2), new(AssetCategory.CashAndCashEquivalents, 10, 5, 20), new(AssetCategory.InternationalFixedInterest, 5, 0, 10),
                new(AssetCategory.AustralasianEquities, 45, 35, 50), new(AssetCategory.InternationalEquities, 30, 20, 40), new(AssetCategory.ListedProperty, 10)
            ],
            41, Now);

        mix.Rows.Select(row => (row.Category, row.Percent, row.Min, row.Max)).ShouldBe(
        [
            (AssetCategory.CashAndCashEquivalents, 10, 5, 20), (AssetCategory.InternationalFixedInterest, 5, 0, 10),
            (AssetCategory.AustralasianEquities, 45, 35, 50), (AssetCategory.InternationalEquities, 30, 20, 40),
            (AssetCategory.ListedProperty, 10, null, null), (AssetCategory.Other, 0, 0, 2)
        ]);
        mix.Limits.Select(row => row.Category).ShouldBe(
        [
            AssetCategory.CashAndCashEquivalents, AssetCategory.InternationalFixedInterest, AssetCategory.AustralasianEquities,
            AssetCategory.InternationalEquities, AssetCategory.Other
        ]);
        (mix.Limits[2].Range, mix.Rows[4].Range).ShouldBe((new MixLimitRange(35, 50), null));
        First().Limits.ShouldBeEmpty();
    }

    [TestCase(100, 100, 100)]
    [TestCase(100, 0, 100)]
    public void APercentageOnAnEndOfItsRange_IsTaken(int percent, int min, int max) =>
        FundTargetInvestmentMix.Refusal([new(AssetCategory.Other, percent, min, max)]).ShouldBeNull();

    private static IEnumerable<TargetMixRowInput> NotARange() =>
    [
        new(AssetCategory.ListedProperty, 10, 5), new(AssetCategory.ListedProperty, 10, null, 15), new(AssetCategory.ListedProperty, 10, 11, 15),
        new(AssetCategory.ListedProperty, 10, 5, 9), new(AssetCategory.ListedProperty, 10, -1, 15), new(AssetCategory.ListedProperty, 10, 5, 101),
        new(AssetCategory.ListedProperty, 10, 5.5m, 15), new(AssetCategory.ListedProperty, 10, 5, 15.5m), new(AssetCategory.ListedProperty, 0)
    ];

    /// <summary>Fund-limits R5: both ends around the percentage, and a percentage of 0 only with a range.</summary>
    [TestCaseSource(nameof(NotARange))]
    public void ARowWithHalfARange_OrOneBesideItsPercentage_IsRefused(TargetMixRowInput row)
    {
        TargetMixRowInput[] rows = [new(AssetCategory.Other, 100 - row.Percent), row];

        FundTargetInvestmentMix.Refusal(rows).ShouldBe(RangeMessage);
        Should.Throw<DomainException>(() => FundTargetInvestmentMix.First(Fund(), rows, 41, Now)).Message.ShouldBe(RangeMessage);
    }

    /// <summary>Fund-limits R5: a pending row that is replaced has the ranges of the new rows only.</summary>
    [Test]
    public void AChange_ReplacesTheRanges()
    {
        var mix = FundTargetInvestmentMix.From(Fund(), July, [new(AssetCategory.CashAndCashEquivalents, 100, 90, 100)], 41, Today, Now);
        mix.Limits.Count.ShouldBe(1);

        mix.Change(July, [new(AssetCategory.CashAndCashEquivalents, 100)], Today);

        mix.Limits.ShouldBeEmpty();
        (mix.Rows.Single().Min, mix.Rows.Single().Max).ShouldBe((null, null));
    }

    /// <summary>R7: the latest row on or before the day, or the first row; none for a fund that has none.</summary>
    [Test]
    public void TheMixOfADay_IsTheLatestOnOrBeforeIt()
    {
        var (first, july, october) = (First(), From(July), From(new DateOnly(2028, 10, 1)));
        FundTargetInvestmentMix[] rows = [october, first, july];

        FundTargetInvestmentMix.On(rows, new DateOnly(2000, 1, 1)).ShouldBeSameAs(first);
        FundTargetInvestmentMix.On(rows, July.AddDays(-1)).ShouldBeSameAs(first);
        FundTargetInvestmentMix.On(rows, July).ShouldBeSameAs(july);
        FundTargetInvestmentMix.On(rows, new DateOnly(2030, 1, 1)).ShouldBeSameAs(october);
        FundTargetInvestmentMix.On([], July).ShouldBeNull();
    }

    [Test]
    public void APendingRow_IsReplaced()
    {
        var mix = From(July);
        var cash = mix.Rows[0];

        mix.Change(new DateOnly(2028, 8, 1), Example, Today);

        mix.EffectiveFrom.ShouldBe(new DateOnly(2028, 8, 1));
        mix.Rows.Select(row => row.Percent).ShouldBe([10, 5, 45, 30, 10]);
        mix.Rows[0].ShouldBeSameAs(cash);
        Should.Throw<DomainException>(() => mix.Change(Today, Example, Today)).Message.ShouldBe("EffectiveFrom must be after today (UTC).");
        Should.Throw<DomainException>(() => mix.Change(July, [], Today));
        (mix.EffectiveFrom, mix.Rows.Count).ShouldBe((new DateOnly(2028, 8, 1), 5));
    }

    [Test]
    public void ARowInEffect_NeverChanges()
    {
        Should.Throw<TargetInvestmentMixInEffectException>(() => First().Change(July, Example, Today));
        Should.Throw<TargetInvestmentMixInEffectException>(() => First().EnsurePending(Today));
        var mix = From(July);
        Should.NotThrow(() => mix.EnsurePending(July.AddDays(-1)));
        Should.Throw<TargetInvestmentMixInEffectException>(() => mix.EnsurePending(July));
        Should.Throw<TargetInvestmentMixInEffectException>(() => mix.Change(July.AddDays(5), Example, July));
    }
}
