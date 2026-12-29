using System.Net;
using System.Text.Json;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundLimitHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundLimitWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-limits R1, R31 (docs/features/fund-limits.md): the checks of a fund by their routes, on the week of §1.1.</summary>
[Parallelizable]
public class FundLimitCheckRouteTests : TestBase
{
    [Test]
    public async Task TheList_HasTheLatestDayFirst_WithItsFilters()
    {
        var world = await CreateAsync();
        await world.RunAsync(Wednesday);

        var list = await ReadAsync(world.Admin, LimitChecksPath(world.FundId, "?pageSize=4"));

        (Number(list, "page"), Number(list, "pageSize"), Number(list, "totalCount")).ShouldBe((1, 4, 6));
        var first = list.GetProperty("items")[0];
        Fields(first).ShouldBe(
        [
            "date", "complete", "lineCount", "outsideCount", "notCheckedCount", "unitsOnIssue", "investorCount", "largestInvestorPercent", "unknownPercent"
        ]);
        (FundHttp.Text(first, "date"), first.GetProperty("complete").GetBoolean(), Number(first, "lineCount"), Number(first, "outsideCount"), Number(first, "notCheckedCount"))
            .ShouldBe((Text(Wednesday), true, 8, 3, 0));
        (Number(first, "unitsOnIssue"), Number(first, "investorCount"), Number(first, "largestInvestorPercent"), Number(first, "unknownPercent"))
            .ShouldBe((812_400m, 2, 56.9178m, 0m));

        (await DaysAsync("?outsideOnly=true")).ShouldBe([Wednesday, Tuesday, Monday]);
        (await DaysAsync("?outsideOnly=false")).Count.ShouldBe(6);
        (await DaysAsync($"?from={Text(Sunday)}&to={Text(Monday)}")).ShouldBe([Monday, Sunday]);
        (await DaysAsync("?pageSize=4&page=2")).ShouldBe([Friday.AddDays(1), Friday]);

        async Task<List<DateOnly>> DaysAsync(string query) =>
            [.. (await ReadAsync(world.Admin, LimitChecksPath(world.FundId, query))).GetProperty("items").EnumerateArray().Select(row => DateOnly.Parse(FundHttp.Text(row, "date")!))];
    }

    /// <summary>§1.1, §8.1: the Monday, with the breaches its lines opened and the Customers at 5% or more.</summary>
    [Test]
    public async Task TheItem_HasTheLinesAndTheLargeInvestors()
    {
        var world = await CreateAsync();
        await world.RunAsync(Monday);
        var breaches = await FundLimitDb.BreachesAsync(world.FundId);

        var item = await ReadAsync(world.Fund.Officer, LimitChecksPath(world.FundId, $"/{Text(Monday)}"));

        Fields(item).ShouldBe(
        [
            "managedFundId", "date", "complete", "unitsOnIssue", "investorCount", "largestInvestorPercent", "investorsAtFivePercent", "mixTotal", "unknownPercent",
            "targetMix", "lines", "largeInvestors"
        ]);
        (item.GetProperty("managedFundId").GetGuid(), FundHttp.Text(item, "date"), Number(item, "investorsAtFivePercent"), Number(item, "mixTotal"))
            .ShouldBe((world.FundId, Text(Monday), 2, 872_640m));
        (item.GetProperty("targetMix").GetProperty("id").GetGuid(), FundHttp.Text(item.GetProperty("targetMix"), "effectiveFrom")).ShouldBe((world.Mix, null));
        var lines = item.GetProperty("lines").EnumerateArray().ToList();
        lines.Count.ShouldBe(8);
        lines[0].GetRawText().ShouldBe(
            """{"kind":"MixRange","group":"InvestmentPolicy","category":"CashAndCashEquivalents","measured":12.22,"min":5,"max":20,"status":"Inside","reason":null,"breachId":null}""");
        lines[2].GetRawText().ShouldBe(
            $$"""{"kind":"MixRange","group":"InvestmentPolicy","category":"AustralasianEquities","measured":50.19,"min":35,"max":50,"status":"Outside","reason":null,"breachId":"{{breaches[0].PublicId}}"}""");
        lines[6].GetRawText().ShouldBe(
            $$"""{"kind":"MinimumInvestors","group":"PieRequirement","category":null,"measured":2,"min":20,"max":null,"status":"Outside","reason":null,"breachId":"{{breaches[1].PublicId}}"}""");
        lines[7].GetRawText().ShouldBe(
            $$"""{"kind":"MaximumInvestorInterest","group":"PieRequirement","category":null,"measured":56.9178,"min":null,"max":20,"status":"Outside","reason":null,"breachId":"{{breaches[2].PublicId}}"}""");
        var (large, second) = (world.Fund.People.Customer, world.Fund.People.OtherCustomer);
        item.GetProperty("largeInvestors").EnumerateArray().Select(row => (
                row.GetProperty("customerId").GetGuid(), FundHttp.Text(row, "customerName"), FundHttp.Text(row, "kind"), Number(row, "units"), Number(row, "percent")))
            .ShouldBe([(large.PublicId, large.Name, "Individual", 462_400m, 56.9178m), (second.PublicId, second.Name, "Individual", 350_000m, 43.0822m)]);
    }

