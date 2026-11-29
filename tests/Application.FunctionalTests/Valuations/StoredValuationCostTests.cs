using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Application.FunctionalTests.TradeSettlements;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationRunDb;

namespace MyWealthV2.Application.FunctionalTests.Valuations;

/// <summary>
/// Cost-on-a-past-day R21–R25: a stored valuation line keeps the cost of its day, the average cost and the unrealised
/// gain as the valuation returned them, and a later reverse and its ledger replay change none of it (example 3).
/// </summary>
[Parallelizable]
public class StoredValuationCostTests : TestBase
{
    private static DateOnly August(int day) => new(2026, 8, day);

    private static DateTimeOffset At(int day) => new(2026, 8, day, 1, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Example 3 on a Custodial account in USD (the order world's): fills F1 to F3 booked 3 to 5 August, 5 August stored
    /// before the broker breaks F1, then X1 booked 6 August and 6 August stored after it.
    /// </summary>
    [Test]
    public async Task Example3_EachStoredDayKeepsItsCost_AndTheBreakOfF1ChangesNoStoredLine()
    {
        var world = await BrokenTradeDecisionTests.Example6Async();
        var orders = world.Orders;
        var instrument = await InstrumentIdAsync(orders.InstrumentId);
        var f1 = await BrokenTradeDecisionTests.TransactionOfAsync(world.F1);
        var fills = await FillTransactionsAsync(orders.Tenant.Id);
        fills.Count.ShouldBe(3);
        await MoveAsync(orders.Tenant.Id, fills, August(1));
        for (var index = 0; index < fills.Count; index++)
        {
            await ValuationHttp.SetBookedAtAsync(fills[index], At(3 + index));
        }

        await SetCreatedAsync(orders.AccountId, August(3));
        foreach (var (day, price) in new[] { (3, 10.00m), (4, 20.00m), (5, 22.00m), (6, 21.00m) })
        {
            await ValuationHttp.AddPriceAsync(orders.InstrumentId, "USD", August(day), price);
        }

        await RunAsync(orders.Tenant.Id, August(5));
        var before = Line(await StoredAsync(orders.AccountId), August(5), instrument);

        BrokerHttp.Feed.AddBroken(world.F1, world.F1Fill);
        await BrokerHttp.RunReportsAsync();
        (await LedgerReplayHttp.LegCostAsync(world.F3Transaction)).ShouldBe(-1000m);
        var x1 = await ReversalOfAsync(f1);
        await ValuationHttp.SetBookedAtAsync(x1, At(6));
        var run = await RunAsync(orders.Tenant.Id, August(6));

        var stored = await StoredAsync(orders.AccountId);
        var wednesday = Line(stored, August(5), instrument);
        (wednesday.Quantity, wednesday.Status, wednesday.MarketValue).ShouldBe((150m, ValuationLineStatus.Valued, (decimal?)3_300.00m));
        (wednesday.CostStatus, wednesday.Cost, wednesday.CostCurrency, wednesday.AverageCost, wednesday.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.Known, (decimal?)2_250m, "USD", (decimal?)15.00m, (decimal?)1_050.00m));
        (wednesday.Cost, wednesday.UnrealisedGain, wednesday.Value).ShouldBe((before.Cost, before.UnrealisedGain, before.Value));
        var thursday = Line(stored, August(6), instrument);
        (thursday.Quantity, thursday.MarketValue).ShouldBe((50m, (decimal?)1_050.00m));
        (thursday.CostStatus, thursday.Cost, thursday.AverageCost, thursday.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.Known, (decimal?)1_000m, (decimal?)20.00m, (decimal?)50.00m));
        stored.Single(row => row.Date == August(5)).Complete.ShouldBeTrue();
        run.DaysIncomplete.ShouldBe(0);

        // R24: the stored item of §8.1. R23: the read of the same day answers the same cost on a Custodial account.
        var item = ValuationHttp.Holding(
            await ValuationRunHttp.GetAsync(orders.TenantAdmin, $"/accounts/{orders.AccountId}/valuations/2026-08-05"), "ACME");
        (item.GetProperty("costStatus").GetString(), item.GetProperty("cost").GetDecimal(), item.GetProperty("costCurrency").GetString(),
                item.GetProperty("averageCost").GetDecimal(), item.GetProperty("unrealisedGain").GetDecimal())
            .ShouldBe(("Known", 2_250.00m, "USD", 15.00m, 1_050.00m));
        var read = ValuationHttp.Holding(await ValuationHttp.ReadAsync(orders.TenantAdmin, orders.AccountId, August(5)), "ACME");
        (read.GetProperty("cost").GetDecimal(), read.GetProperty("unrealisedGain").GetDecimal()).ShouldBe((2_250.00m, 1_050.00m));
    }

