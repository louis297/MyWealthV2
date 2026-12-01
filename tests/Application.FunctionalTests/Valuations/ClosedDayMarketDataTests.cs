using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Valuations;

/// <summary>
/// Closed-day-market-data §1.1, examples 1 and 2: a closed day keeps the price and the rate rows it was closed with. A
/// row stored after the instant the day is closed since is a late row for that day, and the valuation read leaves it
/// out; an open day and another Tenant still count it (R3–R7, R11, R15, R16).
/// </summary>
[Parallelizable]
public class ClosedDayMarketDataTests : TestBase
{
    private static DateOnly Day(int month, int day) => new(2026, month, day);

    private static DateTimeOffset At(int month, int day, int hour, int minute = 0) =>
        new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    /// <summary>
    /// Example 1: Tenant T1, External account E1 in NZD with 100 <c>TTT</c> quoted in USD and no cash. The rows stored
    /// before the close: the price of 30 March and the rate of 31 March. 31 March has no bar, and 1 April has none
    /// either, so that an open day reads the late bar. A rate of 27 March lets 30 March be valued.
    /// </summary>
    private sealed record World(Tenant Tenant, string Token, Guid Ttt, Guid E1);

    private static async Task<World> WorldAsync(
        string tenantName = "North Advisory",
        string tenantCode = "north-advisory",
        string domain = "north.example",
        bool rates = true)
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin(
            tenantName, tenantCode, $"tess@{domain}", adviserEmail: $"ann@{domain}", customerEmail: $"ned@{domain}");
        var token = tokens.AccessToken;
        var ttt = await CustodialHttp.CreateInstrumentAsync(token, "TTT", "USD", price: null);
        var e1 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E1", "Brokerage", "NZD");
        await PostAsync(token, Opening(e1, "2026-03-02T01:00:00Z", (ttt, 100m, 1_000.00m)));

        await AddPriceAsync(ttt, "USD", Day(3, 30), 10.40m, At(3, 31, 12));
        if (rates)
        {
            await AddRateAsync("USD", "NZD", Day(3, 27), 1.6900m, At(3, 28, 11, 30));
            await AddRateAsync("USD", "NZD", Day(3, 31), 1.7100m, At(4, 1, 11, 30));
        }

