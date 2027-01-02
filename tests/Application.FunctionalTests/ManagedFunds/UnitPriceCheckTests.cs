using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R5 to R8 (docs/features/fund-pricing-errors.md): a past pricing day worked out again as the books
/// stand now, beside the price that was published.</summary>
[Parallelizable]
public class UnitPriceCheckTests : TestBase
{
    /// <summary>§1.1, Monday 06-21 09:00. The days before the consolidation was entered show no difference until it is (R8).</summary>
    [Test]
    public async Task TheExample_ShowsTheTwoDaysThatWouldPriceDifferentlyNow()
    {
        var world = await BeforeTheEntryAsync();
        var before = await ChecksAsync(world.Admin, world.FundId, June(1), June(17));
        before.Select(Figures).ShouldBe([
            ("2021-06-08", 1.1059m, 1_107_560.00m, 1_107_560.00m, 1.1059m, 0.00m, false),
            ("2021-06-09", 1.1078m, 1_126_950.00m, 1_126_950.00m, 1.1078m, 0.00m, false)
        ]);
        var stored = await FundValuationDb.StoredAsync(world.FundId);

        await world.ConsolidateAsync();
        await world.RunAsync(June(14));

        // The Monday was priced at the launch price, the weekend is not priced, and the days after 06-14 are not valued.
        var items = await ChecksAsync(world.Fund.Officer, world.FundId, June(1), June(17));
        Fields(items[0]).ShouldBe([
            "date", "basis", "currency", "publishedPrice", "pricedNetAssetValue", "checkedNetAssetValue", "checkedPrice", "differencePercent",
            "thresholdPercent", "reachesThreshold", "complete", "pricingErrorId"
        ]);
        items.Select(item => FundHttp.Text(item, "date")).ShouldBe(["2021-06-08", "2021-06-09", "2021-06-10", "2021-06-11", "2021-06-14"]);
        items.Take(2).Select(Figures).ShouldBe([
            ("2021-06-08", 1.1059m, 1_107_560.00m, 1_102_160.00m, 1.1005m, 0.49m, true),
            ("2021-06-09", 1.1078m, 1_126_950.00m, 1_121_550.00m, 1.1025m, 0.48m, true)
        ]);
        items.Skip(2).ShouldAllBe(item =>
            Number(item, "checkedNetAssetValue") == Number(item, "pricedNetAssetValue") && Number(item, "differencePercent") == 0m
            && Flag(item, "reachesThreshold") == false);
        items.ShouldAllBe(item =>
            FundHttp.Text(item, "basis") == "NetAssetValue" && FundHttp.Text(item, "currency") == "NZD"
            && Number(item, "thresholdPercent") == 0.30m && Flag(item, "complete") == true
            && item.GetProperty("pricingErrorId").ValueKind == JsonValueKind.Null);

        // A check changes nothing: the stored days are as they were written.
        (await FundValuationDb.StoredAsync(world.FundId)).Take(stored.Count).Select(row => (row.Id, row.NetAssetValue))
            .ShouldBe(stored.Select(row => (row.Id, row.NetAssetValue)));
    }

