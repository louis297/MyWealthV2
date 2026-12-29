using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundLimitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-limits R8 to R16 (docs/features/fund-limits.md): the last step of a valuation run for a fund, on the week of §1.1.</summary>
[Parallelizable]
public class FundLimitStepTests : TestBase
{
    private static (int Checks, int Opened, int Ended, int Failed) Counts(ValuationRun run) =>
        (run.FundLimitChecks, run.FundLimitBreachesOpened, run.FundLimitBreachesEnded, run.FundsFailed);

    private static async Task<FundLimitBreach> SharesAsync(FundLimitWorld world) =>
        (await FundLimitDb.BreachesAsync(world.FundId)).Where(row => row.Category == AssetCategory.AustralasianEquities).ShouldHaveSingleItem();

    /// <summary>R8, R13, R14: one check for each day that is dealt, whether or not the income of the fund waits, and none twice.</summary>
    [Test]
    public async Task ARun_ChecksEachDayOnce()
    {
        var world = await CreateAsync();

        var run = await world.RunAsync(Wednesday);

        Counts(run).ShouldBe((5, 3, 0, 0));
        run.FundsIncomeWaiting.ShouldBe(1);
        (await FundLimitDb.CheckedThroughAsync(world.FundId)).ShouldBe(Wednesday);
        var checks = await FundLimitDb.ChecksAsync(world.FundId);
        checks.Select(row => (row.Date, row.Lines.Count, row.MixTotal, Outside: row.Lines.Count(line => line.Status == FundLimitStatus.Outside))).ShouldBe(
        [
            (Friday, 6, 866_640m, 0), (Friday.AddDays(1), 6, 866_640m, 0), (Sunday, 6, 866_640m, 0), (Monday, 8, 872_640m, 3), (Tuesday, 8, 877_140m, 3),
            (Wednesday, 8, 881_640m, 3)
        ]);
        (checks[0].Complete, checks[0].UnitsOnIssue, checks[0].InvestorCount, checks[0].LargestInvestorPercent).ShouldBe((true, 0m, 0, null));
        checks[1..].ShouldAllBe(row => row.Complete && row.ValuationRunId == run.Id && row.TenantId == world.TenantId && row.UnknownPercent == 0m
                                  && row.UnitsOnIssue == 812_400m && row.InvestorCount == 2 && row.LargestInvestorPercent == 56.9178m && row.InvestorsAtFivePercent == 2);
        checks[3].Lines.Select(line => (line.Category, line.Measured, line.Status)).ShouldBe(
        [
            (AssetCategory.CashAndCashEquivalents, 12.22m, FundLimitStatus.Inside), (AssetCategory.InternationalFixedInterest, 3.06m, FundLimitStatus.Inside),
            (AssetCategory.AustralasianEquities, 50.19m, FundLimitStatus.Outside), (AssetCategory.InternationalEquities, 24.85m, FundLimitStatus.Inside),
            (AssetCategory.ListedProperty, 9.68m, FundLimitStatus.Inside), (AssetCategory.Other, 0m, FundLimitStatus.Inside),
            (null, 2m, FundLimitStatus.Outside), (null, 56.9178m, FundLimitStatus.Outside)
        ]);

        Counts(await world.RunAsync(Wednesday)).ShouldBe((0, 0, 0, 0));
        (await FundLimitDb.ChecksAsync(world.FundId)).Count.ShouldBe(6);
    }

    /// <summary>§1.1, R15, R16: the breach opens in one run and ends in the next.</summary>
    [Test]
    public async Task TheBreachOfTheExample_OpensAndEndsOverTwoRuns()
    {
        var world = await CreateAsync();
        await world.RunAsync(Wednesday);

        var open = await SharesAsync(world);
        (open.Status, open.Source, open.Kind, open.FirstDay, open.LastDay, open.FirstMeasured, open.LastMeasured, open.PeakMeasured, open.Min, open.Max).ShouldBe(
            (LimitBreachStatus.Open, LimitBreachSource.Measured, FundLimitKind.MixRange, Monday, Wednesday, 50.19m, 50.70m, 50.70m, 35, 50));
        open.NetAssetValueOnFirstDay.ShouldBe((await FundValuationDb.StoredAsync(world.FundId)).Single(row => row.Date == Monday).NetAssetValue);

        await world.SellAsync();
        Counts(await world.RunAsync(NextFriday)).ShouldBe((2, 0, 1, 0));

        var ended = await SharesAsync(world);
        (ended.Id, ended.Status, ended.EndReason, ended.FirstDay, ended.LastDay, ended.LastMeasured, ended.PeakMeasured, ended.FoundAt).ShouldBe(
            (open.Id, LimitBreachStatus.Ended, LimitBreachEndReason.BackInside, Monday, Thursday, 50.53m, 50.70m, open.FoundAt));
        var lines = (await FundLimitDb.ChecksAsync(world.FundId)).Select(row => row.Lines.Single(line => line.Category == AssetCategory.AustralasianEquities));
        lines.Select(line => (line.Measured, line.FundLimitBreachId)).ShouldBe(
        [
            (49.85m, null), (49.85m, null), (49.85m, null), (50.19m, open.Id), (50.45m, open.Id), (50.70m, open.Id), (50.53m, open.Id), (47.16m, null)
        ]);
        (await FundLimitDb.BreachesAsync(world.FundId)).Where(row => row.Group == FundLimitGroup.PieRequirement)
            .Select(row => (row.Kind, row.Status, row.FirstDay, row.LastDay)).ShouldBe(
            [
                (FundLimitKind.MinimumInvestors, LimitBreachStatus.Open, Monday, NextFriday),
                (FundLimitKind.MaximumInvestorInterest, LimitBreachStatus.Open, Monday, NextFriday)
            ]);
    }

