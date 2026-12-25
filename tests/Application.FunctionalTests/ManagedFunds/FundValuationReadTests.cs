using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundValuationDb;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund valuation R1 and R25 to R28 (docs/features/fund-valuation.md): the two reads of the fund valuations of a
/// fund, and <c>valuedThrough</c> on the fund item.</summary>
[Parallelizable]
public class FundValuationReadTests : TestBase
{
    private const decimal Total = 1_018_267.41m;

    private static DateOnly Start => Last.AddDays(-9);

    private static string Path(Guid fundId, string rest = "") => $"{FundHttp.Path}/{fundId}/valuations{rest}";

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd");

    private static Task<HttpResponseMessage> GetAsync(string? token, string path) => TenantHttp.Send(HttpMethod.Get, path, token);

    private static async Task<JsonElement> ReadAsync(string token, string path) =>
        await FundHttp.JsonAsync(await GetAsync(token, path), HttpStatusCode.OK);

    private static List<string> Fields(JsonElement item) => item.EnumerateObject().Select(field => field.Name).ToList();

    private static bool IsNull(JsonElement item, string field) =>
        item.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Null;

    private static List<string> Dates(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("date").GetString()!).ToList();

    /// <summary>A fund in NZD: 606,000.00 NZD from the start day, 249,300.00 USD from two days later, and one rate row of that
    /// day, 1.6537, so that the last three of the ten days have no rate young enough.</summary>
    private sealed record World(FundWorld Funds, Guid Nzd, Guid Usd)
    {
        public Guid FundId => Funds.FundId;

        public Task RunAsync() => ValuationRunDb.RunAsync(Funds.Tenant.Id, Last);
    }

    private static async Task<World> CreateAsync()
    {
        var funds = await FundWorld.CreateAsync("NZD", "USD");
        await StartOnAsync(funds.FundId, Start);
        // The USD account comes first, so that the order of the lines is not the order of the rows.
        var usd = await AddAccountAsync(funds.FundId, "USD", Start.AddDays(2), 249_300m);
        var nzd = await AddAccountAsync(funds.FundId, "NZD", Start, 606_000m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Start.AddDays(2), 1.6537m);
        return new World(funds, nzd, usd);
    }

    [Test]
    public async Task TheSeries_IsEmptyBeforeTheFirstRun_ThenNewestFirst_WithItsFilters()
    {
        var world = await CreateAsync();
        var empty = await ReadAsync(world.Funds.Admin, Path(world.FundId));
        (empty.GetProperty("items").GetArrayLength(), empty.GetProperty("totalCount").GetInt32()).ShouldBe((0, 0));

        await world.RunAsync();

        var list = await ReadAsync(world.Funds.Admin, Path(world.FundId));
        (list.GetProperty("page").GetInt32(), list.GetProperty("pageSize").GetInt32(), list.GetProperty("totalCount").GetInt32())
            .ShouldBe((1, 20, 10));
        Dates(list).ShouldBe(ValuationRunDb.Days(Start, Last).Reverse().Select(Text));
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Fields(items[0]).ShouldBe(["date", "baseCurrency", "assets", "liabilities", "netAssetValue", "complete", "incompleteLines"]);
        Figures(items[3]).ShouldBe(("NZD", Total, 0m, Total, true, 0));
        Figures(items[2]).ShouldBe(("NZD", 606_000m, 0m, 606_000m, false, 1));

        async Task ShouldListAsync(string query, int totalCount, params int[] daysBeforeLast)
        {
            var page = await ReadAsync(world.Funds.Admin, Path(world.FundId, query));
            Dates(page).ShouldBe(daysBeforeLast.Select(days => Text(Last.AddDays(-days))), query);
            page.GetProperty("totalCount").GetInt32().ShouldBe(totalCount, query);
        }

        await ShouldListAsync($"?from={Text(Last.AddDays(-4))}&to={Text(Last.AddDays(-2))}", 3, 2, 3, 4);
        await ShouldListAsync($"?from={Text(Last.AddDays(-1))}", 2, 0, 1);
        await ShouldListAsync($"?to={Text(Start.AddDays(1))}", 2, 8, 9);
        await ShouldListAsync("?complete=false", 3, 0, 1, 2);
        await ShouldListAsync("?complete=true", 7, 3, 4, 5, 6, 7, 8, 9);
        await ShouldListAsync("?page=2&pageSize=4", 10, 4, 5, 6, 7);
    }

    private static (string?, decimal, decimal, decimal, bool, int) Figures(JsonElement item) => (
        item.GetProperty("baseCurrency").GetString(), item.GetProperty("assets").GetDecimal(), item.GetProperty("liabilities").GetDecimal(),
        item.GetProperty("netAssetValue").GetDecimal(), item.GetProperty("complete").GetBoolean(), item.GetProperty("incompleteLines").GetInt32());

