using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Events;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxHttp;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-tax-statements R23 to R26 (docs/features/fund-tax-statements.md): a unit holder who left before the tax of a quarter was
/// applied gets one notice, made by the event of the quarter.</summary>
[Parallelizable]
public class FundExitNoticeTests : TestBase
{
    private static readonly Guid NoticeId = Guid.Parse("31083fa9-e73d-4366-bdb1-1bf4709e8575");
    private static readonly DateTimeOffset RunAt = new(2022, 1, 5, 13, 10, 0, TimeSpan.Zero);

    private static Task<List<ReportExecution>> StoredAsync() => FundIncomeDb.InDbAsync(db => db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
        .Where(row => db.Reports.Any(report => report.Id == row.ReportId && report.PublicId == NoticeId)).OrderBy(row => row.Id).ToListAsync());

    private static Task<HttpResponseMessage> MakeAsync(string? token, Guid fundId, Guid quarterId) =>
        TenantHttp.Send(HttpMethod.Post, QuartersPath(fundId, $"/{quarterId}/exit-notices"), token);

    private static JsonElement NoticeOf(JsonElement line) => line.GetProperty("documents").GetProperty("exitNotice");

    [Test]
    public async Task WhoLeft_GetsOneNotice_AndFindsItOnTheLine()
    {
        var world = await (await FundTaxWorld.WorkedOutAsync()).NameAsync();
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, NoticeId);
        await world.RiseAsync();
        await world.RunAsync(FundTaxWorld.Monday);

        await DeliverEventsAsync();
        await RedeliverAsync<FundTaxQuarterApplied>();

        // R23: E only: A to C were taxed, and D did not leave.
        var quarter = (await world.QuartersAsync()).ShouldHaveSingleItem();
        var line = quarter.Lines[4];
        var execution = (await StoredAsync()).ShouldHaveSingleItem();
        (execution.EventKey, execution.TriggerKind, execution.Status, execution.TriggeredByUserId, execution.CreatedBy)
            .ShouldBe(($"{line.PublicId:D}:ExitNotice", "Event", "Queued", null, "system"));
        execution.ParametersJson.ShouldBe(
            $$"""{"customerId":"{{world.E.Customer.PublicId}}","fundTaxLineId":"{{line.PublicId}}","document":"ExitNotice"}""");

        // R24.
        await FixedClockReportJob.ExecuteAsync(execution.PublicId, RunAt);
        var row = await PerformanceReportHttp.ReadExecutionAsync(execution.PublicId);
        (row.Status, row.ErrorMessage).ShouldBe(("Succeeded", null));
        var text = await PdfTextAsync(world.Fund.Tenant.PublicId, execution.PublicId);
        foreach (var words in new[]
                 {
                     "Fund Exit Notice", "North Advisory", "Customer: Eli Example", "IRD number: held by North Advisory, not shown here", "Account: E NZD",
                     "IRD number of the fund: 049091850", $"Reference: {await FundTaxDb.ReferenceAsync(world.E.AccountId)}", "Generated: 2022-01-05 13:10 (UTC)",
                     "from 2021-12-29 to 2021-12-31, on 2022-01-03, this account held no units of the fund.", "Taxable income 840.00 NZD",
                     "Imputation credits 70.00 NZD", "Page 1 of 1"
                 })
        {
            text.ShouldContain(words);
        }

        text.ShouldNotContain("235.20");

        // R25: whoever reads the line finds it, on the read of the fund, of the Account and of the tax summary.
        var lines = await LinesAsync(world.Admin, world.FundId, quarter.PublicId);
        foreach (var item in lines)
        {
            if (item.GetProperty("accountId").GetGuid() == world.E.AccountId)
            {
                NoticeOf(item).GetRawText().ShouldBe($$"""{"executionId":"{{execution.PublicId}}","status":"Succeeded"}""");
            }
            else
            {
                NoticeOf(item).ValueKind.ShouldBe(JsonValueKind.Null);
            }
        }