    /// <summary>R8: a fund with a unit and no limit has checks with no line, and a fund with no unit has none.</summary>
    [Test]
    public async Task AFundWithNoUnit_IsSkipped()
    {
        var world = await CreateAsync(taxed: false, ranges: false);
        var bare = await FundHttp.OpenAsync(world.Admin, "Second Fund");
        await FundValuationDb.StartOnAsync(bare, Friday);
        await FundValuationDb.AddAccountAsync(bare, "NZD", Friday, 1_000m);

        var run = await world.RunAsync(Monday);

        Counts(run).ShouldBe((3, 0, 0, 0));
        (run.FundsProcessed, run.FundDaysValued).ShouldBe((2, 7));
        var checks = await FundLimitDb.ChecksAsync(world.FundId);
        checks.Select(row => row.InvestorCount).ShouldBe([0, 2, 2, 2]);
        checks.ShouldAllBe(row =>
            row.Lines.Count == 0 && row.Complete && row.MixTotal == null && row.FundTargetInvestmentMixId == null);
        (await FundLimitDb.ChecksAsync(bare)).ShouldBeEmpty();
        (await FundLimitDb.CheckedThroughAsync(bare)).ShouldBeNull();
    }

    /// <summary>R14: a price that is held stops the next day of the fund, and the days that are dealt are checked.</summary>
    [Test]
    public async Task AFundWhosePriceIsHeld_IsCheckedThroughTheDayItIsDealtFor()
    {
        var world = await CreateAsync();
        await world.ChangeAsync(Tuesday, 400_000m);

        var run = await world.RunAsync(Thursday);

        (run.UnitPricesHeld, run.FundsWaiting).ShouldBe((1, 1));
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Tuesday, Monday, Monday));
        Counts(run).ShouldBe((3, 3, 0, 0));
        (await FundLimitDb.CheckedThroughAsync(world.FundId)).ShouldBe(Monday);
    }

    /// <summary>R8, R9: a stored check is kept as written; the next day reads what the firm says now.</summary>
    [Test]
    public async Task ANewAssetCategory_ChangesNoStoredCheck()
    {
        var world = await CreateAsync();
        await world.RunAsync(Monday);
        var stored = await FundLimitDb.ChecksAsync(world.FundId);
        stored.Count.ShouldBe(4);
        var before = stored[3];

        await FundUpdateWorld.CategoriseAsync(world.Newco);
        await world.RunAsync(Tuesday);

        var checks = await FundLimitDb.ChecksAsync(world.FundId);
        (checks[3].UnknownPercent, checks[3].CreatedAt).ShouldBe((0m, before.CreatedAt));
        checks[3].Lines.Select(line => (line.Id, line.Measured)).ShouldBe(before.Lines.Select(line => (line.Id, line.Measured)));
        checks[4].UnknownPercent.ShouldBe(1.92m);
        checks[4].Lines[3].Measured.ShouldBe(22.81m);
    }

    /// <summary>R13: a day that fails is rolled back with its breaches, and the next run starts there. No other step is held.</summary>
    [Test]
    public async Task ADayThatFails_IsCheckedByTheNextRun()
    {
        var world = await CreateAsync();

        var failed = await FundTaxDb.RunFailingAsync(world.TenantId, Tuesday, entity => entity is FundLimitBreach);

        Counts(failed).ShouldBe((2, 0, 0, 1));
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Tuesday, Tuesday, Tuesday));
        (await FundLimitDb.CheckedThroughAsync(world.FundId)).ShouldBe(Sunday);
        (await FundLimitDb.BreachesAsync(world.FundId)).ShouldBeEmpty();
        Counts(await world.RunAsync(Tuesday)).ShouldBe((2, 3, 0, 0));
    }

    /// <summary>R14: an order that takes a category further outside its range is placed as any other.</summary>
    [Test]
    public async Task AnOrderOfAFundOutsideItsRange_IsPlaced()
    {
        var world = await CreateAsync();
        await world.RunAsync(Wednesday);
        (await SharesAsync(world)).Status.ShouldBe(LimitBreachStatus.Open);
        await ValuationHttp.AddPriceAsync(world.Koru, "NZD", FundChargeHttp.Today, 14.90m);

        (await OrderHttp.PlaceAsync(world.Admin, world.Nzd, world.Koru, "Buy", 100m)).ShouldNotBe(Guid.Empty);
    }

    /// <summary>A Tenant's run checks its own funds.</summary>
    [Test]
    public async Task AnotherTenant_HasItsOwnChecks()
    {
        var world = await CreateAsync();
        var south = await CreateAsync("South Advisory", "south-advisory");

        await world.RunAsync(Monday);

        (await FundLimitDb.ChecksAsync(world.FundId)).Count.ShouldBe(4);
        (await FundLimitDb.ChecksAsync(south.FundId)).Select(row => row.Date).ShouldBe([Friday]);
        (await FundLimitDb.BreachesAsync(south.FundId)).ShouldBeEmpty();
    }
}
