using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Valuations.ClosedDayWorld;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationRunDb;

namespace MyWealthV2.Application.FunctionalTests.Valuations;

/// <summary>
/// Closed-day valuations R3–R14: examples 1 and 3 of §1.1 as a sequence of runs, called as the daily job calls them
/// with the through dates of the example; every day of the example is long final on the real clock.
/// </summary>
[Parallelizable]
public class ClosedDayValuationRunTests : TestBase
{
    [Test]
    public async Task Example1_NothingIsStoredWithoutACloseDate_ThenTheRunAfterTheClose_StoresTheClosedDaysOfE1()
    {
        var world = await CreateAsync();
        var tenantId = world.Tenant.Id;

        // Thursday 9 April: no close date; K1 gets its days, E1 and E2 nothing (R3).
        var thursday = await RunAsync(tenantId, Day(4, 7));
        (thursday.AccountsProcessed, thursday.DaysValued).ShouldBe((1, 7));
        (await StoredAsync(world.E1)).ShouldBeEmpty();
        (await ValuedThroughAsync(world.E1)).ShouldBeNull();
        (await ValuedThroughAsync(world.E2)).ShouldBeNull();

        // Friday 10 April: C1 closes through 31 March; the run stores the closed days of E1 (R4, R5, R11).
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var friday = await RunAsync(tenantId, Day(4, 8));
        (friday.AccountsProcessed, friday.AccountsFailed, friday.DaysValued, friday.DaysIncomplete).ShouldBe((2, 0, 31, 0));

        var stored = await StoredAsync(world.E1);
        stored.Select(row => row.Date).ShouldBe(Days(Day(3, 2), Day(3, 31)));
        stored.ShouldAllBe(row => row.Complete && row.Currency == "USD" && row.ValuationRunId == friday.Id);
        (await ValuedThroughAsync(world.E1)).ShouldBe(Day(3, 31));
        (await StoredAsync(world.E2)).ShouldBeEmpty();
        (await ValuedThroughAsync(world.E2)).ShouldBeNull();
        (await ValuedThroughAsync(world.K1)).ShouldBe(Day(4, 8));

        var tttId = await InstrumentIdAsync(world.Ttt);
        var first = stored.Single(row => row.Date == Day(3, 2));
        (first.Cash, first.HoldingsValue, first.Total, first.Lines.Count).ShouldBe((5_000.00m, 0m, 5_000.00m, 0));
        foreach (var (day, cash, quantity, price, value, total, cost, gain) in new[]
                 {
                     (Day(3, 3), 4_000.00m, 100m, 10.20m, 1_020.00m, 5_020.00m, 1_000.00m, 20.00m),
                     (Day(3, 20), 4_600.00m, 60m, 15.10m, 906.00m, 5_506.00m, 600.00m, 306.00m),
                     (Day(3, 31), 4_600.00m, 60m, 15.50m, 930.00m, 5_530.00m, 600.00m, 330.00m)
                 })
        {
            var row = stored.Single(item => item.Date == day);
            (row.Cash, row.HoldingsValue, row.Total).ShouldBe((cash, value, total), $"Day {day}");
            var line = row.Lines.Single();
            (line.InstrumentId, line.Quantity, line.Status, line.PriceAmount, line.PriceDate, line.Value, line.FxRate)
                .ShouldBe((tttId, quantity, ValuationLineStatus.Valued, (decimal?)price, (DateOnly?)day, (decimal?)value, (decimal?)null), $"Day {day}");
            (line.CostStatus, line.Cost, line.CostCurrency, line.UnrealisedGain)
                .ShouldBe((ValuationCostStatus.Known, (decimal?)cost, "USD", (decimal?)gain), $"Day {day}");
        }

        // Saturday 11 April: E1 is valued through the close date, so nothing more; a repeat stores nothing twice.
        var saturday = await RunAsync(tenantId, Day(4, 9));
        (saturday.AccountsProcessed, saturday.DaysValued).ShouldBe((1, 1));
        var repeat = await RunAsync(tenantId, Day(4, 9));
        (repeat.AccountsProcessed, repeat.AccountsFailed, repeat.DaysValued, repeat.DaysIncomplete).ShouldBe((0, 0, 0, 0));
        (await StoredAsync(world.E1)).Count.ShouldBe(30);
        (await ValuedThroughAsync(world.E1)).ShouldBe(Day(3, 31));
    }

