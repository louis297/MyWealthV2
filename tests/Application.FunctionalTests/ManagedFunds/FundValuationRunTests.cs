using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundValuationDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationRunDb;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund valuation R5 to R9 and R15 to R24 (docs/features/fund-valuation.md): the second step of the valuation run
/// stores the net asset value of each managed fund for each day, once, in order, and never again.</summary>
[Parallelizable]
public class FundValuationRunTests : TestBase
{
    /// <summary>Ten days back, so that a Saturday and a Sunday are always among the days.</summary>
    private static DateOnly Start => Last.AddDays(-9);

    private static async Task<FundWorld> CreateAsync()
    {
        var world = await FundWorld.CreateAsync("NZD", "USD");
        await StartOnAsync(world.FundId, Start);
        return world;
    }

    /// <summary>A count of a run item; none when the item has no such field.</summary>
    private static int? Count(JsonElement run, string field) => run.TryGetProperty(field, out var count) ? count.GetInt32() : null;

    [Test]
    public async Task ARun_StoresEveryDay_FromTheStartDayThroughTheLastFinalDay_WithALinePerAccountOfTheDay()
    {
        var world = await CreateAsync();
        // The NZD account is older than the fund: its days before the start day are not read (R5).
        var nzd = await AddAccountAsync(world.FundId, "NZD", Start.AddDays(-2), 606_000m);
        var usd = await AddAccountAsync(world.FundId, "USD", Start.AddDays(3), 249_300m);
        for (var day = Start; day <= Last; day = day.AddDays(1))
        {
            await ValuationHttp.AddRateAsync("USD", "NZD", day, 1.6537m);
        }

        var run = await RunAsync(world.Tenant.Id, Last);

        Counts(run).ShouldBe((1, 0, 0, 10, 0));
        var stored = await FundValuationDb.StoredAsync(world.FundId);
        stored.Select(row => row.Date).ShouldBe(Days(Start, Last));
        stored.Select(row => row.Date.DayOfWeek).ShouldContain(DayOfWeek.Saturday);
        stored.ShouldAllBe(row => row.BaseCurrency == "NZD" && row.ValuationRunId == run.Id && row.TenantId == world.Tenant.Id && row.Complete);
        stored.Select(row => row.NetAssetValue).ShouldBe([.. Enumerable.Repeat(606_000m, 3), .. Enumerable.Repeat(1_018_267.41m, 7)]);
        stored.Select(row => row.Lines.Count).ShouldBe([1, 1, 1, 2, 2, 2, 2, 2, 2, 2]);
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Last);

