using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionFeedHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundValuationDb;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund valuation R10, R11 (docs/features/fund-valuation.md): a dividend held by a fund is a line of its fund
/// valuation from the ex day until its <c>Dividend</c> is booked, so that it is counted once on every day.</summary>
[Parallelizable]
public class FundValuationDividendTests : TestBase
{
    private const decimal Cash = 50_000m;
    private const decimal Shares = 1_000m;
    private const decimal Price = 20m;

    private static DateOnly Start => Last.AddDays(-9);

    /// <summary>A fund with 50,000.00 USD and 1,000 <c>ACME.SIM</c> at 20.00 from its start day, 70,000.00 USD in all; Ned
    /// holds 100 shares and Olga 10.</summary>
    private sealed record World(FundWorld Funds, Holders Holders, Guid Account)
    {
        public Task<ValuationRun> RunAsync(DateOnly? through = null) => ValuationRunDb.RunAsync(Funds.Tenant.Id, through ?? Last);

        public Task<List<FundValuation>> StoredAsync() => FundValuationDb.StoredAsync(Funds.FundId);
    }

    private static async Task<World> CreateAsync(string baseCurrency = "USD")
    {
        var funds = await FundWorld.CreateAsync(baseCurrency == "USD" ? ["USD"] : [baseCurrency, "USD"]);
        await StartOnAsync(funds.FundId, Start);
        var holders = await CorporateActionHttp.HoldersAsync(funds.People, "ACME.SIM");
        for (var day = Start; day <= Last; day = day.AddDays(1))
        {
            await ValuationHttp.AddPriceAsync(holders.InstrumentId, "USD", day, Price);
        }

        var account = await AddAccountAsync(funds.FundId, "USD", Start, Cash);
        await PostedBeforeTheEntryCheck.InsertSecurityAsync(
            account, "StockIn", holders.InstrumentId, Shares, At(Start).ToString("O"), cost: Shares * 18m);
        return new World(funds, holders, account);
    }

    private static async Task<T> InDbAsync<T>(Func<ApplicationDbContext, Task<T>> work)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private static List<FundValuationLine> Dividends(FundValuation valuation) =>
        valuation.Lines.Where(line => line.Kind == FundValuationLineKind.DividendReceivable).ToList();

