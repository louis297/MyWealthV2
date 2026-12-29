using System.Net;
using System.Text.Json;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundLimitHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundLimitWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-limits R18, R32, R34 (docs/features/fund-limits.md): what a firm says of a breach, the list of the breaches with its filters, and
/// the counts on the fund.</summary>
[Parallelizable]
public class FundLimitAssessmentRouteTests : TestBase
{
    private static DateOnly Today => FundChargeHttp.Today;

    /// <summary>The breaches of the week of §1.1: the shares, which ended, and the two of the investors.</summary>
    private static async Task<(FundLimitWorld World, Guid Shares, Guid Investors, Guid Largest)> CreateWithBreachesAsync()
    {
        var world = await CreateAsync();
        await world.SellAsync();
        await world.RunAsync(NextFriday);
        var ids = (await FundLimitDb.BreachesAsync(world.FundId)).Select(row => row.PublicId).ToList();
        return (world, ids[0], ids[1], ids[2]);
    }

    /// <summary>R18: each is kept, the newest first, and the latest is the current one. A Closed fund is served.</summary>
    [Test]
    public async Task ABreach_IsAssessedAgain()
    {
        var (world, shares, _, _) = await CreateWithBreachesAsync();

        var response = await PostAsync(world.Admin, BreachesPath(world.FundId, shares, "/assessments"), AssessBody(Wednesday));
        var first = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe(BreachesPath(world.FundId, shares));
        var item = await BreachAsync(world.Admin, world.FundId, shares);
        (item.GetProperty("assessed").GetBoolean(), FundHttp.Text(item, "outcome"), FundHttp.Text(item, "awareOn")).ShouldBe((true, "Material", Text(Wednesday)));
        var second = await AssessAsync(
            world.Admin, world.FundId, shares, Thursday,
            new { outcome = "NotMaterial", preventionSteps = " Reviewed ", timeframe = "June", reportedOn = NextFriday });

        item = await BreachAsync(world.Admin, world.FundId, shares);
        (FundHttp.Text(item, "outcome"), FundHttp.Text(item, "awareOn"), FundHttp.Text(item, "status")).ShouldBe(("NotMaterial", Text(Thursday), "Ended"));
        var said = item.GetProperty("assessments").EnumerateArray().ToList();
        Fields(said[0]).ShouldBe(
        [
            "id", "outcome", "awareOn", "cause", "reason", "correctionSteps", "preventionSteps", "timeframe", "reportedOn", "by", "at", "current"
        ]);
        said.Select(row => (row.GetProperty("id").GetGuid(), FundHttp.Text(row, "outcome"), row.GetProperty("current").GetBoolean())).ShouldBe(
            [(second, "NotMaterial", true), (first, "Material", false)]);
        (FundHttp.Text(said[0], "preventionSteps"), FundHttp.Text(said[0], "timeframe"), FundHttp.Text(said[0], "reportedOn"), FundHttp.Text(said[1], "timeframe"))
            .ShouldBe(("Reviewed", "June", Text(NextFriday), null));
        (FundHttp.Text(said[1], "cause"), FundHttp.Text(said[1].GetProperty("by"), "name")).ShouldBe(
            ("KORU rose by 3.5% in four days.", "Tess Admin"));
    }