    /// <summary>R10: a day whose valuation left something out has its reason on each range.</summary>
    [Test]
    public async Task ADayThatCouldNotBeChecked_HasItsReason()
    {
        var world = await CreateAsync();
        await FundUpdateHttp.AddMixAsync(world.Admin, world.FundId, FundUpdateHttp.MixBody(new { effectiveFrom = FundChargeHttp.Today.AddDays(1) }));
        var bare = await MyWealthV2.Application.FunctionalTests.Custody.CustodialHttp.CreateInstrumentAsync(world.Admin, "BARE", "NZD", price: null);
        await MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck.InsertSecurityAsync(
            world.Nzd, "StockIn", bare, 1m, FundValuationDb.At(Friday.AddDays(1)).ToString("O"), cost: 1m);
        await world.RunAsync(Friday.AddDays(1));

        var item = await ReadAsync(world.Admin, LimitChecksPath(world.FundId, $"/{Text(Friday.AddDays(1))}"));

        (item.GetProperty("complete").GetBoolean(), item.GetProperty("mixTotal").ValueKind).ShouldBe((false, JsonValueKind.Null));
        item.GetProperty("lines").EnumerateArray().Select(row => (FundHttp.Text(row, "status"), FundHttp.Text(row, "reason"), row.GetProperty("measured").ValueKind))
            .ShouldAllBe(row => row.Item1 == "NotChecked" && row.Item2 == "ValuationIncomplete" && row.Item3 == JsonValueKind.Null);
        Number((await ReadAsync(world.Admin, LimitChecksPath(world.FundId))).GetProperty("items")[0], "notCheckedCount").ShouldBe(6);
    }

    [Test]
    public async Task WhatIsNoDayOrNoFilter_IsRefused()
    {
        var world = await CreateAsync();

        foreach (var (query, field) in new[]
                 {
                     ("?from=soon", "From"), ("?to=2023-02-30", "To"), ("?from=2023-05-08&to=2023-05-07", "From"), ("?outsideOnly=perhaps", "OutsideOnly"),
                     ("?page=0", "Page"), ("?pageSize=101", "PageSize"), ($"?tenantId={world.Fund.Tenant.PublicId}", "TenantId"), ("/soon", "Date")
                 })
        {
            var body = await FundHttp.JsonAsync(await GetAsync(world.Admin, LimitChecksPath(world.FundId, query)), HttpStatusCode.BadRequest);
            body.GetProperty("errors").EnumerateObject().Select(row => row.Name).ShouldBe([field], query);
        }

        (await GetAsync(world.Admin, LimitChecksPath(world.FundId, $"/{Text(Friday.AddDays(1))}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var bare = await FundHttp.OpenAsync(world.Admin, "Second Fund");
        Number(await ReadAsync(world.Admin, LimitChecksPath(bare)), "totalCount").ShouldBe(0);
    }

    [Test]
    public async Task WhoMayRead()
    {
        var world = await CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");

        foreach (var (token, status) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized), (world.Admin, HttpStatusCode.OK), (world.Fund.Officer, HttpStatusCode.OK),
                     (world.Fund.System, HttpStatusCode.OK), (world.Fund.Adviser, HttpStatusCode.Forbidden), (world.Fund.Customer, HttpStatusCode.Forbidden),
                     (south.Admin, HttpStatusCode.NotFound)
                 })
        {
            (await GetAsync(token, LimitChecksPath(world.FundId))).StatusCode.ShouldBe(status);
            (await GetAsync(token, LimitChecksPath(world.FundId, $"/{Text(Friday)}"))).StatusCode.ShouldBe(status);
        }
    }
}
