using System.Net;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorWorld;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.PricingErrorReport;

/// <summary>Fund-pricing-errors R39 and R40 (docs/features/fund-pricing-errors.md): the Pricing Error Report, asked for by a TenantAdmin
/// as often as more is known, and made of the error as it is then.</summary>
[Parallelizable]
public class PricingErrorReportTests : TestBase
{
    private static readonly Guid ErrorReportId = Guid.Parse("259619e7-bf90-40ae-be83-931f0a9a27fb");
    private static readonly DateTimeOffset RunAt = new(2027, 6, 25, 10, 0, 0, TimeSpan.Zero);

    private static Task<HttpResponseMessage> RequestAsync(string? token, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/request", token, new { reportId = ErrorReportId, parameters });

    private static async Task<Guid> QueueAsync(string token, Guid errorId) =>
        (await FundHttp.JsonAsync(await RequestAsync(token, new { pricingErrorId = errorId }), HttpStatusCode.Accepted)).GetProperty("id").GetGuid();

    private static async Task ShouldRefuseAsync(string token, object parameters, string field, string message) =>
        (await CorporateActionHttp.ErrorsAsync(await RequestAsync(token, parameters))).ShouldBeError(field, message);

    private static async Task<PricingErrorWorld> CreateAsync()
    {
        var world = await PricingErrorWorld.CreateAsync();
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, ErrorReportId);
        return world;
    }

    [Test]
    public async Task ARequest_NamesAnErrorOfTheTenant_WhoseOutcomeIsProposed()
    {
        var world = await CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());

        await ShouldRefuseAsync(world.Admin, new { }, "pricingErrorId", "pricingErrorId is required.");
        await ShouldRefuseAsync(world.Admin, new { pricingErrorId = Guid.NewGuid() }, "pricingErrorId", "The pricing error was not found.");
        await ShouldRefuseAsync(world.Admin, new { pricingErrorId = id }, "pricingErrorId", "A draft has no report. Propose its outcome first.");
        await ShouldRefuseAsync(world.Admin, new { pricingErrorId = id, fundId = world.FundId }, "parameters", "unknown field.");
        await ShouldRefuseAsync(world.Admin, new { pricingErrorId = "the last one" }, "parameters", "parameters are not valid.");
        foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer, world.Fund.System })
        {
            (await RequestAsync(token, new { pricingErrorId = id })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await StepAsync(world.Admin, world.FundId, id, "propose", new { outcome = "Material", reason = "Both days." })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var south = await FundWorld.ForAsync("South Co", "south-co");
        (await RequestAsync(south.Admin, new { pricingErrorId = id })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await BatchHttp.GrantAsync(south.Tenant.PublicId, ErrorReportId);
        await ShouldRefuseAsync(south.Admin, new { pricingErrorId = id }, "pricingErrorId", "The pricing error was not found.");

        var execution = await PerformanceReportHttp.ReadExecutionAsync(await QueueAsync(world.Admin, id));
        (execution.TriggerKind, execution.Status, execution.AsOf).ShouldBe(("Manual", "Queued", (DateTimeOffset?)null));
        execution.Parameters.ShouldBe($$"""{"pricingErrorId":"{{id}}"}""");
    }

    /// <summary>R39: asked for again when more is known, each prints the error as it is then.</summary>
    [Test]
    public async Task TheExample_IsPrinted_BeforeAndAfterItIsApplied()
    {
        var world = await CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        await DecideAsync(world.Fund, id);

        var before = await PrintAsync(world, id);
        await world.RunAsync(June(18));
        (await StepAsync(world.Admin, world.FundId, id, "follow-up", new { correctedOn = June(11), preventionSteps = "The vendor's list is checked each morning." }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var after = await PrintAsync(world, id);

        foreach (var text in new[] { before, after })
        {
            foreach (var line in new[]
                     {
                         "Pricing Error Report", "North Advisory", $"Fund: {world.Fund.Fund.Name} (NBF), NZD", "Generated: 2027-06-25 10:00 (UTC)", Cause,
                         "2021-06-08 1.1059 1.1005 0.49% 1,107,560.00 NZD 1,102,160.00 NZD 0.30% Yes",
                         "2021-06-09 1.1078 1.1025 0.48% 1,126,950.00 NZD 1,121,550.00 NZD 0.30% Yes",
                         "5 instructions to buy or to redeem units were dealt at these prices.", "Got too little 3 3",
                         "Got too little, and hold units of the fund now 2 2", "Got too little, and hold no unit of the fund now 1 1", "Got too much 2 2",
                         "Got too much, and hold units of the fund now 1 1", "Owed to those who got too little 2 112.31 NZD",
                         "Below the least compensation, not paid 1 2.39 NZD", "What the fund lost 239.00 NZD",
                         "Management fee on value that was not there 0.29589042 NZD", "Payment of the firm into the fund 239.30 NZD", "Not received yet."
                     })
            {
                text.ShouldContain(line);
            }

            foreach (var holder in new[] { world.Sam, world.Taylor, world.Jordan, world.Riley, world.Casey })
            {
                text.ShouldNotContain(holder.Person.Name);
            }
        }

        before.ShouldContain("Status: Approved");
        before.ShouldContain("The compensation is approved and not applied yet.");
        before.ShouldContain("Cause put right on Not stated yet.");
        before.ShouldNotContain("Units issued");
        after.ShouldContain("Status: Applied, not settled");
        after.ShouldContain("Units issued 1 88.7397 units");
        after.ShouldContain("Money paid into accounts 1 14.65 NZD");
        after.ShouldContain("Cause put right on 2021-06-11");
        after.ShouldContain("The vendor's list is checked each morning.");
    }

    /// <summary>The error is read when the job runs, not when it was asked for.</summary>
    [Test]
    public async Task AnErrorThatWasDeletedMeanwhile_HasNoReport()
    {
        var world = await CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        (await StepAsync(world.Admin, world.FundId, id, "propose", new { outcome = "NotMaterial", reason = "Small." })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var execution = await QueueAsync(world.Admin, id);
        (await StepAsync(world.Admin, world.FundId, id, "withdraw")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FixedClockReportJob.ExecuteAsync(execution, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.Status, row.ErrorMessage).ShouldBe(("Failed", "The pricing error of this report was deleted, or it is a draft again."));
    }

    private static async Task<string> PrintAsync(PricingErrorWorld world, Guid errorId)
    {
        var execution = await QueueAsync(world.Admin, errorId);
        await FixedClockReportJob.ExecuteAsync(execution, RunAt);
        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.Status, row.ErrorMessage).ShouldBe(("Succeeded", null));
        return await PdfTextAsync(world.Fund.Tenant.PublicId, execution);
    }
}