        var eli = (await TestApp.IssueAccessTokenAsync(world.E.Customer)).AccessToken;
        var own = Items(await FundChargeHttp.GetAsync(eli, $"/accounts/{world.E.AccountId}/fund-tax-lines")).ShouldHaveSingleItem();
        FundHttp.Text(NoticeOf(own), "executionId").ShouldBe(execution.PublicId.ToString());
        var summary = Items(await FundChargeHttp.GetAsync(eli, $"/accounts/{world.E.AccountId}/fund-tax-summaries")).ShouldHaveSingleItem();
        FundHttp.Text(NoticeOf(summary.GetProperty("lines")[0]), "executionId").ShouldBe(execution.PublicId.ToString());
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{execution.PublicId}/download", eli)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{execution.PublicId}/download", world.Fund.Customer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // R23: by the event only.
        (await TenantHttp.Send(HttpMethod.Post, "/reports/request", world.Admin, new { reportId = NoticeId, parameters = new { } }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // R26: a line that has a notice gets no second one; a failed one is made again.
        (await MakeAsync(world.Admin, world.FundId, quarter.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StoredAsync()).Count.ShouldBe(1);
        await BatchHttp.SetExecutionStatusAsync(execution.PublicId, "Failed");
        (await MakeAsync(world.Admin, world.FundId, quarter.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StoredAsync()).Count.ShouldBe(2);
    }

    /// <summary>R23, R26: a Tenant without the grant gets none, and has them made once it is granted.</summary>
    [Test]
    public async Task WithoutTheGrant_ThereIsNone_UntilThePersonAsks()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        var quarter = (await world.QuartersAsync()).ShouldHaveSingleItem();
        var errors = await CustodialHttp.ErrorsAsync(await MakeAsync(world.Admin, world.FundId, quarter.PublicId));
        errors.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            error => error.Key.ShouldBe(""), error => error.Value.ShouldBe(["This quarter is not applied."]));
        await world.RiseAsync();
        await world.RunAsync(FundTaxWorld.Monday);
        await DeliverEventsAsync();
        (await StoredAsync()).ShouldBeEmpty();
        var item = await QuarterAsync(world.Admin, world.FundId, quarter.PublicId);
        item.GetProperty("allowed").EnumerateArray().Select(step => step.GetString()).ShouldBe(["RecordPayment", "MakeExitNotices"]);
        (await LinesAsync(world.Admin, world.FundId, quarter.PublicId)).ShouldAllBe(line => NoticeOf(line).ValueKind == JsonValueKind.Null);

        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, NoticeId);
        (await MakeAsync(null, world.FundId, quarter.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { world.Fund.Officer, world.Fund.Adviser, world.Fund.Customer, world.Fund.System })
        {
            (await MakeAsync(token, world.FundId, quarter.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        (await MakeAsync(south.Admin, world.FundId, quarter.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MakeAsync(south.Admin, south.FundId, quarter.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await StoredAsync()).ShouldBeEmpty();

        (await MakeAsync(world.Admin, world.FundId, quarter.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var execution = (await StoredAsync()).ShouldHaveSingleItem();
        (execution.TriggerKind, execution.Status, execution.EventKey).ShouldBe(("Event", "Queued", $"{quarter.Lines[4].PublicId:D}:ExitNotice"));
        execution.TriggeredByUserId.ShouldNotBeNull();

        // R24: a snapshot that names another Customer finds no line.
        await FundIncomeDb.InDbAsync(async db => await db.ReportExecutions.IgnoreQueryFilters().Where(row => row.PublicId == execution.PublicId)
            .ExecuteUpdateAsync(row => row.SetProperty(
                stored => stored.ParametersJson, execution.ParametersJson.Replace(world.E.Customer.PublicId.ToString(), world.A.Customer.PublicId.ToString()))));
        await FixedClockReportJob.ExecuteAsync(execution.PublicId, RunAt);
        var row = await PerformanceReportHttp.ReadExecutionAsync(execution.PublicId);
        (row.Status, row.ErrorMessage, await PerformanceReportHttp.ReadFailureKindAsync(execution.PublicId))
            .ShouldBe(("Failed", "The line of this notice was not found.", "Refused"));
    }
}