    /// <summary>The whole way of a dividend from the feed: effective, paid by the fund's custodian, booked. The two instants
    /// are then moved into the past, because no run values a day that is not final.</summary>
    [TestCase(DividendTaxSource.Foreign, 1.00, 0, 15, 850.00)]
    [TestCase(DividendTaxSource.NewZealand, 0.72, 0.28, 0, 720.00)]
    public async Task ADividendFromTheFeed_IsALineFromTheDayItWentEx_UntilItIsBooked_AndNeverBothALineAndCash(
        DividendTaxSource taxSource, decimal amount, decimal credit, decimal rate, decimal toCome)
    {
        var world = await CreateAsync();
        await DeliverAsync(DividendWorld.Item(amount: amount, taxSource: taxSource, credit: credit, rate: rate));
        await DeliverAsync(DividendWorld.Item(
            version: 2, status: PartyActionStatus.Effective, amount: amount, taxSource: taxSource, credit: credit, rate: rate));
        var bank = await FundOutsideHttp.BankAccountAsync(world.Funds.Fund);
        BankFeedHttp.Feed.AddReceipt(bank.AccountNumber, toCome, "USD", "w-CA3", "Simulator Custody", "SIM-CUSTODY");
        await BankFeedHttp.RunAsync();
        (await CorporateActionRuns.RunApplyAsync()).Posted.ShouldBe(1);

        var (exDay, bookedDay) = (Start.AddDays(2), Start.AddDays(5));
        var (effectiveAt, bookedAt) = (At(exDay, 12), LedgerDay.End(bookedDay.AddDays(-1)));
        var accountId = (await FundAccountHttp.FindAsync(world.Account)).Id;
        var entitlement = await InDbAsync(async db =>
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [CorporateActions] SET [EffectiveAt] = {effectiveAt} WHERE [TenantId] = {world.Funds.Tenant.Id}");
            return await db.CorporateActionEntitlements.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.AccountId == accountId);
        });
        entitlement.Status.ShouldBe(EntitlementStatus.Posted);
        await ValuationHttp.SetBookedAtAsync(
            await InDbAsync(db => db.Transactions.IgnoreQueryFilters().Where(row => row.Id == entitlement.TransactionId)
                .Select(row => row.PublicId).SingleAsync()),
            bookedAt);

        Counts(await world.RunAsync()).ShouldBe((1, 0, 0, 10, 0));

        var stored = await world.StoredAsync();
        foreach (var row in stored)
        {
            var waits = row.Date >= exDay && row.Date < bookedDay;
            row.NetAssetValue.ShouldBe(row.Date < exDay ? 70_000m : 70_000m + toCome, $"{row.Date}");
            row.Lines[0].Amount.ShouldBe(row.Date < bookedDay ? 70_000m : 70_000m + toCome, $"{row.Date}");
            Dividends(row).Select(line => (line.AccountId, line.CorporateActionEntitlementId, line.StoredValuationId, line.Currency, line.Amount, line.Value))
                .ShouldBe(waits ? [(accountId, entitlement.Id, null, "USD", toCome, toCome)] : [], $"{row.Date}");
        }

        stored.Count(row => row.Lines.Count == 2).ShouldBe(3);
    }

    /// <summary>R10: the ex day of a dividend entered by hand is its ex-date, though it becomes effective a day later.</summary>
    [Test]
    public async Task ADividendEnteredByHand_IsALineFromItsExDate()
    {
        var world = await CreateAsync();
        await FundDividends.InsertAsync(world.Account, world.Holders.InstrumentId, Start.AddDays(1), At(Start.AddDays(2)));

        await world.RunAsync();

        (await world.StoredAsync()).Select(row => row.NetAssetValue)
            .ShouldBe([70_000m, .. Enumerable.Repeat(71_224m, 9)]);
    }

    /// <summary>R10, R20: a dividend entered after its ex-date counts from the first day that is stored after it, and no
    /// stored day changes.</summary>
    [Test]
    public async Task ADividendEnteredLate_CountsFromTheFirstDayStoredAfterIt()
    {
        var world = await CreateAsync();
        await world.RunAsync(Start.AddDays(3));
        await FundDividends.InsertAsync(world.Account, world.Holders.InstrumentId, Start.AddDays(1), At(Start.AddDays(5)));

        Counts(await world.RunAsync()).ShouldBe((1, 0, 0, 6, 0));

        (await world.StoredAsync()).Select(row => row.NetAssetValue)
            .ShouldBe([.. Enumerable.Repeat(70_000m, 4), .. Enumerable.Repeat(71_224m, 6)]);
    }

    /// <summary>R10, R20, dividends R70: a dividend that was entered ten times too high and is ended by two people. The days that are stored
    /// keep it, the next one does not have it, and the right one, entered with the same ex-date, counts from then on.</summary>
    [Test]
    public async Task ADividendThatWasEnded_IsNoLineOfTheNextDay_AndTheRightOneTakesItsPlace()
    {
        var world = await CreateAsync();
        var (exDate, instrument) = (Start.AddDays(1), world.Holders.InstrumentId);
        await FundDividends.InsertAsync(world.Account, instrument, exDate, At(exDate), gross: 14_400.00m, foreignTax: 2_160.00m);
        await world.RunAsync(Start.AddDays(3));

        await CorporateActionHttp.EndAsync(
            world.Funds.Admin, world.Funds.SecondAdmin, (await ActionsOfAsync(world.Funds.Tenant.Id)).Single().PublicId, "Entered ten times too high");
        await world.RunAsync(Start.AddDays(5));
        await FundDividends.InsertAsync(world.Account, instrument, exDate, At(Start.AddDays(6)));
        await world.RunAsync();

        (await world.StoredAsync()).Select(row => row.NetAssetValue).ShouldBe(
            [70_000m, .. Enumerable.Repeat(82_240m, 3), .. Enumerable.Repeat(70_000m, 2), .. Enumerable.Repeat(71_224m, 4)]);
    }

    /// <summary>R11, R12: the amount is the gross less the foreign tax, folded at the rate row that folds the account.</summary>
    [Test]
    public async Task ADividendLine_IsFoldedIntoTheBaseCurrency()
    {
        var world = await CreateAsync("NZD");
        await FundDividends.InsertAsync(world.Account, world.Holders.InstrumentId, Start, At(Start));
        await ValuationHttp.AddRateAsync("USD", "NZD", Start, 1.6537m);

        await world.RunAsync(Start.AddDays(5));

        var stored = await world.StoredAsync();
        stored.Take(5).ShouldAllBe(row => row.Complete && row.NetAssetValue == 115_759.00m + 2_024.13m);
        var line = Dividends(stored[0]).ShouldHaveSingleItem();
        (line.Status, line.Amount, line.FxRate, line.FxDate, line.FxSource, line.Value)
            .ShouldBe((FundValuationLineStatus.Counted, 1_224.00m, 1.6537m, Start, "Frankfurter", 2_024.13m));

        // Five days old: both lines are left out, and both are named.
        (stored[5].NetAssetValue, stored[5].Complete, stored[5].IncompleteLines).ShouldBe((0m, false, 2));
    }

    [Test]
    public async Task OnlyADividendThatThisFundWaitsFor_IsALine()
    {
        var world = await CreateAsync();
        await FundDividends.InsertAsync(world.Account, world.Holders.InstrumentId, Start, At(Start), notApplied: EntitlementReason.NoHolding);
        await FundDividends.InsertAsync(world.Account, world.Holders.InstrumentId, Start.AddDays(1), At(Start.AddDays(1)), gross: 10m, foreignTax: 10m);
        await FundDividends.InsertAsync(world.Holders.Ned, world.Holders.InstrumentId, Start.AddDays(2), At(Start.AddDays(2)));
        await FundDividends.InsertAsync(world.Account, world.Holders.InstrumentId, At(Start),
            (tenantId, instrumentId) => CorporateAction.Enter(
                tenantId, instrumentId, CorporateActionKind.Split, new CorporateActionRatio(2, 1), Start, null, null, null),
            CorporateActionEntitlement.Create);
        var second = (await FundOutsideHttp.InsertFundAsync(world.Funds.Tenant.Id, "South Fund", "USD")).PublicId;
        await StartOnAsync(second, Start);
        var theirs = await FundDividends.InsertAsync(
            await AddAccountAsync(second, "USD", Start), world.Holders.InstrumentId, Start.AddDays(3), At(Start.AddDays(3)));

        await world.RunAsync();

        (await world.StoredAsync()).ShouldAllBe(row => row.Lines.Count == 1);
        (await FundValuationDb.StoredAsync(second)).SelectMany(Dividends).Select(line => line.CorporateActionEntitlementId)
            .ShouldBe(Enumerable.Repeat((long?)theirs, 7));
    }
}