    [Test]
    public async Task ABodyOutsideItsShape_IsRefused()
    {
        var (world, shares, investors, _) = await CreateWithBreachesAsync();
        const string policy = "Outcome must be Material or NotMaterial for a limit of the investment policy.";
        const string aware = "AwareOn must be from the first day of the breach to today (UTC).";
        const string reported = "ReportedOn must be from AwareOn to today (UTC).";
        foreach (var (with, field, message) in new (object, string, string)[]
                 {
                     (new { outcome = "ExceptionApplies" }, "Outcome", policy), (new { outcome = "RequirementNotMet" }, "Outcome", policy),
                     (new { outcome = "Large" }, "Outcome", "Outcome must be Material, NotMaterial, RequirementNotMet or ExceptionApplies."),
                     (new { awareOn = (DateOnly?)null }, "AwareOn", aware), (new { awareOn = Sunday }, "AwareOn", aware), (new { awareOn = Today.AddDays(1) }, "AwareOn", aware),
                     (new { cause = " " }, "Cause", "Cause must be 1 to 2000 characters."), (new { reason = (string?)null }, "Reason", "Reason must be 1 to 2000 characters."),
                     (new { correctionSteps = "" }, "CorrectionSteps", "CorrectionSteps must be 1 to 2000 characters."),
                     (new { preventionSteps = new string('p', 2001) }, "PreventionSteps", "PreventionSteps must be 1 to 2000 characters."),
                     (new { timeframe = new string('t', 501) }, "Timeframe", "Timeframe must be 1 to 500 characters."),
                     (new { reportedOn = Tuesday }, "ReportedOn", reported), (new { reportedOn = Today.AddDays(1) }, "ReportedOn", reported)
                 })
        {
            await FundHttp.ShouldRefuseAsync(
                await PostAsync(world.Admin, BreachesPath(world.FundId, shares, "/assessments"), AssessBody(Wednesday, with)), field, message);
        }

        await FundHttp.ShouldRefuseAsync(
            await PostAsync(world.Admin, BreachesPath(world.FundId, investors, "/assessments"), AssessBody(Wednesday)), "Outcome",
            "Outcome must be RequirementNotMet or ExceptionApplies for a requirement of a PIE.");
        (await FundLimitDb.BreachesAsync(world.FundId)).ShouldAllBe(row => row.Assessments.Count == 0);
    }

    [Test]
    public async Task WhoMayAssess()
    {
        var (world, shares, _, _) = await CreateWithBreachesAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var otherFund = await FundHttp.OpenAsync(world.Admin, "Second Fund");
        foreach (var (token, fundId, status) in new[]
                 {
                     (null, world.FundId, HttpStatusCode.Unauthorized), (world.Fund.Officer, world.FundId, HttpStatusCode.Forbidden),
                     (world.Fund.System, world.FundId, HttpStatusCode.Forbidden), (world.Fund.Adviser, world.FundId, HttpStatusCode.Forbidden),
                     (world.Fund.Customer, world.FundId, HttpStatusCode.Forbidden), (south.Admin, world.FundId, HttpStatusCode.NotFound),
                     (world.Admin, otherFund, HttpStatusCode.NotFound)
                 })
        {
            (await PostAsync(token, BreachesPath(fundId, shares, "/assessments"), AssessBody(Wednesday))).StatusCode.ShouldBe(status);
        }
    }

    /// <summary>R18: a breach that was recorded by mistake takes no assessment.</summary>
    [Test]
    public async Task AWithdrawnBreach_TakesNoAssessment()
    {
        var world = await CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, Friday);
        (await EndOrWithdrawAsync(world.Admin, world.FundId, id, "withdraw", new { reason = "Wrong" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FundHttp.ShouldRefuseAsync(
            await PostAsync(world.Admin, BreachesPath(world.FundId, id, "/assessments"), AssessBody(Monday, new { outcome = "RequirementNotMet" })), "",
            "The breach is withdrawn.");
    }

    /// <summary>R1, R32: who reads the list.</summary>
    [Test]
    public async Task WhoMayReadTheList()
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
            (await GetAsync(token, BreachesPath(world.FundId))).StatusCode.ShouldBe(status);
        }
    }

