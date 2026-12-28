using System.Net;
using System.Text.Json;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUpdateHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUpdateWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-update R1, R16 to R29 and R45 (docs/features/fund-update.md): the quarter ends of a fund and the figures of one, with
/// §1.1 28 years early.</summary>
[Parallelizable]
public class FundUpdateFiguresRouteTests : TestBase
{
    private static readonly string[] Parts =
    [
        "fund", "returns", "yearlyReturns", "sinceStart", "lastTenYears", "fundCharges", "example", "actualMix", "targetMix", "topAssets", "riskIndicator",
        "marketIndex", "pricingErrors", "notes", "missing"
    ];

    /// <summary>§8.1: each part, as it is written there.</summary>
    [Test]
    public async Task TheFiguresOfTheExample_AreReadByEachRole()
    {
        var world = await FundUpdateWorld.WithFiguresAsync();
        var mix = await AddMixAsync(world.Admin, world.FundId);
        (await PutSettingsAsync(world.Admin, world.FundId, SettingsBody())).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var token in new[] { world.Admin, world.Fund.Officer, world.Fund.System })
        {
            var item = await ReadAsync(token, UpdatesPath(world.FundId, "/2000-03-31"));

            Fields(item).ShouldBe(
                ["managedFundId", "name", "symbol", "currency", "quarterEnd", "ready", "notReady", .. Parts, "settings", "releases"]);
            item.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
            new[] { "name", "symbol", "currency", "quarterEnd", "notReady" }.Select(field => FundHttp.Text(item, field))
                .ShouldBe(["North Balanced Fund", "NBF", "NZD", "2000-03-31", null]);
            Flag(item, "ready").ShouldBe(true);
            ShouldBe(item, "fund", """{"netAssetValue":838687.04,"totalValue":838687,"valuationComplete":true,"startDate":"1999-02-01","firstPriceDay":"1999-02-01"}""");
            ShouldBe(item, "returns", """{"afterTaxStatus":"Ok","taxFrom":"1999-12-29","pastYear":{"from":"1999-04-01","to":"2000-03-31","afterTaxPercent":3.18,"beforeTaxPercent":3.30},"fiveYears":null}""");
            ShouldBe(item, "yearlyReturns", """[{"yearEnd":"2000-03-31","afterTaxPercent":3.18,"beforeTaxPercent":3.30}]""");
            ShouldBe(item, "sinceStart", """{"firstPriceDay":"1999-02-01","dayCount":424,"annualised":true,"afterTaxPercent":4.06,"beforeTaxPercent":4.16}""");
            ShouldBe(item, "lastTenYears", "null");
            ShouldBe(item, "fundCharges", """{"from":"1999-04-01","to":"2000-03-31","days":366,"estimate":false,"complete":true,"averageNetAssetValue":980000.00,"managementFee":9842.17260274,"expenses":7351,"totalPercent":1.75,"managementAndAdministrationPercent":1.75,"managersBasicFeePercent":1.00,"otherManagementAndAdministrationPercent":0.75,"performanceBasedFeesPercent":0.00}""");
            ShouldBe(item, "example", """{"amount":10000,"from":"1999-04-01","to":"2000-03-31","returnAfterCharges":330.05,"returnPercent":3.30,"otherCharges":0,"returnAfterTax":317.90}""");
            ShouldBe(item, "actualMix", """{"total":840102.36,"complete":true,"categories":[{"category":"CashAndCashEquivalents","value":116440,"percent":13.86},{"category":"InternationalFixedInterest","value":26560,"percent":3.16},{"category":"AustralasianEquities","value":396000,"percent":47.14},{"category":"InternationalEquities","value":199200,"percent":23.71},{"category":"ListedProperty","value":84000,"percent":10},{"category":"Other","value":1302.36,"percent":0.16},{"category":"Unknown","value":16600,"percent":1.98}]}""");
            var target = item.GetProperty("targetMix");
            (target.GetProperty("id").GetGuid(), FundHttp.Text(target, "effectiveFrom"), target.GetProperty("rows").GetArrayLength()).ShouldBe((mix, null, 5));
            var top = item.GetProperty("topAssets");
            Number(top, "totalPercent").ShouldBe(100.01m);
            top.GetProperty("items").EnumerateArray().Select(row => (
                    FundHttp.Text(row, "name"), FundHttp.Text(row, "symbol"), FundHttp.Text(row, "country"), FundHttp.Text(row, "type"),
                    Number(row, "value"), Number(row, "percentOfNetAssetValue")))
                .ShouldBe(
                [
                    ("Koru Holdings", "KORU", "NZ", "AustralasianEquities", 396_000m, 47.22m),
                    ("Acme Corporation", "ACME.SIM", "US", "InternationalEquities", 159_360m, 19.00m),
                    ("Cash (NZD)", null, null, "CashAndCashEquivalents", 109_800m, 13.09m),
                    ("Haven Property", "HAVEN", "NZ", "ListedProperty", 84_000m, 10.02m),
                    ("World Fund", "WORLD.SIM", "US", "DiversifiedFund", 66_400m, 7.92m),
                    ("Newco", "NEWCO.SIM", null, "Unknown", 16_600m, 1.98m),
                    ("Cash (USD)", null, null, "CashAndCashEquivalents", 6_640m, 0.79m)
                ]);
            top.GetProperty("items").EnumerateArray().Count(row => row.GetProperty("instrumentId").ValueKind == JsonValueKind.String).ShouldBe(5);
            ShouldBe(item, "riskIndicator", """{"category":4,"annualisedStandardDeviationPercent":6.84,"weeks":60,"from":"1999-02-05","to":"2000-03-31","basis":"FundReturnsShort","stated":null}""");
            ShouldBe(item, "marketIndex", "null");
            ShouldBe(item, "pricingErrors", "[]");
            ShouldBe(item, "notes", """["ReturnsFromUnitPrices","NoMarketIndex","TaxFrom","ChargesOfUnderlyingFunds","RiskShortHistory","MixUnknown","MixOther","Country"]""");
            ShouldBe(item, "missing", "[]");
            ShouldBe(item, "releases", "[]");
            FundHttp.Text(item.GetProperty("settings"), "schemeName").ShouldBe("Demo Wealth Investment Funds");
        }
    }

    /// <summary>R17: a new asset category changes the mix and the types, and no return, no charge and no risk indicator.</summary>
    [Test]
    public async Task ANewAssetCategory_ChangesTheMixAndNothingElse()
    {
        var world = await FundUpdateWorld.WithFiguresAsync();
        var path = UpdatesPath(world.FundId, "/2000-03-31");
        var before = await ReadAsync(world.Admin, path);
        var newco = before.GetProperty("topAssets").GetProperty("items").EnumerateArray()
            .Single(row => FundHttp.Text(row, "symbol") == "NEWCO.SIM").GetProperty("instrumentId").GetGuid();

        await CategoriseAsync(newco, (AssetCategory.Commodities, 100));

        var after = await ReadAsync(world.Admin, path);
        after.GetProperty("actualMix").GetProperty("categories").EnumerateArray().Select(row => FundHttp.Text(row, "category"))
            .ShouldBe(["CashAndCashEquivalents", "InternationalFixedInterest", "AustralasianEquities", "InternationalEquities", "ListedProperty", "Commodities", "Other"]);
        foreach (var part in new[] { "fund", "returns", "yearlyReturns", "sinceStart", "fundCharges", "example", "riskIndicator" })
        {
            after.GetProperty(part).GetRawText().ShouldBe(before.GetProperty(part).GetRawText(), part);
        }
    }

    /// <summary>R27: the firm's own category stands beside the one that the platform worked out.</summary>
    [Test]
    public async Task AStatedRiskCategory_IsBesideTheOneWorkedOut()
    {
        var world = await FundUpdateWorld.WithFiguresAsync();
        await PutSettingsAsync(world.Admin, world.FundId, SettingsBody(new { statedRiskCategory = new { category = 5, basis = "An index." } }));

        var item = await ReadAsync(world.Admin, UpdatesPath(world.FundId, "/2000-03-31"));

        Number(item.GetProperty("riskIndicator"), "category").ShouldBe(4);
        ShouldBe(item.GetProperty("riskIndicator"), "stated", """{"category":5,"basis":"An index."}""");
        item.GetProperty("notes").EnumerateArray().Select(note => note.GetString()).ShouldContain("RiskStated");
        ShouldBe(item, "missing", """["TargetMix"]""");
    }

    /// <summary>R16, R45: the last quarter end that has come is first, and each says what it waits for.</summary>
    [Test]
    public async Task TheQuarterEnds_AreListed_AndSayWhatTheyWaitFor()
    {
        var world = await FundUpdateWorld.CreateAsync();

        await world.SetThroughAsync(QuarterEnd, attributed: new DateOnly(2000, 3, 30));
        var all = await QuartersAsync(world);
        all[0].QuarterEnd.ShouldBe(LastQuarterEnd());
        all[0].NotReady.ShouldBe("NotDealt");
        all[^6..].ShouldBe(
        [
            ("2000-06-30", false, "NotDealt"), ("2000-03-31", false, "NotAttributed"), ("1999-12-31", true, null), ("1999-09-30", true, null),
            ("1999-06-30", true, null), ("1999-03-31", true, null)
        ]);
        var page = await ReadAsync(world.Admin, UpdatesPath(world.FundId, "?page=2&pageSize=1"));
        FundHttp.Text(page.GetProperty("items")[0], "quarterEnd").ShouldBe(all[1].QuarterEnd);
        Fields(page.GetProperty("items")[0]).ShouldBe(["quarterEnd", "ready", "notReady", "release"]);
        Number(page, "totalCount").ShouldBe(all.Count);

        var waiting = await ReadAsync(world.Admin, UpdatesPath(world.FundId, "/2000-03-31"));
        (Flag(waiting, "ready"), FundHttp.Text(waiting, "notReady")).ShouldBe((false, "NotAttributed"));
        Parts.ShouldAllBe(part => waiting.GetProperty(part).ValueKind == JsonValueKind.Null);
        waiting.GetProperty("settings").ValueKind.ShouldBe(JsonValueKind.Object);
        ShouldBe(waiting, "releases", "[]");
    }

    /// <summary>R16: a fund with a unit and no price yet has quarter ends from its start day, and one with no unit has none.</summary>
    [Test]
    public async Task AFundWithNoPriceYet_WaitsForOne()
    {
        var fund = await FundWorld.CreateAsync();
        var none = await ReadAsync(fund.Admin, UpdatesPath(fund.FundId));
        (none.GetProperty("items").GetArrayLength(), Number(none, "totalCount")).ShouldBe((0, 0));
        (await GetAsync(fund.Admin, UpdatesPath(fund.FundId, $"/{LastQuarterEnd()}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await FundValuationDb.StartOnAsync(fund.FundId, new DateOnly(2020, 2, 3));
        await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId);
        var items = await QuartersAsync(new FundUpdateWorld(fund));
        items[^1].ShouldBe(("2020-03-31", false, "NoPrice"));
        items.ShouldAllBe(row => row.NotReady == "NoPrice");
        FundHttp.Text(await ReadAsync(fund.Admin, UpdatesPath(fund.FundId, "/2020-03-31")), "notReady").ShouldBe("NoPrice");
    }

    [Test]
    public async Task ADayThatIsNoQuarterEndOfTheFund_IsNotFound()
    {
        var world = await FundUpdateWorld.CreateAsync();
        var next = PricingErrorHttp.Text(DateOnly.Parse(LastQuarterEnd()).AddDays(1).AddMonths(3).AddDays(-1));

        foreach (var day in new[] { "2000-03-30", "2000-04-30", "1998-12-31", next })
        {
            (await GetAsync(world.Admin, UpdatesPath(world.FundId, $"/{day}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound, day);
        }

        await FundHttp.ShouldRefuseAsync(
            await GetAsync(world.Admin, UpdatesPath(world.FundId, "/soon")), "QuarterEnd", "QuarterEnd must be a date as yyyy-MM-dd.");
    }

    /// <summary>R1: 401 without a token, 403 for an Adviser and a Customer, 404 for another Tenant.</summary>
    [Test]
    public async Task OthersCannotReadThem()
    {
        var world = await FundUpdateWorld.CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");

        foreach (var path in new[] { UpdatesPath(world.FundId), UpdatesPath(world.FundId, "/1999-12-31") })
        {
            foreach (var (token, expected) in new[]
                     {
                         (null, HttpStatusCode.Unauthorized), (world.Fund.Adviser, HttpStatusCode.Forbidden), (world.Fund.Customer, HttpStatusCode.Forbidden),
                         (south.Admin, HttpStatusCode.NotFound)
                     })
            {
                (await GetAsync(token, path)).StatusCode.ShouldBe(expected, path);
            }
        }
    }

    private static async Task<List<(string QuarterEnd, bool Ready, string? NotReady)>> QuartersAsync(FundUpdateWorld world)
    {
        List<(string, bool, string?)> rows = [];
        for (var page = 1; ; page++)
        {
            var items = (await ReadAsync(world.Admin, UpdatesPath(world.FundId, $"?page={page}&pageSize=100"))).GetProperty("items").EnumerateArray().ToList();
            rows.AddRange(items.Select(row => (FundHttp.Text(row, "quarterEnd")!, Flag(row, "ready")!.Value, FundHttp.Text(row, "notReady"))));
            if (items.Count < 100)
            {
                return rows;
            }
        }
    }

    /// <summary>The last quarter end on or before today.</summary>
    private static string LastQuarterEnd()
    {
        var today = FundChargeHttp.Today;
        var end = new DateOnly(today.Year, ((today.Month - 1) / 3 * 3) + 1, 1).AddMonths(3).AddDays(-1);
        return PricingErrorHttp.Text(end <= today ? end : new DateOnly(today.Year, ((today.Month - 1) / 3 * 3) + 1, 1).AddDays(-1));
    }

    /// <summary>The part has the fields of <paramref name="expected"/> in their order, and the same values: a number is compared as a
    /// number.</summary>
    private static void ShouldBe(JsonElement item, string field, string expected)
    {
        using var json = JsonDocument.Parse(expected);
        Same(item.GetProperty(field), json.RootElement).ShouldBeTrue($"{field}: {item.GetProperty(field).GetRawText()}");

        static bool Same(JsonElement actual, JsonElement wanted) => (actual.ValueKind == wanted.ValueKind) && actual.ValueKind switch
        {
            JsonValueKind.Number => actual.GetDecimal() == wanted.GetDecimal(),
            JsonValueKind.Object => actual.EnumerateObject().Select(row => row.Name).SequenceEqual(wanted.EnumerateObject().Select(row => row.Name))
                                    && actual.EnumerateObject().All(row => Same(row.Value, wanted.GetProperty(row.Name))),
            JsonValueKind.Array => actual.GetArrayLength() == wanted.GetArrayLength()
                                   && actual.EnumerateArray().Zip(wanted.EnumerateArray()).All(pair => Same(pair.First, pair.Second)),
            _ => actual.GetRawText() == wanted.GetRawText()
        };
    }
}