    [TestCase("?from=2026-02-30", "From", "From must be a date as yyyy-MM-dd.")]
    [TestCase("?to=01/02/2026", "To", "To must be a date as yyyy-MM-dd.")]
    [TestCase("?from=2026-02-02&to=2026-02-01", "From", "From must not be after To.")]
    [TestCase("?complete=yes", "Complete", "Complete must be true or false.")]
    [TestCase("/2026-02-30", "Date", "Date must be a date as yyyy-MM-dd.")]
    [TestCase("/yesterday", "Date", "Date must be a date as yyyy-MM-dd.")]
    public async Task AValueThatIsNotOne_Returns400AtItsField(string rest, string field, string message)
    {
        var world = await FundWorld.CreateAsync("NZD");

        await FundHttp.ShouldRefuseAsync(await GetAsync(world.Admin, Path(world.FundId, rest)), field, message);
    }

    [TestCase("?page=0", "Page")]
    [TestCase("?pageSize=101", "PageSize")]
    public async Task APageOutOfBounds_Returns400(string rest, string field)
    {
        var world = await FundWorld.CreateAsync("NZD");

        var problem = await FundHttp.JsonAsync(await GetAsync(world.Admin, Path(world.FundId, rest)), HttpStatusCode.BadRequest);

        problem.GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue(problem.ToString());
    }