        // Each line names the stored valuation it read, and the rate row it used.
        var last = stored[^1];
        (last.Assets, last.Liabilities, last.IncompleteLines).ShouldBe((1_018_267.41m, 0m, 0));
        var accounts = new[] { (await FundAccountHttp.FindAsync(nzd)).Id, (await FundAccountHttp.FindAsync(usd)).Id };
        var valuations = new[] { (await ValuationRunDb.StoredAsync(nzd))[^1], (await ValuationRunDb.StoredAsync(usd))[^1] };
        last.Lines.Select(line => (line.Kind, line.AccountId, line.StoredValuationId, line.CorporateActionEntitlementId, line.Currency, line.Amount))
            .ShouldBe([
                (FundValuationLineKind.Account, accounts[0], valuations[0].Id, null, "NZD", 606_000m),
                (FundValuationLineKind.Account, accounts[1], valuations[1].Id, null, "USD", 249_300m)
            ]);
        last.Lines.Select(line => (line.Status, line.FxRate, line.FxDate, line.FxSource, line.Value))
            .ShouldBe([
                (FundValuationLineStatus.Counted, null, null, null, 606_000m),
                (FundValuationLineStatus.Counted, 1.6537m, Last, "Frankfurter", 412_267.41m)
            ]);
    }

    /// <summary>R5: a day on which the fund has no account yet has no line, assets of 0, and is complete.</summary>
    [Test]
    public async Task ADayBeforeTheFirstAccount_IsStored_WithNoLine()
    {
        var world = await CreateAsync();
        await AddAccountAsync(world.FundId, "NZD", Last, 50m);

        Counts(await RunAsync(world.Tenant.Id, Last)).ShouldBe((1, 0, 0, 10, 0));

        var stored = await FundValuationDb.StoredAsync(world.FundId);
        stored.SkipLast(1).ShouldAllBe(row => row.Lines.Count == 0 && row.Assets == 0m && row.NetAssetValue == 0m && row.Complete);
        (stored[^1].Lines.Count, stored[^1].NetAssetValue).ShouldBe((1, 50m));
    }

    /// <summary>R5: a Closed fund and its Closed account are valued on, and the fund has no gap when it is reopened.</summary>
    [Test]
    public async Task AClosedFund_IsValued()
    {
        var world = await CreateAsync();
        var account = await FundHttp.InsertAccountAsync(world.FundId, "NZD", AccountStatus.Closed);
        await SetCreatedAsync(account, Start);
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Counts(await RunAsync(world.Tenant.Id, Last)).ShouldBe((1, 0, 0, 10, 0));

        (await FundValuationDb.StoredAsync(world.FundId)).ShouldAllBe(row => row.Lines.Count == 1 && row.NetAssetValue == 0m && row.Complete);
    }

    /// <summary>R24: a fund whose start day is still ahead has nothing to value.</summary>
    [Test]
    public async Task AFundThatHasNotStarted_IsLeftAsItIs()
    {
        var world = await FundWorld.CreateAsync("NZD");
        await AddAccountAsync(world.FundId, "NZD", Start, 50m);

        var run = await RunAsync(world.Tenant.Id, Last);

        run.AccountsProcessed.ShouldBe(1);
        Counts(run).ShouldBe((0, 0, 0, 0, 0));
        (await FundValuationDb.StoredAsync(world.FundId)).ShouldBeEmpty();
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBeNull();
    }

    /// <summary>R12, R14, R15, R20: each day has the rate row of the day, not older than 4 days, and a row inserted later
    /// changes no stored day.</summary>
    [Test]
    public async Task ALine_IsFoldedAtTheRowOfTheDay_AndARowInsertedLater_ChangesNoStoredDay()
    {
        var world = await CreateAsync();
        await AddAccountAsync(world.FundId, "NZD", Start, 1_000m);
        await AddAccountAsync(world.FundId, "USD", Start, 100m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Start.AddDays(1), 1.50m);

        Counts(await RunAsync(world.Tenant.Id, Last)).ShouldBe((1, 0, 0, 10, 5));

        var stored = await FundValuationDb.StoredAsync(world.FundId);
        FundValuationLineStatus[] expected =
        [
            FundValuationLineStatus.NoRate, .. Enumerable.Repeat(FundValuationLineStatus.Counted, 5),
            .. Enumerable.Repeat(FundValuationLineStatus.StaleRate, 4)
        ];
        stored.Select(row => row.Lines[1].Status).ShouldBe(expected);
        foreach (var (row, status) in stored.Zip(expected))
        {
            var counted = status == FundValuationLineStatus.Counted;
            (row.NetAssetValue, row.Complete, row.IncompleteLines).ShouldBe((counted ? 1_150m : 1_000m, counted, counted ? 0 : 1));
            (row.Lines[1].Value, row.Lines[1].FxDate)
                .ShouldBe((counted ? 150m : null, status == FundValuationLineStatus.NoRate ? null : Start.AddDays(1)));
        }

        for (var day = Start; day <= Last; day = day.AddDays(1))
        {
            await ValuationHttp.AddRateAsync("USD", "NZD", day, 1.60m);
        }

        Counts(await RunAsync(world.Tenant.Id, Last)).ShouldBe((0, 0, 0, 0, 0));
        (await FundValuationDb.StoredAsync(world.FundId)).Select(row => (row.Id, row.NetAssetValue, row.Complete))
            .ShouldBe(stored.Select(row => (row.Id, row.NetAssetValue, row.Complete)));
    }

    /// <summary>R12 (closed-day-market-data R5): on a closed day of the Tenant a rate row that is late is not read.</summary>
    [Test]
    public async Task OnAClosedDay_ALateRateRow_IsNotRead()
    {
        var world = await CreateAsync();
        await AddAccountAsync(world.FundId, "USD", Start, 100m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Start, 1.50m, At(Start.AddDays(1)));
        await PeriodCloseHttp.CloseAsync(world.Admin, Start.AddDays(1).ToString("yyyy-MM-dd"));
        await ValuationHttp.AddRateAsync("USD", "NZD", Start.AddDays(1), 1.60m);

        await RunAsync(world.Tenant.Id, Start.AddDays(2));

        (await FundValuationDb.StoredAsync(world.FundId)).Select(row => row.NetAssetValue).ShouldBe([150m, 150m, 160m]);
    }

    /// <summary>R14, R15: a stored valuation that left a holding out makes the day incomplete; the day is stored, and a price
    /// that comes later does not work it out again.</summary>
    [Test]
    public async Task AnIncompleteAccountDay_IsStoredWithItsMark_AndNeverWorkedOutAgain()
    {
        var world = await CreateAsync();
        var account = await AddAccountAsync(world.FundId, "NZD", Start, 1_000m);
        var instrument = await CustodialHttp.CreateInstrumentAsync(world.Admin, "NEWCO", "NZD", price: null);
        await LedgerChecks.PostedBeforeTheEntryCheck.InsertSecurityAsync(
            account, "StockIn", instrument, 100m, At(Last.AddDays(-1)).ToString("O"), cost: 1_000m);

        Counts(await RunAsync(world.Tenant.Id, Last)).ShouldBe((1, 0, 0, 10, 2));

        var stored = await FundValuationDb.StoredAsync(world.FundId);
        stored.Select(row => (row.Complete, row.IncompleteLines)).ShouldBe(
            [.. Enumerable.Repeat((true, 0), 8), .. Enumerable.Repeat((false, 1), 2)]);
        stored.ShouldAllBe(row => row.NetAssetValue == 1_000m && row.Lines[0].Status == FundValuationLineStatus.Counted);
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Last);

        await ValuationHttp.AddPriceAsync(instrument, "NZD", Last.AddDays(-1), 20m);
        Counts(await RunAsync(world.Tenant.Id, Last)).ShouldBe((0, 0, 0, 0, 0));
        (await FundValuationDb.StoredAsync(world.FundId))[^1].ShouldSatisfyAllConditions(
            row => row.NetAssetValue.ShouldBe(1_000m), row => row.Complete.ShouldBeFalse());
    }

    /// <summary>R16: a fund waits at the first day for which an expected account has no stored valuation; the next run takes
    /// it up there. A waiting fund is not a failed one.</summary>
    [Test]
    public async Task AFund_WaitsForAnAccountWithNoStoredValuation_AndTheNextRunCatchesUp()
    {
        var world = await CreateAsync();
        await AddAccountAsync(world.FundId, "NZD", Start, 1_000m);
        var usd = await AddAccountAsync(world.FundId, "USD", Start.AddDays(4));

        var waiting = await RunFailingAsync(world.Tenant.Id, Last, usd);

        (waiting.AccountsProcessed, waiting.AccountsFailed).ShouldBe((2, 1));
        Counts(waiting).ShouldBe((1, 0, 1, 4, 0));
        (await FundValuationDb.StoredAsync(world.FundId)).Select(row => row.Date).ShouldBe(Days(Start, Start.AddDays(3)));
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Start.AddDays(3));

        // It still waits, and stores nothing; then the account is valued, and the fund with it.
        Counts(await RunFailingAsync(world.Tenant.Id, Last, usd)).ShouldBe((1, 0, 1, 0, 0));
        var next = await RunAsync(world.Tenant.Id, Last);
        Counts(next).ShouldBe((1, 0, 0, 6, 0));
        var stored = await FundValuationDb.StoredAsync(world.FundId);
        stored.Select(row => row.Date).ShouldBe(Days(Start, Last));
        stored.Select(row => row.ValuationRunId).ShouldBe([.. Enumerable.Repeat(waiting.Id, 4), .. Enumerable.Repeat(next.Id, 6)]);
    }

    /// <summary>R21: a failure rolls its day back and stops that fund; the next fund is valued, and the next run starts at the
    /// failed day.</summary>
    [Test]
    public async Task AFailure_StopsThatFundAtTheDay_AndNotTheNextFund()
    {
        var world = await CreateAsync();
        await AddAccountAsync(world.FundId, "USD", Start, 100m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Last.AddDays(-4), 1.50m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Start, 1.50m);
        var second = (await FundOutsideHttp.InsertFundAsync(world.Tenant.Id, "South Fund", "NZD")).PublicId;
        await StartOnAsync(second, Start);
        await AddAccountAsync(second, "NZD", Start, 70m);

        var failed = await FundValuationDb.RunFailingAsync(world.Tenant.Id, Last, "USD", Start.AddDays(2));

        failed.AccountsFailed.ShouldBe(0);
        Counts(failed).ShouldBe((2, 1, 0, 12, 0));
        (await FundValuationDb.StoredAsync(world.FundId)).Select(row => row.Date).ShouldBe([Start, Start.AddDays(1)]);
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Start.AddDays(1));
        (await FundValuationDb.StoredAsync(second)).Count.ShouldBe(10);

        Counts(await RunAsync(world.Tenant.Id, Last)).ShouldBe((1, 0, 0, 8, 0));
        (await FundValuationDb.StoredAsync(world.FundId)).Select(row => row.Date).ShouldBe(Days(Start, Last));
    }

    /// <summary>R18: two manual runs of a Tenant at the same time store each day once.</summary>
    [Test]
    public async Task TwoRunsAtTheSameTime_StoreEachDayOnce()
    {
        var world = await CreateAsync();
        await AddAccountAsync(world.FundId, "NZD", Start, 1_000m);

        var ids = await Task.WhenAll(
            ValuationRunHttp.StartRunAsync(world.Tenant.PublicId, Last), ValuationRunHttp.StartRunAsync(world.Tenant.PublicId, Last));

        var items = await Task.WhenAll(ids.Select(id => ValuationRunHttp.GetAsync(world.System, $"{ValuationRunHttp.Runs}/{id}")));
        items.Sum(item => Count(item, "fundDaysValued")).ShouldBe(10);
        items.ShouldAllBe(item => Count(item, "fundsFailed") == 0 && Count(item, "fundsWaiting") == 0);
        (await FundValuationDb.StoredAsync(world.FundId)).Select(row => row.Date).ShouldBe(Days(Start, Last));
    }

    /// <summary>R22: the manual run answers with the five counts; the funds of another Tenant are left as they are.</summary>
    [Test]
    public async Task AManualRun_CountsTheFunds_OfItsOwnTenantOnly()
    {
        var world = await CreateAsync();
        await AddAccountAsync(world.FundId, "NZD", Start, 1_000m);
        await AddAccountAsync(world.FundId, "USD", Last, 10m);
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        await StartOnAsync(south.FundId, Start);

        var id = await ValuationRunHttp.StartRunAsync(world.Tenant.PublicId, Last);

        var item = await ValuationRunHttp.GetAsync(world.Admin, $"{ValuationRunHttp.Runs}/{id}");
        new[] { "fundsProcessed", "fundsFailed", "fundsWaiting", "fundDaysValued", "fundDaysIncomplete" }
            .Select(field => Count(item, field)).ShouldBe([1, 0, 0, 10, 1]);
        (await FundValuationDb.StoredAsync(south.FundId)).ShouldBeEmpty();
        (await FundValuationDb.ValuedThroughAsync(south.FundId)).ShouldBeNull();
    }

    /// <summary>R7: an account of a Customer of the Tenant is in no fund valuation.</summary>
    [Test]
    public async Task TheAccountOfACustomer_IsNoLineOfAFund()
    {
        var world = await CreateAsync();
        await AddAccountAsync(world.FundId, "NZD", Start, 1_000m);
        var ned = await InterestHttp.OpenCustodialAsync(world.Tenant.Id, world.Admin, world.People.Customer.PublicId);
        await SetCreatedAsync(ned, Start);
        await FundAccountHttp.AddCashAsync(ned, 9_999m, At(Start));

        (await RunAsync(world.Tenant.Id, Last)).AccountsProcessed.ShouldBe(2);

        (await FundValuationDb.StoredAsync(world.FundId)).ShouldAllBe(row => row.Lines.Count == 1 && row.NetAssetValue == 1_000m);
    }
}