    [Test]
    public async Task AManualRun_ThroughADayBeforeTheCloseDate_StoresTheExternalAccountsThroughThatDay()
    {
        var world = await CreateAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        var run = await RunAsync(world.Tenant.Id, Day(3, 20), ValuationRunTrigger.Manual, world.Adviser.Id);

        (run.AccountsProcessed, run.DaysValued).ShouldBe((1, 19));
        (await StoredAsync(world.E1)).Select(row => row.Date).ShouldBe(Days(Day(3, 2), Day(3, 20)));
        (await ValuedThroughAsync(world.E1)).ShouldBe(Day(3, 20));

        // The next run goes on from 21 March, without a gap.
        (await RunAsync(world.Tenant.Id, Day(4, 8))).DaysValued.ShouldBe(11 + 8);
        (await StoredAsync(world.E1)).Select(row => row.Date).ShouldBe(Days(Day(3, 2), Day(3, 31)));
    }

    [Test]
    public async Task Example3_AClosedExternalAccount_IsStoredThroughTheDayOfItsLastTransaction()
    {
        var world = await CreateAsync();
        var e3 = await AccountHttp.OpenAccountAsync(world.Token, world.Customer.PublicId, "E3", "Bank", "USD");
        await PostAsync(world.Token, Cash(e3, "TransferIn", 300.00m, At(1, 12)));
        await PostAsync(world.Token, Cash(e3, "CloseOut", -300.00m, At(3, 16)));
        await world.CloseAccountAsync(e3);
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        await RunAsync(world.Tenant.Id, Day(4, 8));

        var stored = await StoredAsync(e3);
        stored.Select(row => row.Date).ShouldBe(Days(Day(1, 12), Day(3, 16)));
        (await ValuedThroughAsync(e3)).ShouldBe(Day(3, 16));
        var last = stored.Last();
        (last.Cash, last.Total, last.Complete, last.Lines.Count).ShouldBe((0m, 0m, true, 0));
        stored.First().Cash.ShouldBe(300.00m);
    }

    [Test]
    public async Task ADayWithANegativeQuantity_IsStoredIncomplete_AsTheReadGivesIt()
    {
        var world = await CreateAsync();
        // A row posted before the entry check: the sale of 20 March took 140, so the quantity is -40 from that day.
        await SetSaleQuantityAsync(world.H3, -140m);
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        var run = await RunAsync(world.Tenant.Id, Day(4, 8));

        (run.AccountsFailed, run.DaysIncomplete).ShouldBe((0, 12));
        var stored = await StoredAsync(world.E1);
        stored.Count.ShouldBe(30);
        var day = stored.Single(row => row.Date == Day(3, 20));
        (day.Complete, day.UnvaluedCount, day.Cash).ShouldBe((false, 1, 4_600.00m));
        var line = day.Lines.Single();
        (line.Quantity, line.Status, line.Value).ShouldBe((-40m, ValuationLineStatus.NegativeQuantity, (decimal?)null));
        (await ValuedThroughAsync(world.E1)).ShouldBe(Day(3, 31));
    }

    [Test]
    public async Task AnExternalAccount_IsNotStored_InATenantWithNoCloseDate_OrForADayAfterIt()
    {
        var world = await CreateAsync();

        (await RunAsync(world.Tenant.Id, Day(4, 8))).DaysValued.ShouldBe(8);
        (await StoredAsync(world.E1)).ShouldBeEmpty();

        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        await RunAsync(world.Tenant.Id, Day(5, 6));

        (await StoredAsync(world.E1)).Select(row => row.Date).ShouldBe(Days(Day(3, 2), Day(3, 31)));
        (await StoredAsync(world.E2)).ShouldBeEmpty();
    }

    /// <summary>Changes the quantity of the security leg of one Transaction in the database.</summary>
    private static async Task SetSaleQuantityAsync(Guid transactionId, decimal quantity)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [TransactionSecurityLegs] SET [Quantity] = {quantity}
            WHERE [TransactionId] = (SELECT [Id] FROM [Transactions] WHERE [PublicId] = {transactionId});
            """);
    }
}