    [Test]
    public async Task ADay_HasItsLines_AccountsByCurrency_ThenDividendsBySymbol()
    {
        var world = await CreateAsync();
        var zeta = await CustodialHttp.CreateInstrumentAsync(world.Funds.Admin, "ZETA.SIM", "USD", price: null);
        var acme = await CustodialHttp.CreateInstrumentAsync(world.Funds.Admin, "ACME.SIM", "USD", price: null);
        await FundDividends.InsertAsync(world.Usd, zeta, Start.AddDays(3), At(Start.AddDays(3)), gross: 100m, foreignTax: 0m);
        await FundDividends.InsertAsync(world.Usd, acme, Start.AddDays(4), At(Start.AddDays(4)));
        await world.RunAsync();
        var day = Start.AddDays(5);

        var item = await ReadAsync(world.Funds.Admin, Path(world.FundId, $"/{Text(day)}"));

        Fields(item).ShouldBe([
            "managedFundId", "date", "baseCurrency", "assets", "liabilities", "netAssetValue", "complete", "incompleteLines", "lines",
            "runId", "valuedAt"
        ]);
        item.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
        item.GetProperty("date").GetString().ShouldBe(Text(day));
        Figures(item).ShouldBe(("NZD", Total + 2_024.13m + 165.37m, 0m, Total + 2_024.13m + 165.37m, true, 0));
        var runs = await ReadAsync(world.Funds.Admin, ValuationRunHttp.Runs);
        item.GetProperty("runId").GetGuid().ShouldBe(ValuationRunHttp.Ids(runs).ShouldHaveSingleItem());
        item.GetProperty("valuedAt").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-10));

        var lines = item.GetProperty("lines").EnumerateArray().ToList();
        lines.Select(line => (line.GetProperty("kind").GetString(), line.GetProperty("currency").GetString(), FundHttp.Text(line, "symbol")))
            .ShouldBe([
                ("Account", "NZD", null), ("Account", "USD", null), ("DividendReceivable", "USD", "ACME.SIM"),
                ("DividendReceivable", "USD", "ZETA.SIM")
            ]);
        lines.ShouldAllBe(line =>
            line.GetProperty("side").GetString() == "Asset" && line.GetProperty("status").GetString() == "Counted");
        lines.Sum(line => line.GetProperty("value").GetDecimal()).ShouldBe(item.GetProperty("assets").GetDecimal());

        foreach (var line in lines.Take(2))
        {
            Fields(line).ShouldBe([
                "kind", "side", "accountId", "accountName", "currency", "amount", "cash", "holdingsValue", "valuationComplete",
                "unvaluedCount", "status", "fx", "value"
            ]);
        }

        lines[0].GetProperty("accountId").GetGuid().ShouldBe(world.Nzd);
        lines[0].GetProperty("accountName").GetString().ShouldBe("North Balanced Fund NZD");
        lines[0].GetProperty("fx").ValueKind.ShouldBe(JsonValueKind.Null);
        new[] { "amount", "cash", "holdingsValue", "value" }.Select(field => lines[0].GetProperty(field).GetDecimal())
            .ShouldBe([606_000m, 606_000m, 0m, 606_000m]);
        (lines[0].GetProperty("valuationComplete").GetBoolean(), lines[0].GetProperty("unvaluedCount").GetInt32()).ShouldBe((true, 0));
        lines[1].GetProperty("accountId").GetGuid().ShouldBe(world.Usd);
        lines[1].GetProperty("value").GetDecimal().ShouldBe(412_267.41m);
        ShouldBeTheRow(lines[1]);

        foreach (var line in lines.Skip(2))
        {
            Fields(line).ShouldBe([
                "kind", "side", "accountId", "accountName", "corporateActionId", "instrumentId", "symbol", "name", "exDay", "currency",
                "grossAmount", "foreignTax", "amount", "status", "fx", "value"
            ]);
            line.GetProperty("accountId").GetGuid().ShouldBe(world.Usd);
            line.GetProperty("corporateActionId").GetGuid().ShouldNotBe(Guid.Empty);
            ShouldBeTheRow(line);
        }

        lines[2].GetProperty("instrumentId").GetGuid().ShouldBe(acme);
        lines.Skip(2).Select(line => line.GetProperty("exDay").GetString()).ShouldBe([Text(Start.AddDays(4)), Text(Start.AddDays(3))]);
        new[] { "grossAmount", "foreignTax", "amount", "value" }.Select(field => lines[2].GetProperty(field).GetDecimal())
            .ShouldBe([1_440m, 216m, 1_224m, 2_024.13m]);
        new[] { "grossAmount", "foreignTax", "amount", "value" }.Select(field => lines[3].GetProperty(field).GetDecimal())
            .ShouldBe([100m, 0m, 100m, 165.37m]);
    }

    /// <summary>R14, R26: a line that is not counted shows the row that was too old, and no value.</summary>
    [Test]
    public async Task ALineThatIsNotCounted_HasNoValue_AndNamesTheRowItFound()
    {
        var world = await CreateAsync();
        await world.RunAsync();

        var item = await ReadAsync(world.Funds.Admin, Path(world.FundId, $"/{Text(Last)}"));

        Figures(item).ShouldBe(("NZD", 606_000m, 0m, 606_000m, false, 1));
        var line = item.GetProperty("lines").EnumerateArray().Last();
        (line.GetProperty("status").GetString(), line.GetProperty("amount").GetDecimal(), line.GetProperty("value").ValueKind)
            .ShouldBe(("StaleRate", 249_300m, JsonValueKind.Null));
        ShouldBeTheRow(line);
    }

    private static void ShouldBeTheRow(JsonElement line)
    {
        var fx = line.GetProperty("fx");
        (fx.GetProperty("rate").GetDecimal(), fx.GetProperty("date").GetString(), fx.GetProperty("source").GetString())
            .ShouldBe((1.6537m, Text(Start.AddDays(2)), "Frankfurter"));
    }

    [Test]
    public async Task ADayThatIsNotStored_Returns404()
    {
        var world = await CreateAsync();
        await world.RunAsync();

        foreach (var day in new[] { Start.AddDays(-1), Last.AddDays(1), Last.AddDays(400) })
        {
            (await GetAsync(world.Funds.Admin, Path(world.FundId, $"/{Text(day)}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound, Text(day));
        }
    }

    /// <summary>R1: who reads. Nobody but a SystemAdmin names a Tenant.</summary>
    [Test]
    public async Task EachRole_OnBothRoutes()
    {
        var world = await CreateAsync();
        await world.RunAsync();

        foreach (var path in new[] { Path(world.FundId), Path(world.FundId, $"/{Text(Last)}") })
        {
            foreach (var token in new[] { world.Funds.Admin, world.Funds.Officer, world.Funds.System })
            {
                (await GetAsync(token, path)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
            }

            foreach (var token in new[] { world.Funds.Adviser, world.Funds.Customer })
            {
                (await GetAsync(token, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            }

            var anonymous = await GetAsync(null, path);
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            anonymous.Headers.Location.ShouldBeNull();

            foreach (var token in new[] { world.Funds.Admin, world.Funds.Officer })
            {
                await FundHttp.ShouldRefuseAsync(
                    await GetAsync(token, $"{path}?tenantId={world.Funds.Tenant.PublicId}"), "TenantId", "TenantId cannot be set.");
            }
        }

        await ValuationRunHttp.DisableTenantAsync(world.Funds.Tenant.Id);
        (await GetAsync(world.Funds.Admin, Path(world.FundId))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetAsync(world.Funds.System, Path(world.FundId))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AFundOfAnotherTenant_AndAnUnknownOne_Return404_OnBothRoutes()
    {
        var world = await CreateAsync();
        await world.RunAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");

        foreach (var rest in new[] { "", $"/{Text(Last)}" })
        {
            foreach (var token in new[] { south.Admin, south.Officer })
            {
                (await GetAsync(token, Path(world.FundId, rest))).StatusCode.ShouldBe(HttpStatusCode.NotFound, rest);
            }

            foreach (var token in new[] { world.Funds.Admin, world.Funds.System })
            {
                (await GetAsync(token, Path(Guid.NewGuid(), rest))).StatusCode.ShouldBe(HttpStatusCode.NotFound, rest);
            }
        }
    }

    /// <summary>R27: the last day a fund valuation is stored for, on the item and on the list item.</summary>
    [Test]
    public async Task TheFundItem_HasValuedThrough_NullUntilTheFirstDayIsStored()
    {
        var world = await CreateAsync();

        async Task<List<JsonElement>> ItemsAsync() =>
        [
            await FundHttp.GetAsync(world.Funds.Admin, world.FundId),
            (await ReadAsync(world.Funds.Admin, FundHttp.Path)).GetProperty("items").EnumerateArray().Single()
        ];

        (await ItemsAsync()).ShouldAllBe(item => IsNull(item, "valuedThrough"));

        await world.RunAsync();

        (await ItemsAsync()).Select(item => FundHttp.Text(item, "valuedThrough")).ShouldBe([Text(Last), Text(Last)]);
    }
}