        return new World(tenant, token, ttt, e1);
    }

    [Test]
    public async Task Example1_TheValuationOf31March_KeepsTheBarItWasClosedWith_AfterTheBarOf31MarchIsInserted()
    {
        var world = await WorldAsync();
        var before = await ReadAsync(world.Token, world.E1, Day(3, 31));
        ShouldBeTheClosedDay(before);

        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        ShouldBeTheClosedDay(await ReadAsync(world.Token, world.E1, Day(3, 31)));

        // The price job inserts the bar of 31 March that the source now has.
        await AddPriceAsync(world.Ttt, "USD", Day(3, 31), 11.00m);

        var after = await ReadAsync(world.Token, world.E1, Day(3, 31));
        ShouldBeTheClosedDay(after);
        after.ToString().ShouldBe(before.ToString());
    }

    [Test]
    public async Task Example1_AnOpenDayWithNoBarOfItsOwn_ReadsTheLateBar_AndThePricesListHasIt()
    {
        var world = await WorldAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        await AddPriceAsync(world.Ttt, "USD", Day(3, 31), 11.00m);

        // 1 April is not closed: no row is late for it.
        var line = Holding(await ReadAsync(world.Token, world.E1, Day(4, 1)), "TTT");
        line.GetProperty("price").GetProperty("date").GetString().ShouldBe("2026-03-31");
        line.GetProperty("price").GetProperty("amount").GetDecimal().ShouldBe(11.00m);
        line.GetProperty("value").GetDecimal().ShouldBe(1_881.00m);

        // R16: the list shows every stored row, the late one first.
        var response = await AccountHttp.Send(HttpMethod.Get, $"/instruments/{world.Ttt}/prices?to=2026-03-31&pageSize=1", world.Token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        var first = json.RootElement.GetProperty("items").EnumerateArray().Single();
        (first.GetProperty("date").GetString(), first.GetProperty("price").GetDecimal()).ShouldBe(("2026-03-31", 11.00m));
    }

    [Test]
    public async Task ARateRowInsertedAfterTheClose_IsLeftOut_InTheSameWay()
    {
        var world = await WorldAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        await AddRateAsync("USD", "NZD", Day(3, 30), 1.7050m);

        var fx = Holding(await ReadAsync(world.Token, world.E1, Day(3, 30)), "TTT").GetProperty("fx");
        (fx.GetProperty("rate").GetDecimal(), fx.GetProperty("date").GetString()).ShouldBe((1.6900m, "2026-03-27"));
    }

    [Test]
    public async Task AfterTheRun_TheStoredDayEqualsTheRead_BeforeAndAfterTheInsert()
    {
        var world = await WorldAsync();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        await ValuationRunDb.RunAsync(world.Tenant.Id, Day(4, 8));

        await AddPriceAsync(world.Ttt, "USD", Day(3, 31), 11.00m);
        await AddRateAsync("USD", "NZD", Day(3, 30), 1.7050m);

        var stored = await ValuationRunDb.StoredAsync(world.E1);
        foreach (var day in new[] { Day(3, 30), Day(3, 31) })
        {
            var row = stored.Single(valuation => valuation.Date == day);
            var read = await ReadAsync(world.Token, world.E1, day);
            (row.HoldingsValue, row.Total).ShouldBe((read.GetProperty("holdingsValue").GetDecimal(), read.GetProperty("total").GetDecimal()));
            var line = row.Lines.Single();
            var readLine = Holding(read, "TTT");
            line.PriceDate.ShouldBe(DateOnly.Parse(readLine.GetProperty("price").GetProperty("date").GetString()!));
            line.FxDate.ShouldBe(DateOnly.Parse(readLine.GetProperty("fx").GetProperty("date").GetString()!));
        }

        stored.Single(valuation => valuation.Date == Day(3, 31)).Total.ShouldBe(1_778.40m);
    }

    [Test]
    public async Task AnotherTenantThatHasNotClosed_ReadsTheInsertedRows_AndCannotReadTheAccountOfTheFirst()
    {
        var t1 = await WorldAsync();
        var t2 = await WorldAsync("South Advisory", "south-advisory", "south.example", rates: false);
        await PeriodCloseHttp.CloseAsync(t1.Token, "2026-03-31");

        await AddPriceAsync(t1.Ttt, "USD", Day(3, 31), 11.00m);
        await AddPriceAsync(t2.Ttt, "USD", Day(3, 31), 11.00m);
        await AddRateAsync("USD", "NZD", Day(3, 30), 1.7050m);

        ShouldBeTheClosedDay(await ReadAsync(t1.Token, t1.E1, Day(3, 31)));

        var t2Line = Holding(await ReadAsync(t2.Token, t2.E1, Day(3, 31)), "TTT");
        (t2Line.GetProperty("price").GetProperty("amount").GetDecimal(), t2Line.GetProperty("price").GetProperty("date").GetString())
            .ShouldBe((11.00m, "2026-03-31"));
        var t2Rate = Holding(await ReadAsync(t2.Token, t2.E1, Day(3, 30)), "TTT").GetProperty("fx");
        (t2Rate.GetProperty("rate").GetDecimal(), t2Rate.GetProperty("date").GetString()).ShouldBe((1.7050m, "2026-03-30"));

        (await GetAsync(t2.Token, t1.E1, "2026-03-31")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Example2_EachDayIsClosedSinceTheCloseThatLastTookItIn()
    {
        var world = await WorldAsync(rates: false);
        foreach (var (month, day) in new[] { (3, 19), (4, 9), (4, 17) })
        {
            await AddRateAsync("USD", "NZD", Day(month, day), 1.7000m, At(month, day, 23));
        }

        await AddPriceAsync(world.Ttt, "USD", Day(3, 19), 10.00m, At(3, 20, 12));
        await AddPriceAsync(world.Ttt, "USD", Day(4, 9), 20.00m, At(4, 10, 12));
        await AddPriceAsync(world.Ttt, "USD", Day(4, 17), 30.00m, At(4, 18, 12));

        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");                   // C1
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-04-30");                   // C2

        // Three rows stored between C2 and C3.
        await AddPriceAsync(world.Ttt, "USD", Day(3, 20), 11.00m);
        await AddPriceAsync(world.Ttt, "USD", Day(4, 10), 21.00m);
        await AddPriceAsync(world.Ttt, "USD", Day(4, 20), 31.00m);

        (await PriceDatesAsync(world)).ShouldBe(["2026-03-19", "2026-04-09", "2026-04-17"]);

        await PeriodCloseHttp.ReopenAsync(world.Token, "2026-04-15");                  // C3
        (await PriceDatesAsync(world)).ShouldBe(["2026-03-19", "2026-04-09", "2026-04-20"]);

        await PeriodCloseHttp.CloseAsync(world.Token, "2026-04-30");                   // C4
        (await PriceDatesAsync(world)).ShouldBe(["2026-03-19", "2026-04-09", "2026-04-20"]);
    }

    /// <summary>The date of the price each of 20 March, 10 April and 20 April reads.</summary>
    private static async Task<string?[]> PriceDatesAsync(World world)
    {
        var dates = new List<string?>();
        foreach (var day in new[] { Day(3, 20), Day(4, 10), Day(4, 20) })
        {
            dates.Add(Holding(await ReadAsync(world.Token, world.E1, day), "TTT").GetProperty("price").GetProperty("date").GetString());
        }

        return dates.ToArray();
    }

    /// <summary>§8.1: the line of <c>TTT</c> in the valuation of 31 March with the price row of 30 March.</summary>
    private static void ShouldBeTheClosedDay(JsonElement valuation)
    {
        var line = Holding(valuation, "TTT");
        var price = line.GetProperty("price");
        (price.GetProperty("amount").GetDecimal(), price.GetProperty("currency").GetString(), price.GetProperty("date").GetString(), price.GetProperty("source").GetString())
            .ShouldBe((10.40m, "USD", "2026-03-30", "EODHD"));
        line.GetProperty("marketValue").GetDecimal().ShouldBe(1_040.00m);
        var fx = line.GetProperty("fx");
        (fx.GetProperty("rate").GetDecimal(), fx.GetProperty("date").GetString(), fx.GetProperty("source").GetString())
            .ShouldBe((1.7100m, "2026-03-31", "Frankfurter"));
        line.GetProperty("value").GetDecimal().ShouldBe(1_778.40m);
        valuation.GetProperty("total").GetDecimal().ShouldBe(1_778.40m);
    }
}
