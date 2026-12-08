using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement;

/// <summary>
/// The world of customer-performance §1.1 with the statement granted, an External account "Old broker" with an entry,
/// and the stored valuations of 30 June and 5 July written with the cash and the lines the ledger gives (customer-statement
/// §1.1): the world of the performance tests stores each day's total as cash.
/// </summary>
internal static class StatementWorld
{
    public static async Task<CustomerPerformanceWorld> CreateAsync()
    {
        var world = await CustomerPerformanceWorld.CreateAsync();
        await StatementHttp.GrantAsync(world.Tenant.PublicId);
        var external = await OpenAsync(world.Token, world.Customer.PublicId, "NZD", "Old broker");
        await PostAsync(world.Token, Cash(external, "TransferIn", 1_234.56m, PerformanceDb.Iso(Jun(20), 10)));

        await SetDayAsync(world.N1, Jun(30), 17_970.00m, [("AAA", 10_000m, 2.07m, 20_700.00m, 20_030.00m)]);
        await SetDayAsync(world.U1, Jun(30), 4_350.00m, [("BBB", 50m, 153.50m, 7_675.00m, 7_510.00m)]);
        await SetDayAsync(world.N1, Jul(5), 17_952.25m, [("AAA", 10_000m, 2.09m, 20_900.00m, 20_030.00m)]);
        await SetDayAsync(world.U1, Jul(5), 4_345.76m, [("BBB", 50m, 156.00m, 7_800.00m, 7_510.00m)]);
        return world;
    }

    /// <summary>Writes the cash and the lines of the stored valuation of <paramref name="day"/>, keeping its total.</summary>
    public static async Task SetDayAsync(
        Guid accountId, DateOnly day, decimal cash, IReadOnlyList<(string Symbol, decimal Quantity, decimal Price, decimal Value, decimal Cost)> lines)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var date = day.ToDateTime(TimeOnly.MinValue);
        var holdings = lines.Sum(line => line.Value);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [StoredValuations] SET [Cash] = {cash}, [HoldingsValue] = {holdings}
            WHERE [AccountId] = {account.Id} AND [ValuationDate] = {date};
            DELETE FROM [StoredValuationLines] WHERE [StoredValuationId] IN
                (SELECT [Id] FROM [StoredValuations] WHERE [AccountId] = {account.Id} AND [ValuationDate] = {date});
            """);
        foreach (var line in lines)
        {
            var instrument = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.TenantId == account.TenantId && row.Symbol == line.Symbol);
            var quote = instrument.QuoteCurrency.Trim();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO [StoredValuationLines]
                    ([TenantId], [StoredValuationId], [InstrumentId], [Quantity], [LedgerQuantity], [Status], [PriceAmount], [PriceCurrency],
                     [PriceDate], [PriceSource], [MarketValue], [Value], [CostStatus], [Cost], [CostCurrency], [AverageCost], [UnrealisedGain])
                SELECT {account.TenantId}, [Id], {instrument.Id}, {line.Quantity}, {line.Quantity}, 0, {line.Price}, {quote},
                       {Jul(3).ToDateTime(TimeOnly.MinValue)}, N'test', {line.Value}, {line.Value}, 0, {line.Cost}, {quote},
                       {line.Cost / line.Quantity}, {line.Value - line.Cost}
                FROM [StoredValuations] WHERE [AccountId] = {account.Id} AND [ValuationDate] = {date};
                """);
        }
    }
}
