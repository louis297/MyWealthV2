using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund units R41 to R43 and R47 (docs/features/fund-units.md): the unit on the fund item, the list of the prices and
/// the price of a day.</summary>
[Parallelizable]
public class UnitPriceReadTests : TestBase
{
    private const string Reason = "NEWCO.SIM: 100 shares at 35.00 USD, the price of the broker's contract note of 11 February";

    private static List<string> Fields(JsonElement item) => item.EnumerateObject().Select(field => field.Name).ToList();

    private static async Task<JsonElement> ReadAsync(string token, string path) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, token), HttpStatusCode.OK);

    private static string ListPath(Guid fundId, string query = "") => $"{FundHttp.Path}/{fundId}/unit-prices{query}";

    private static async Task<List<string?>> DatesAsync(FundUnitWorld world, string query) =>
        (await ReadAsync(world.Admin, ListPath(world.FundId, query))).GetProperty("items").EnumerateArray()
        .Select(item => FundHttp.Text(item, "date")).ToList();

    private static string Text(int day) => Day(day).ToString("yyyy-MM-dd");

    private static decimal? Number(JsonElement item, string field) =>
        item.GetProperty(field) is { ValueKind: not JsonValueKind.Null } value ? value.GetDecimal() : null;

    private static List<string?> Names(JsonElement item, string field) =>
        item.GetProperty(field).EnumerateArray().Select(value => value.GetString()).ToList();

    /// <summary>The Monday to the Wednesday priced, and the Thursday held: its fund valuation is incomplete and its price
    /// moved -6.42%.</summary>
    private static async Task<FundUnitWorld> HeldAsync()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.ChangeAsync(1, 4_180m);
        await world.ChangeAsync(3, -64_430.80m);
        await world.AddDollarsAsync(3, 3_500m);
        await world.RunAsync(3);
        return world;
    }

    [Test]
    public async Task TheList_HasTheNewestDayFirst_AndTakesItsFilters()
    {
        var world = await HeldAsync();

        var list = await ReadAsync(world.Admin, ListPath(world.FundId));

        (list.GetProperty("page").GetInt32(), list.GetProperty("pageSize").GetInt32(), list.GetProperty("totalCount").GetInt32()).ShouldBe((1, 20, 4));
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Fields(items[0]).ShouldBe([
            "date", "status", "basis", "currency", "price", "workedOutPrice", "netAssetValue", "unitsOnIssue", "movePercent", "holdReasons",
            "pricingError"
        ]);
        items.Select(item => (
                FundHttp.Text(item, "date"), FundHttp.Text(item, "status"), FundHttp.Text(item, "basis"), Number(item, "price"),
                Number(item, "workedOutPrice"), Number(item, "movePercent")))
            .ShouldBe([
                (Text(3), "Held", "NetAssetValue", null, 0.9397m, -6.42m),
                (Text(2), "Published", "NetAssetValue", 1.0042m, 1.0042m, 0.00m),
                (Text(1), "Published", "NetAssetValue", 1.0042m, 1.0042m, 0.42m),
                (Text(0), "Published", "Launch", 1.0000m, null, null)
            ]);
        items.ShouldAllBe(item => item.GetProperty("currency").GetString() == "NZD");
        (Number(items[0], "netAssetValue"), Number(items[0], "unitsOnIssue")).ShouldBe((939_749.20m, 1_000_000m));
        Names(items[0], "holdReasons").ShouldBe(["IncompleteValuation", "PriceMove"]);
        Names(items[1], "holdReasons").ShouldBeEmpty();

        (await DatesAsync(world, "?status=Held")).ShouldBe([Text(3)]);
        (await DatesAsync(world, "?status=held,%20NotPriced")).ShouldBe([Text(3)]);
        (await DatesAsync(world, "?status=Published,Held&pageSize=1&page=2")).ShouldBe([Text(2)]);
        (await DatesAsync(world, $"?from={Text(1)}&to={Text(2)}")).ShouldBe([Text(2), Text(1)]);
        (await DatesAsync(world, $"?from={Text(4)}")).ShouldBeEmpty();
    }

    [Test]
    public async Task ABadFilter_IsNamed_AndAFundWithNoUnit_HasAnEmptyPage()
    {
        var world = await FundUnitWorld.CreateAsync(unit: false);

        (await DatesAsync(world, "")).ShouldBeEmpty();
        foreach (var (query, field, message) in new[]
                 {
                     ("?status=Open", "Status", "Status must be one or more of Held, Published, NotPriced, comma-separated."),
                     ("?status=1", "Status", "Status must be one or more of Held, Published, NotPriced, comma-separated."),
                     ("?from=monday", "From", "From must be a date as yyyy-MM-dd."),
                     ("?to=2027-2-1", "To", "To must be a date as yyyy-MM-dd."),
                     ("?from=2027-02-02&to=2027-02-01", "From", "From must not be after To.")
                 })
        {
            await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Get, ListPath(world.FundId, query), world.Admin), field, message);
        }

        foreach (var query in new[] { "?page=0", "?pageSize=0", "?pageSize=101" })
        {
            (await TenantHttp.Send(HttpMethod.Get, ListPath(world.FundId, query), world.Admin)).StatusCode.ShouldBe(HttpStatusCode.BadRequest, query);
        }
    }

    /// <summary>§8.1: a held day with a stated value, and the same day after its approval.</summary>
    [Test]
    public async Task ThePriceOfADay_HasWhatWasWorkedOut_WhatWasStated_AndWhatWasDecided()
    {
        var world = await HeldAsync();
        var path = PricePath(world.FundId, Day(3));
        var held = await ReadAsync(world.Admin, path);

        Fields(held).ShouldBe([
            "managedFundId", "date", "status", "basis", "currency", "priceDecimals", "unitsOnIssue", "netAssetValue", "valuationComplete",
            "workedOutPrice", "previous", "movePercent", "priceMoveLimitPercent", "holdReasons", "allowed", "statedValue", "price",
            "publishedAt", "decision", "pricingError", "runId", "workedOutAt", "rowVersion"
        ]);
        held.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
        (FundHttp.Text(held, "date"), FundHttp.Text(held, "status"), FundHttp.Text(held, "basis"), FundHttp.Text(held, "currency"))
            .ShouldBe((Text(3), "Held", "NetAssetValue", "NZD"));
        (held.GetProperty("priceDecimals").GetInt32(), Number(held, "priceMoveLimitPercent"), held.GetProperty("valuationComplete").GetBoolean())
            .ShouldBe((4, 5.00m, false));
        var previous = held.GetProperty("previous");
        (FundHttp.Text(previous, "date"), Number(previous, "price")).ShouldBe((Text(2), 1.0042m));
        Names(held, "allowed").ShouldBe(["StateValue", "PassOver"]);
        foreach (var field in new[] { "statedValue", "price", "publishedAt", "decision" })
        {
            held.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        var run = (await ReadAsync(world.Admin, ValuationRunHttp.Runs)).GetProperty("items").EnumerateArray().First();
        held.GetProperty("runId").GetGuid().ShouldBe(run.GetProperty("id").GetGuid());
        held.GetProperty("workedOutAt").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-10));

        // The rowVersion of the read is the one a decision takes.
        await DecideWithReadAsync(world, world.Admin, "stated-value", held, new { netAssetValue = 1_012_560.34m, reason = Reason });
        var stated = await ReadAsync(world.Fund.Officer, path);
        FundHttp.Text(stated, "status").ShouldBe("Held");
        ShouldBeStated(stated.GetProperty("statedValue"));
        await DecideWithReadAsync(world, world.SecondAdmin, "stated-value/approve", stated, null);

        var published = await ReadAsync(world.Fund.System, path);
        (FundHttp.Text(published, "status"), FundHttp.Text(published, "basis"), Number(published, "price"), Number(published, "movePercent"))
            .ShouldBe(("Published", "StatedValue", 1.0126m, 0.84m));
        (Number(published, "workedOutPrice"), Number(published, "netAssetValue")).ShouldBe((0.9397m, 939_749.20m));
        Names(published, "holdReasons").ShouldBe(["IncompleteValuation", "PriceMove"]);
        Names(published, "allowed").ShouldBeEmpty();
        ShouldBeStated(published.GetProperty("statedValue"));
        var decision = published.GetProperty("decision");
        Fields(decision).ShouldBe(["kind", "reason", "decidedBy", "decidedAt"]);
        (FundHttp.Text(decision, "kind"), FundHttp.Text(decision, "reason")).ShouldBe(("StatedValueApproved", Reason));
        FundHttp.Text(decision.GetProperty("decidedBy"), "name").ShouldBe("Tia Admin");
        published.GetProperty("publishedAt").GetDateTimeOffset().ShouldBe(decision.GetProperty("decidedAt").GetDateTimeOffset());

        static void ShouldBeStated(JsonElement value)
        {
            Fields(value).ShouldBe(["netAssetValue", "price", "movePercent", "reason", "statedBy", "statedAt"]);
            (Number(value, "netAssetValue"), Number(value, "price"), Number(value, "movePercent"), FundHttp.Text(value, "reason"))
                .ShouldBe((1_012_560.34m, 1.0126m, 0.84m, Reason));
            Fields(value.GetProperty("statedBy")).ShouldBe(["id", "name"]);
            FundHttp.Text(value.GetProperty("statedBy"), "name").ShouldBe("Tess Admin");
        }
    }

    [Test]
    public async Task ADayWithNoRecord_Returns404_AndAMalformedOne400()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.RunAsync(5);

        // The Saturday is not a pricing day, and the Sunday is not worked out.
        foreach (var day in new[] { 5, 6 })
        {
            (await TenantHttp.Send(HttpMethod.Get, PricePath(world.FundId, Day(day)), world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, ListPath(world.FundId) + "/2027-02-30", world.Admin), "Date", "Date must be a date as yyyy-MM-dd.");
    }

    /// <summary>R41, on the item and in the list.</summary>
    [Test]
    public async Task TheFund_ShowsItsUnit_ItsLastPrice_AndTheDayThatIsHeld()
    {
        var world = await FundUnitWorld.CreateAsync(unit: false);
        foreach (var fund in await FundItemsAsync(world))
        {
            fund.GetProperty("unit").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        var instrument = await SetUpAsync(world.Admin, world.FundId);
        foreach (var fund in await FundItemsAsync(world))
        {
            var unit = fund.GetProperty("unit");
            unit.ValueKind.ShouldBe(JsonValueKind.Object);
            Fields(unit).ShouldBe([
                "instrumentId", "symbol", "launchPrice", "pricedThrough", "heldDate", "lastPrice", "unitsOnIssue", "dealtThrough", "waitingInstructions",
                "openPricingErrors"
            ]);
            unit.GetProperty("instrumentId").GetGuid().ShouldBe(instrument);
            (FundHttp.Text(unit, "symbol"), Number(unit, "launchPrice"), Number(unit, "unitsOnIssue")).ShouldBe(("NBF", 1m, 0m));
            new[] { "pricedThrough", "heldDate", "lastPrice" }.ShouldAllBe(field => unit.GetProperty(field).ValueKind == JsonValueKind.Null);
        }

        await world.LaunchAsync();
        await world.ChangeAsync(1, 4_180m);
        await world.ChangeAsync(2, 60_000m);
        await world.RunAsync(2);
        foreach (var fund in await FundItemsAsync(world))
        {
            var unit = fund.GetProperty("unit");
            (FundHttp.Text(unit, "pricedThrough"), FundHttp.Text(unit, "heldDate"), Number(unit, "unitsOnIssue")).ShouldBe((Text(1), Text(2), 1_000_000m));
            var price = unit.GetProperty("lastPrice");
            Fields(price).ShouldBe(["date", "price"]);
            (FundHttp.Text(price, "date"), Number(price, "price")).ShouldBe((Text(1), 1.0042m));
        }
    }

    /// <summary>R1 on the reads of the prices and of the register.</summary>
    [Test]
    public async Task EachRole_OnEveryRead()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.RunAsync(0);
        var south = await FundWorld.ForAsync("South Co", "south-co");
        var root = $"{FundHttp.Path}/{world.FundId}";

        foreach (var path in new[] { $"{root}/unit-prices", $"{root}/unit-prices/{Text(0)}", $"{root}/unit-register", $"{root}/unit-register/lines" })
        {
            foreach (var token in new[] { world.Admin, world.Fund.Officer, world.Fund.System })
            {
                (await TenantHttp.Send(HttpMethod.Get, path, token)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
            }

            foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer })
            {
                (await TenantHttp.Send(HttpMethod.Get, path, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            }

            (await TenantHttp.Send(HttpMethod.Get, path, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            foreach (var token in new[] { south.Admin, south.Officer })
            {
                (await TenantHttp.Send(HttpMethod.Get, path, token)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            }

            (await TenantHttp.Send(HttpMethod.Get, path.Replace(world.FundId.ToString(), Guid.NewGuid().ToString()), world.Fund.System))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            foreach (var token in new[] { world.Admin, world.Fund.Officer })
            {
                await FundHttp.ShouldRefuseAsync(
                    await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={world.Fund.Tenant.PublicId}", token), "TenantId", "TenantId cannot be set.");
            }
        }
    }

    private static async Task<List<JsonElement>> FundItemsAsync(FundUnitWorld world) =>
    [
        await FundHttp.GetAsync(world.Admin, world.FundId),
        (await ReadAsync(world.Admin, FundHttp.Path)).GetProperty("items").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == world.FundId)
    ];

    private static async Task DecideWithReadAsync(FundUnitWorld world, string token, string action, JsonElement read, object? with)
    {
        var body = (with?.GetType().GetProperties() ?? []).ToDictionary(field => field.Name, field => field.GetValue(with));
        body["rowVersion"] = FundHttp.Text(read, "rowVersion");
        var response = await TenantHttp.Send(HttpMethod.Post, PricePath(world.FundId, Day(3), action), token, body);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }
}
