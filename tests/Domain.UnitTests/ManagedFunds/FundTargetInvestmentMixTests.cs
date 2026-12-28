using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Instruments;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R7, R8 (docs/features/fund-update.md): the rows of a target investment mix, the mix of a day, and a mix in
/// effect.</summary>
public class FundTargetInvestmentMixTests
{
    private static readonly DateOnly Today = new(2028, 3, 20);
    private static readonly DateTimeOffset Now = new(2028, 3, 20, 1, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly July = new(2028, 7, 1);

    private static IReadOnlyList<AssetCategoryInput> Rows(params (AssetCategory Category, decimal Percent)[] rows) =>
        [.. rows.Select(row => new AssetCategoryInput(row.Category, row.Percent))];

    /// <summary>The first row of §1.1, not in the order of the categories.</summary>
    private static readonly IReadOnlyList<AssetCategoryInput> Example = Rows(
        (AssetCategory.ListedProperty, 10), (AssetCategory.CashAndCashEquivalents, 10), (AssetCategory.InternationalFixedInterest, 5),
        (AssetCategory.AustralasianEquities, 45), (AssetCategory.InternationalEquities, 30));

    private static readonly IReadOnlyList<AssetCategoryInput> AllCash = Rows((AssetCategory.CashAndCashEquivalents, 100));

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

    private static IEnumerable<IReadOnlyList<AssetCategoryInput>> NotAMix() =>
    [
        [],
        Rows((AssetCategory.Other, 99)),
        Rows((AssetCategory.Other, 60), (AssetCategory.ListedProperty, 41)),
        Rows((AssetCategory.Other, 50), (AssetCategory.Other, 50)),
        Rows((AssetCategory.Other, 100), (AssetCategory.ListedProperty, 0)),
        Rows((AssetCategory.Other, 99.5m), (AssetCategory.ListedProperty, 0.5m)),
        Rows((0, 100)),
        Rows(((AssetCategory)10, 100))
    ];

    [TestCaseSource(nameof(NotAMix))]
    public void RowsThatAreNoWholeMix_AreRefused(IReadOnlyList<AssetCategoryInput> rows)
    {
        FundTargetInvestmentMix.AreRows(rows).ShouldBeFalse();
        Should.Throw<DomainException>(() => FundTargetInvestmentMix.First(Fund(), rows, 41, Now)).Message.ShouldBe(
            "Rows must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.");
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
