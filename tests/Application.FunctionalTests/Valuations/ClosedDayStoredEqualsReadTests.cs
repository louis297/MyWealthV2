using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Valuations.ClosedDayWorld;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationRunDb;

namespace MyWealthV2.Application.FunctionalTests.Valuations;

/// <summary>
/// Closed-day valuations R9, R10: a stored closed day of an External account equals the valuation read of that day,
/// because nothing can be booked or reversed there while the day stays closed, and the cost reads facts only. A price
/// row inserted after the close is a late row for the closed day, and the read leaves it out (closed-day-market-data R11).
/// </summary>
[Parallelizable]
public class ClosedDayStoredEqualsReadTests : TestBase
{
    [Test]
    public async Task AStoredClosedDay_EqualsTheRead_AndNoEntryOrReverseCanChangeIt()
    {
        var world = await StoredAsync();

        (await PeriodCloseHttp.RefusalAsync(
                await CustodialHttp.PostAsync(world.Token, Cash(world.E1, "TransferIn", 10.00m, At(3, 20))), "BookedAt"))
            .ShouldBe(["The period is closed through 2026-03-31 (UTC). bookedAt must be 2026-04-01T00:00:00Z or later."]);
        (await CustodialHttp.ErrorsAsync(await CustodialHttp.ReverseAsync(world.Token, world.H3))).ShouldContainKey(string.Empty);

        foreach (var day in Days(Day(3, 2), Day(3, 31)))
        {
            await ShouldEqualTheReadAsync(world, day);
        }
    }

    [Test]
    public async Task APriceInsertedLater_ChangesNeitherTheReadNorTheStoredDay()
    {
        var world = await StoredAsync();

        // Saturday 21 March has no bar, so it was valued with the bar of Friday 20 March. A bar of 21 March stored after
        // the close is late for that day.
        await AddPriceAsync(world.Ttt, "USD", Day(3, 21), 15.30m);

        var read = await ReadAsync(world.Token, world.E1, Day(3, 21));
        (read.GetProperty("holdingsValue").GetDecimal(), read.GetProperty("total").GetDecimal()).ShouldBe((906.00m, 5_506.00m));
        Holding(read, "TTT").GetProperty("price").GetProperty("date").GetString().ShouldBe("2026-03-20");
        var stored = (await ValuationRunDb.StoredAsync(world.E1)).Single(row => row.Date == Day(3, 21));
        (stored.HoldingsValue, stored.Total, stored.Lines.Single().PriceDate).ShouldBe((906.00m, 5_506.00m, (DateOnly?)Day(3, 20)));
    }

    [Test]
    public async Task ALedgerRepairThatRestatesAClosedLeg_ChangesNeitherTheStoredCostNorTheRead()
    {
        var world = await StoredAsync();
        // The sale of 20 March released 400 of cost; a row written before the walks stored 500.
        await SetLegCostAsync(world.H3, -500m);

        LedgerReplayHttp.Rebuilt(await LedgerReplayHttp.RepairAsync(world.Tenant.PublicId, world.E1, world.Ttt)).ShouldHaveSingleItem();

        (await LedgerReplayHttp.LegCostAsync(world.H3)).ShouldBe(-400m);
        var stored = (await ValuationRunDb.StoredAsync(world.E1)).Single(row => row.Date == Day(3, 20));
        (stored.Lines.Single().Cost, stored.Lines.Single().UnrealisedGain).ShouldBe(((decimal?)600.00m, (decimal?)306.00m));
        await ShouldEqualTheReadAsync(world, Day(3, 20));
    }

    /// <summary>Example 1 after the run of Friday 10 April: E1 is stored from 2 to 31 March.</summary>
    private static async Task<ClosedDayWorld> StoredAsync()
    {
        var world = await CreateAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        await RunAsync(world.Tenant.Id, Day(4, 8));
        return world;
    }

    private static async Task ShouldEqualTheReadAsync(ClosedDayWorld world, DateOnly day)
    {
        var row = (await ValuationRunDb.StoredAsync(world.E1)).Single(item => item.Date == day);
        var read = await ReadAsync(world.Token, world.E1, day);
        (row.Currency, row.Cash, row.HoldingsValue, row.Total, row.Complete, row.UnvaluedCount).ShouldBe((
            read.GetProperty("currency").GetString()!,
            read.GetProperty("cash").GetDecimal(),
            read.GetProperty("holdingsValue").GetDecimal(),
            read.GetProperty("total").GetDecimal(),
            read.GetProperty("complete").GetBoolean(),
            read.GetProperty("unvaluedCount").GetInt32()), $"Valuation of {day}");
        var holdings = read.GetProperty("holdings").EnumerateArray().ToList();
        row.Lines.Count.ShouldBe(holdings.Count, $"Lines of {day}");
        foreach (var (line, holding) in row.Lines.Zip(holdings))
        {
            (line.Quantity, line.Status.ToString(), line.Value, line.CostStatus.ToString(), line.Cost, line.AverageCost, line.UnrealisedGain)
                .ShouldBe((
                    holding.GetProperty("quantity").GetDecimal(),
                    holding.GetProperty("status").GetString()!,
                    Decimal(holding.GetProperty("value")),
                    holding.GetProperty("costStatus").GetString()!,
                    Decimal(holding.GetProperty("cost")),
                    Decimal(holding.GetProperty("averageCost")),
                    Decimal(holding.GetProperty("unrealisedGain"))), $"Line of {day}");
            line.CostStatus.ShouldBe(ValuationCostStatus.Known);
        }
    }

    private static decimal? Decimal(JsonElement element) => element.ValueKind == JsonValueKind.Null ? null : element.GetDecimal();

    private static async Task SetLegCostAsync(Guid transactionId, decimal cost)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [TransactionSecurityLegs] SET [CostAmount] = {cost}
            WHERE [TransactionId] = (SELECT [Id] FROM [Transactions] WHERE [PublicId] = {transactionId});
            """);
    }
}