    /// <summary>R32: open ones first, then the latest first day, and each filter.</summary>
    [Test]
    public async Task TheList_HasItsFilters()
    {
        var (world, shares, investors, largest) = await CreateWithBreachesAsync();
        var recorded = await RecordAsync(world.Admin, world.FundId, Friday);
        var withdrawn = await RecordAsync(world.Admin, world.FundId, Tuesday, new { group = "InvestmentPolicy" });
        (await EndOrWithdrawAsync(world.Admin, world.FundId, withdrawn, "withdraw", new { reason = "Wrong" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await AssessAsync(world.Admin, world.FundId, shares, Wednesday);

        var list = await ReadAsync(world.Fund.Officer, BreachesPath(world.FundId));

        (Number(list, "page"), Number(list, "pageSize"), Number(list, "totalCount")).ShouldBe((1, 20, 5));
        Fields(list.GetProperty("items")[0]).ShouldBe(
        [
            "id", "source", "group", "kind", "category", "title", "status", "endReason", "firstDay", "lastDay", "days", "firstMeasured", "lastMeasured",
            "peakMeasured", "min", "max", "foundAt", "assessed", "outcome", "awareOn"
        ]);
        (await IdsAsync("")).ShouldBe([investors, largest, recorded, withdrawn, shares]);
        (await IdsAsync("?status=Ended,Withdrawn")).ShouldBe([withdrawn, shares]);
        (await IdsAsync("?group=InvestmentPolicy")).ShouldBe([withdrawn, shares]);
        (await IdsAsync("?source=Recorded")).ShouldBe([recorded, withdrawn]);
        (await IdsAsync("?assessed=true")).ShouldBe([shares]);
        (await IdsAsync("?assessed=false&status=Open")).ShouldBe([investors, largest, recorded]);
        (await IdsAsync($"?to={Text(Sunday)}")).ShouldBe([recorded]);
        (await IdsAsync($"?from={Text(NextFriday)}")).ShouldBe([investors, largest, recorded]);
        (await IdsAsync($"?from={Text(Thursday)}&to={Text(Thursday)}")).ShouldBe([investors, largest, recorded, shares]);
        (await IdsAsync("?pageSize=2&page=2")).ShouldBe([recorded, withdrawn]);
        foreach (var (query, field) in new[]
                 {
                     ("?status=Closed", "Status"), ("?group=Other", "Group"), ("?source=Found", "Source"), ("?assessed=perhaps", "Assessed"), ("?from=soon", "From"),
                     ("?to=soon", "To"), ("?from=2023-05-08&to=2023-05-07", "From"), ("?pageSize=101", "PageSize"), ($"?tenantId={world.Fund.Tenant.PublicId}", "TenantId")
                 })
        {
            var body = await FundHttp.JsonAsync(await GetAsync(world.Admin, BreachesPath(world.FundId, rest: query)), HttpStatusCode.BadRequest);
            body.GetProperty("errors").EnumerateObject().Select(row => row.Name).ShouldBe([field], query);
        }

        async Task<List<Guid>> IdsAsync(string query) =>
            [.. (await ReadAsync(world.Admin, BreachesPath(world.FundId, rest: query))).GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid())];
    }

    /// <summary>R34: on the item and on the list item, for this fund only.</summary>
    [Test]
    public async Task TheFund_HasTheCounts()
    {
        var (world, shares, investors, _) = await CreateWithBreachesAsync();
        await FundHttp.OpenAsync(world.Admin, "Second Fund");

        await ShouldReadAsync(Text(NextFriday), 2, 3);
        await AssessAsync(world.Admin, world.FundId, shares, Wednesday);
        await AssessAsync(world.Admin, world.FundId, investors, Wednesday, new { outcome = "ExceptionApplies" });
        await ShouldReadAsync(Text(NextFriday), 2, 1);

        async Task ShouldReadAsync(string through, int open, int unassessed)
        {
            var items = (await ReadAsync(world.Admin, FundHttp.Path)).GetProperty("items").EnumerateArray().ToList();
            foreach (var item in new[] { await FundHttp.GetAsync(world.Admin, world.FundId), items[0] })
            {
                (FundHttp.Text(item, "limitsCheckedThrough"), Number(item, "openLimitBreaches"), Number(item, "unassessedLimitBreaches"))
                    .ShouldBe((through, open, unassessed));
            }

            (FundHttp.Text(items[1], "limitsCheckedThrough"), Number(items[1], "openLimitBreaches"), Number(items[1], "unassessedLimitBreaches")).ShouldBe((null, 0, 0));
        }
    }
}