    [Test]
    public async Task TheCheckOfADay_HasEachLine_AsStoredAndAsItIsNow()
    {
        var world = await BeforeTheEntryAsync();
        await world.ConsolidateAsync();

        var item = await CheckAsync(world.Admin, world.FundId, June(9));

        Fields(item).ShouldBe([
            "managedFundId", "date", "basis", "currency", "unitsOnIssue", "priceDecimals", "publishedPrice", "pricedNetAssetValue",
            "storedNetAssetValue", "checkedNetAssetValue", "checkedPrice", "differencePercent", "thresholdPercent", "reachesThreshold", "complete",
            "pricingErrorId", "checkedAt", "lines"
        ]);
        item.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
        Figures(item).ShouldBe(("2021-06-09", 1.1078m, 1_126_950.00m, 1_121_550.00m, 1.1025m, 0.48m, true));
        (Number(item, "unitsOnIssue"), Number(item, "priceDecimals"), Number(item, "storedNetAssetValue")).ShouldBe((1_017_305.7184m, 4m, 1_126_950.00m));
        item.GetProperty("checkedAt").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));

        // The assets before the liabilities; the dealing and the charges are as they were stored.
        var lines = item.GetProperty("lines").EnumerateArray().ToList();
        Fields(lines[0]).ShouldBe([
            "kind", "side", "accountId", "accountName", "currency", "storedAmount", "checkedAmount", "storedValue", "checkedValue", "difference"
        ]);
        lines.Select(Line).ShouldBe([
            ("Account", "Asset", 1_109_540.87m, 1_104_140.87m, 1_109_540.87m, 1_104_140.87m, -5_400.00m),
            ("ApplicationsReceivable", "Asset", 23_000.00m, 23_000.00m, 23_000.00m, 23_000.00m, 0m),
            ("RedemptionsPayable", "Liability", 5_529.50m, 5_529.50m, 5_529.50m, 5_529.50m, 0m),
            ("ManagementFeePayable", "Liability", 61.37m, 61.37m, 61.37m, 61.37m, 0m)
        ]);
        (lines[0].GetProperty("accountId").GetGuid(), FundHttp.Text(lines[0], "accountName"), FundHttp.Text(lines[0], "currency"))
            .ShouldBe((world.CashAccountId, "North Balanced Fund NZD", "NZD"));
        lines[3].GetProperty("accountId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    /// <summary>R7, R8: a dividend that was entered late for an earlier ex day is on one side only.</summary>
    [Test]
    public async Task ADividendThatWasEnteredLate_IsALine_WithNothingStored()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.RunAsync(2);
        var share = await CustodialHttp.CreateInstrumentAsync(world.Admin, "ACME.SIM", "NZD", price: null);
        await FundDividends.InsertAsync(world.CashAccountId, share, FundUnitWorld.Day(2), FundValuationDb.At(FundUnitWorld.Day(3)));

        var items = await ChecksAsync(world.Admin, world.FundId, FundUnitWorld.Day(0), FundUnitWorld.Day(2));
        items.Select(Figures).ShouldBe([
            (Text(FundUnitWorld.Day(1)), 1.0000m, 1_000_000m, 1_000_000m, 1.0000m, 0m, false),
            (Text(FundUnitWorld.Day(2)), 1.0000m, 1_000_000m, 1_001_224.00m, 1.0012m, -0.12m, false)
        ]);

        var lines = (await CheckAsync(world.Admin, world.FundId, FundUnitWorld.Day(2))).GetProperty("lines").EnumerateArray().Select(Line).ToList();
        lines.ShouldBe([
            ("Account", "Asset", 1_000_000m, 1_000_000m, 1_000_000m, 1_000_000m, 0m),
            ("DividendReceivable", "Asset", 0m, 1_224.00m, 0m, 1_224.00m, 1_224.00m)
        ]);
    }

    /// <summary>R7, R8, dividends R70: a dividend that was counted and is ended is on the stored side only.</summary>
    [Test]
    public async Task ADividendThatWasEnded_IsALine_WithNothingNow()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        var share = await CustodialHttp.CreateInstrumentAsync(world.Admin, "ACME.SIM", "NZD", price: null);
        await FundDividends.InsertAsync(world.CashAccountId, share, FundUnitWorld.Day(1), FundValuationDb.At(FundUnitWorld.Day(1)));
        await world.RunAsync(2);
        var id = (await CorporateActionHttp.GetAsync(world.Admin, CorporateActionHttp.Root)).GetProperty("items")[0].GetProperty("id").GetGuid();

        await CorporateActionHttp.EndAsync(world.Admin, world.SecondAdmin, id);

        (await ChecksAsync(world.Admin, world.FundId, FundUnitWorld.Day(0), FundUnitWorld.Day(2))).Select(Figures).ShouldBe([
            (Text(FundUnitWorld.Day(1)), 1.0012m, 1_001_224.00m, 1_000_000m, 1.0000m, 0.12m, false),
            (Text(FundUnitWorld.Day(2)), 1.0012m, 1_001_224.00m, 1_000_000m, 1.0000m, 0.12m, false)
        ]);
        (await CheckAsync(world.Admin, world.FundId, FundUnitWorld.Day(2))).GetProperty("lines").EnumerateArray().Select(Line).ShouldBe([
            ("Account", "Asset", 1_000_000m, 1_000_000m, 1_000_000m, 1_000_000m, 0m),
            ("DividendReceivable", "Asset", 1_224.00m, 0m, 1_224.00m, 0m, -1_224.00m)
        ]);
    }

    /// <summary>R7: without a rate the checked value is not whole, so there is no price to compare. The figure that a published
    /// stated value was worked out from is the stated one. A rate that comes later is seen.</summary>
    [Test]
    public async Task ACheckThatIsNotComplete_HasNoPrice_UntilTheRateIsThere()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.AddDollarsAsync(1, 3_500m);
        await world.RunAsync(1);
        var day = FundUnitWorld.Day(1);
        (await FundUnitHttp.DecideAsync(world.Admin, world.FundId, day, "stated-value", new { netAssetValue = 1_005_000m, reason = "The rate of the bank." }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FundUnitHttp.DecideAsync(world.SecondAdmin, world.FundId, day, "stated-value/approve")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await CheckAsync(world.Admin, world.FundId, day);

        (FundHttp.Text(item, "basis"), Number(item, "publishedPrice"), Number(item, "pricedNetAssetValue"), Number(item, "storedNetAssetValue"))
            .ShouldBe(("StatedValue", 1.0050m, 1_005_000m, 1_000_000m));
        (Flag(item, "complete"), Number(item, "checkedNetAssetValue"), Number(item, "checkedPrice"), Number(item, "differencePercent"), Flag(item, "reachesThreshold"))
            .ShouldBe((false, 1_000_000m, null, null, null));
        item.GetProperty("lines").EnumerateArray().Select(Line).Last().ShouldBe(("Account", "Asset", 3_500m, 3_500m, null, null, 0m));

        await ValuationHttp.AddRateAsync("USD", "NZD", day, 1.6m);
        var later = await CheckAsync(world.Admin, world.FundId, day);
        (Flag(later, "complete"), Number(later, "checkedNetAssetValue"), Number(later, "checkedPrice"), Number(later, "differencePercent"), Flag(later, "reachesThreshold"))
            .ShouldBe((true, 1_005_600m, 1.0056m, -0.06m, false));
        later.GetProperty("lines").EnumerateArray().Select(Line).Last().ShouldBe(("Account", "Asset", 3_500m, 3_500m, null, 5_600m, 5_600m));
    }

    [Test]
    public async Task ARange_IsRequired_AndCoversAtMost31Days()
    {
        var world = await FundUnitWorld.CreateAsync(unit: false);

        foreach (var (query, field, message) in new[]
                 {
                     ("?to=2021-06-30", "From", "From must be a date as yyyy-MM-dd."),
                     ("?from=2021-06-01", "To", "To must be a date as yyyy-MM-dd."),
                     ("?from=monday&to=2021-06-30", "From", "From must be a date as yyyy-MM-dd."),
                     ("?from=2021-06-02&to=2021-06-01", "From", "From must not be after To."),
                     ("?from=2021-06-01&to=2021-07-02", "To", "A check covers at most 31 days.")
                 })
        {
            await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Get, ChecksPath(world.FundId, query), world.Admin), field, message);
        }

        // A fund with no unit has no price, so nothing to check.
        (await ChecksAsync(world.Admin, world.FundId, new DateOnly(2021, 6, 1), new DateOnly(2021, 7, 1))).ShouldBeEmpty();
    }

    [Test]
    public async Task ADayWithNoCheck_Returns404_AndAMalformedOne400()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.ChangeAsync(2, 100_000m);
        await world.RunAsync(2);

        // The launch, a price that is held, a day that is not worked out, and a Saturday.
        foreach (var day in new[] { 0, 2, 3, 5 })
        {
            (await TenantHttp.Send(HttpMethod.Get, ChecksPath(world.FundId, "/" + Text(FundUnitWorld.Day(day))), world.Admin))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound, day.ToString());
        }

        (await ChecksAsync(world.Admin, world.FundId, FundUnitWorld.Day(0), FundUnitWorld.Day(6))).Select(item => FundHttp.Text(item, "date"))
            .ShouldBe([Text(FundUnitWorld.Day(1))]);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, ChecksPath(world.FundId, "/2021-02-30"), world.Admin), "Date", "Date must be a date as yyyy-MM-dd.");
    }

    [Test]
    public async Task EachRole_OnTheChecks()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.RunAsync(1);
        var south = await FundWorld.ForAsync("South Co", "south-co");

        foreach (var path in new[]
                 {
                     ChecksPath(world.FundId, FundUnitWorld.Day(0), FundUnitWorld.Day(1)), ChecksPath(world.FundId, "/" + Text(FundUnitWorld.Day(1)))
                 })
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
            (await TenantHttp.Send(HttpMethod.Get, path, south.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            var named = path + (path.Contains('?') ? "&" : "?") + $"tenantId={world.Fund.Tenant.PublicId}";
            await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Get, named, world.Admin), "TenantId", "TenantId cannot be set.");
        }
    }

    private static (string?, decimal?, decimal?, decimal?, decimal?, decimal?, bool?) Figures(JsonElement item) =>
        (FundHttp.Text(item, "date"), Number(item, "publishedPrice"), Number(item, "pricedNetAssetValue"), Number(item, "checkedNetAssetValue"),
            Number(item, "checkedPrice"), Number(item, "differencePercent"), Flag(item, "reachesThreshold"));

    private static (string?, string?, decimal?, decimal?, decimal?, decimal?, decimal?) Line(JsonElement line) =>
        (FundHttp.Text(line, "kind"), FundHttp.Text(line, "side"), Number(line, "storedAmount"), Number(line, "checkedAmount"),
            Number(line, "storedValue"), Number(line, "checkedValue"), Number(line, "difference"));
}
