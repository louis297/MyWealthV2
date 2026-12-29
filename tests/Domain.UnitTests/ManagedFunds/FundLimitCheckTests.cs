using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundLimitFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-limits R8 to R12 (docs/features/fund-limits.md): the check of a day, on §1.1.</summary>
public class FundLimitCheckTests
{
    private static (AssetCategory? Category, decimal? Measured, int? Min, int? Max, FundLimitStatus Status)[] MixLines(FundLimitCheck check) =>
        [.. check.Lines.Where(line => line.Kind == FundLimitKind.MixRange).Select(line => (line.Category, line.Measured, line.Min, line.Max, line.Status))];

    /// <summary>§1.1: the eight lines of 2028-05-08.</summary>
    [Test]
    public void TheCheckOfTheExample()
    {
        var check = Check(investors: Investors(399_868.21m, 100_000m, 100_000m, 100_000m, 40_000m, 30_000m, 20_000m, 12_000m, 10_531.79m), taxed: true);

        (check.TenantId, check.ManagedFundId, check.Date, check.ValuationRunId, check.CreatedAt, check.FundTargetInvestmentMixId, check.Complete)
            .ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId, FirstDay, RunId, At, 61, true));
        (check.UnitsOnIssue, check.InvestorCount, check.LargestInvestorPercent, check.InvestorsAtFivePercent, check.MixTotal, check.UnknownPercent)
            .ShouldBe((812_400m, 9, 49.2206m, 4, 872_640m, 0m));
        MixLines(check).ShouldBe(
        [
            (AssetCategory.CashAndCashEquivalents, 12.22m, 5, 20, FundLimitStatus.Inside),
            (AssetCategory.InternationalFixedInterest, 3.06m, 0, 10, FundLimitStatus.Inside),
            (AssetCategory.AustralasianEquities, 50.19m, 35, 50, FundLimitStatus.Outside),
            (AssetCategory.InternationalEquities, 24.85m, 20, 40, FundLimitStatus.Inside),
            (AssetCategory.ListedProperty, 9.68m, 5, 15, FundLimitStatus.Inside),
            (AssetCategory.Other, 0m, 0, 2, FundLimitStatus.Inside)
        ]);
        check.Lines.Skip(6).Select(line => (line.Kind, line.Category, line.Measured, line.Min, line.Max, line.Status)).ShouldBe(
        [
            (FundLimitKind.MinimumInvestors, null, 9m, 20, null, FundLimitStatus.Outside),
            (FundLimitKind.MaximumInvestorInterest, null, 49.2206m, null, 20, FundLimitStatus.Outside)
        ]);
        check.Lines.ShouldAllBe(line => line.TenantId == DealingFixtures.TenantId && line.Reason == null && line.Breach == null);
    }

    /// <summary>§1.1: the share of the shares on the days of the week.</summary>
    [TestCase(432_000, 100_000, 49.85, FundLimitStatus.Inside)]
    [TestCase(442_500, 100_000, 50.45, FundLimitStatus.Outside)]
    [TestCase(447_000, 100_000, 50.70, FundLimitStatus.Outside)]
    [TestCase(444_000, 100_000, 50.53, FundLimitStatus.Outside)]
    [TestCase(414_400, 129_600, 47.16, FundLimitStatus.Inside)]
    public void TheDaysOfTheWeek(decimal koru, decimal cash, decimal measured, FundLimitStatus status) =>
        MixLines(Check(mix: Mix(koru, cash))).ShouldContain((AssetCategory.AustralasianEquities, measured, 35, 50, status));

    /// <summary>R10: both ends of a range are inside it. The mix has 12.22% in cash and 9.68% in listed property.</summary>
    [Test]
    public void AMeasureOnAnEndOfItsRange_IsInside()
    {
        var all = FundAssetMix.Of(FundAssetFixtures.Assets([new FundAccountValue("NZD", 1m, 50m, [new(FundAssetFixtures.Koru.Id, 50m)])], [], FundAssetFixtures.Koru));

        MixLines(Check(mix: all, target: Target(new(AssetCategory.CashAndCashEquivalents, 40, 30, 50), new(AssetCategory.AustralasianEquities, 60, 50, 70))))
            .Select(line => (line.Measured, line.Status)).ShouldBe([(50m, FundLimitStatus.Inside), (50m, FundLimitStatus.Inside)]);
        MixLines(Check(mix: all, target: Target(new(AssetCategory.CashAndCashEquivalents, 40, 30, 49), new(AssetCategory.AustralasianEquities, 60, 51, 70))))
            .Select(line => line.Status).ShouldBe([FundLimitStatus.Outside, FundLimitStatus.Outside]);
    }

    /// <summary>R10: a row with no range has no line, and a category that the mix does not have reads 0.</summary>
    [Test]
    public void OnlyARowWithARange_HasALine()
    {
        var target = Target(new(AssetCategory.Commodities, 20, 10, 30), new(AssetCategory.CashAndCashEquivalents, 80));

        MixLines(Check(target: target)).ShouldBe([(AssetCategory.Commodities, 0m, 10, 30, FundLimitStatus.Outside)]);
    }

    /// <summary>R10: a share of a wrong whole is no share.</summary>
    [Test]
    public void AnIncompleteValuation_AndAFundWithNoAssets_AreNotChecked()
    {
        var incomplete = Check(complete: false, taxed: true);
        incomplete.Lines.Take(6).ShouldAllBe(line =>
            line.Status == FundLimitStatus.NotChecked && line.Measured == null && line.Reason == FundLimitReason.ValuationIncomplete);
        incomplete.Lines.Skip(6).ShouldAllBe(line => line.Status == FundLimitStatus.Inside);
        (incomplete.Complete, incomplete.MixTotal, incomplete.UnknownPercent, incomplete.FundTargetInvestmentMixId).ShouldBe((false, null, null, 61));

        var empty = Check(mix: EmptyMix());
        empty.Lines.Count.ShouldBe(6);
        empty.Lines.ShouldAllBe(line => line.Status == FundLimitStatus.NotChecked && line.Measured == null && line.Reason == FundLimitReason.NoAssets);
        (empty.Complete, empty.MixTotal, empty.UnknownPercent).ShouldBe((false, 0m, null));
    }

    /// <summary>R12: what nobody categorised is in no line, and the check says how much it is.</summary>
    [Test]
    public void WhatNobodyCategorised_IsInTheCheckOnly()
    {
        var check = Check(mix: FundAssetMix.Of(FundAssetFixtures.Example()));

        check.UnknownPercent.ShouldBe(1.98m);
        check.Lines.Count.ShouldBe(6);
        check.Complete.ShouldBeTrue();
    }

    /// <summary>R8, R11: a fund with no range and no tax has a check with its figures and no line.</summary>
    [Test]
    public void AFundWithNoLimit_HasACheckWithNoLine()
    {
        var plain = Target(new TargetMixRowInput(AssetCategory.Other, 100));

        foreach (var check in new[]
                 {
                     Check(target: plain), FundLimitCheck.Of(Fund, Valuation(FirstDay), plain, null, Many(), false, RunId, At),
                     FundLimitCheck.Of(Fund, Valuation(FirstDay, complete: false), null, null, Many(), false, RunId, At)
                 })
        {
            check.Lines.ShouldBeEmpty();
            (check.Complete, check.MixTotal, check.UnknownPercent, check.InvestorCount, check.LargestInvestorPercent, check.InvestorsAtFivePercent)
                .ShouldBe((true, null, null, 25, 4m, 0));
        }

        FundLimitCheck.Of(Fund, Valuation(FirstDay), null, null, Many(), false, RunId, At).FundTargetInvestmentMixId.ShouldBeNull();
    }

    /// <summary>R11: compared without rounding, and 0 investors with no unit on issue.</summary>
    [Test]
    public void TheInvestorLines_AtTheirBounds()
    {
        InvestorLines(Investors([.. Enumerable.Repeat(100m, 20)])).ShouldBe([(20m, FundLimitStatus.Inside, null), (5m, FundLimitStatus.Inside, null)]);
        InvestorLines(Investors([.. Enumerable.Repeat(100m, 19)]))[0].ShouldBe((19m, FundLimitStatus.Outside, null));
        InvestorLines(Investors(20m, 20m, 20m, 20m, 20m))[1].ShouldBe((20m, FundLimitStatus.Inside, null));
        InvestorLines(Investors(200_000.4m, 199_999.9m, 199_999.9m, 199_999.9m, 199_999.9m))[1].ShouldBe((20m, FundLimitStatus.Outside, null));
        InvestorLines(Investors()).ShouldBe([(0m, FundLimitStatus.Outside, null), (null, FundLimitStatus.NotChecked, FundLimitReason.NoUnits)]);
        Check(investors: Investors(), taxed: true).Complete.ShouldBeFalse();

        static (decimal?, FundLimitStatus, FundLimitReason?)[] InvestorLines(FundInvestorCount investors) =>
            [.. Check(investors: investors, taxed: true).Lines.Skip(6).Select(line => (line.Measured, line.Status, line.Reason))];
    }

    [Test]
    public void ACheck_IsMadeOfWhatTheFundHas()
    {
        var other = DealingFixtures.Fund(id: 4);

        Should.Throw<DomainException>(() => FundLimitCheck.Of(other, Valuation(FirstDay), null, null, Many(), false, RunId, At));
        Should.Throw<DomainException>(() => FundLimitCheck.Of(Fund, Valuation(FirstDay), FundTargetInvestmentMix.First(
            other, [new(AssetCategory.Other, 100)], 41, At), null, Many(), false, RunId, At));
        Should.Throw<DomainException>(() => FundLimitCheck.Of(Fund, Valuation(FirstDay), Target(), null, Many(), false, RunId, At));
    }
}