    /// <summary>R25: a stored line whose walk has a fault has no cost, and the day stays complete.</summary>
    [Test]
    public async Task AStoredWalkFault_LeavesTheDayComplete()
    {
        var (tenantId, token, accountId) = await Example4Async();

        var run = await RunAsync(tenantId, new DateOnly(2026, 6, 12));

        run.DaysIncomplete.ShouldBe(0);
        var day = (await StoredAsync(accountId)).Single();
        day.Complete.ShouldBeTrue();
        var line = day.Lines.Single();
        (line.Status, line.Value).ShouldBe((ValuationLineStatus.Valued, (decimal?)330.00m));
        (line.CostStatus, line.Cost, line.CostCurrency, line.AverageCost, line.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.WalkFault, (decimal?)null, (string?)null, (decimal?)null, (decimal?)null));
        GetAccountValuationCostTests.AssertNoCost(
            ValuationHttp.Holding(await ValuationRunHttp.GetAsync(token, $"/accounts/{accountId}/valuations/2026-06-12"), "SSS"),
            "WalkFault");
    }

    /// <summary>R22: a line stored before the slice reads <c>NotRecorded</c> with four <c>null</c>s.</summary>
    [Test]
    public async Task ALineStoredBeforeTheSlice_ReadsNotRecorded()
    {
        var (tenantId, token, accountId) = await Example4Async();
        await RunAsync(tenantId, new DateOnly(2026, 6, 12));
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE [StoredValuationLines] SET [CostStatus] = 2
                WHERE [StoredValuationId] IN (SELECT [Id] FROM [StoredValuations]
                                              WHERE [AccountId] = (SELECT [Id] FROM [Accounts] WHERE [PublicId] = {accountId}));
                """);
        }

        var line = ValuationHttp.Holding(await ValuationRunHttp.GetAsync(token, $"/accounts/{accountId}/valuations/2026-06-12"), "SSS");

        GetAccountValuationCostTests.AssertNoCost(line, "NotRecorded");
        line.GetProperty("value").GetDecimal().ShouldBe(330.00m);
    }

    /// <summary>Example 4 of the spec on an account made Custodial, opened on 12 June, priced 11.00 that day.</summary>
    private static async Task<(int TenantId, string Token, Guid AccountId)> Example4Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var accountId = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Held elsewhere", "Brokerage", "USD");
        var sss = await CustodialHttp.CreateInstrumentAsync(token, "SSS", "USD", price: null);
        await InsertSecurityAsync(accountId, "StockIn", sss, 50m, "2026-06-10T01:00:00Z", cost: 500m);
        await InsertSecurityAsync(accountId, "StockOut", sss, 20m, "2026-06-01T01:00:00Z");
        await ValuationHttp.AddPriceAsync(sss, "USD", new DateOnly(2026, 6, 12), 11.00m);
        await MakeCustodialAsync(accountId, new DateTimeOffset(2026, 6, 12, 9, 0, 0, TimeSpan.Zero));
        return (tenant.Id, token, accountId);
    }

    private static StoredValuationLine Line(IEnumerable<StoredValuation> stored, DateOnly day, int instrumentId) =>
        stored.Single(row => row.Date == day).Lines.Single(line => line.InstrumentId == instrumentId);

    /// <summary>The Transactions of the tenant with a security leg, in the order of writing.</summary>
    private static async Task<List<Guid>> FillTransactionsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && db.TransactionSecurityLegs.IgnoreQueryFilters().Any(leg => leg.TransactionId == row.Id))
            .OrderBy(row => row.Id)
            .Select(row => row.PublicId)
            .ToListAsync();
    }

    /// <summary>Moves every other Transaction of the tenant (the funding) to <paramref name="day"/> 01:00 UTC.</summary>
    private static async Task MoveAsync(int tenantId, IReadOnlyCollection<Guid> except, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var ids = await db.Transactions.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && !except.Contains(row.PublicId))
            .Select(row => row.PublicId)
            .ToListAsync();
        foreach (var id in ids)
        {
            await ValuationHttp.SetBookedAtAsync(id, new DateTimeOffset(day.ToDateTime(new TimeOnly(1, 0)), TimeSpan.Zero));
        }
    }

    private static async Task<Guid> ReversalOfAsync(Guid originalId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var original = await db.Transactions.IgnoreQueryFilters().SingleAsync(row => row.PublicId == originalId);
        return await db.Transactions.IgnoreQueryFilters()
            .Where(row => row.Id == original.ReversedByTransactionId)
            .Select(row => row.PublicId)
            .SingleAsync();
    }
}
