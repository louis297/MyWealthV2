using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Reports;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorWorld;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.PricingErrorNotice;

/// <summary>Fund-pricing-errors R37, R38 and R43 (docs/features/fund-pricing-errors.md): each Account that got too little gets one
/// notice, made by the event of the error that was applied.</summary>
[Parallelizable]
public class PricingErrorNoticeTests : TestBase
{
    private static readonly Guid NoticeReportId = Guid.Parse("70938645-6afd-4381-b5cb-5844f6a2d5b5");
    private static readonly DateTimeOffset RunAt = new(2027, 6, 23, 13, 10, 0, TimeSpan.Zero);

    /// <summary>The example, applied for 06-18, and its events delivered.</summary>
    private static async Task<(PricingErrorWorld World, Guid ErrorId)> AppliedAsync(bool granted = true, string outcome = "Material")
    {
        var world = await PricingErrorWorld.CreateAsync();
        if (granted)
        {
            await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, NoticeReportId);
        }

        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        await DecideAsync(world.Fund, id, outcome);
        await world.RunAsync(June(18));
        await DeliverEventsAsync();
        return (world, id);
    }

    private static async Task<List<ReportExecution>> StoredAsync(PricingErrorWorld world)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == world.Fund.Tenant.Id
                          && db.Reports.Any(report => report.Id == row.ReportId && report.PublicId == NoticeReportId))
            .OrderBy(row => row.Id).ToListAsync();
    }

    [Test]
    public async Task EachAccountThatGotTooLittle_GetsOneNotice_WithTheSnapshotAndTheKey()
    {
        var (world, id) = await AppliedAsync();
        await RedeliverAsync<PricingErrorApplied>();

        var stored = await StoredAsync(world);

        // Riley, below the least compensation, too. Not Jordan and Casey, who got too much.
        stored.Count.ShouldBe(3);
        foreach (var (holder, execution) in new[] { world.Sam, world.Taylor, world.Riley }.Zip(stored))
        {
            var line = await PricingErrorDb.LineAsync(id, holder.AccountId);
            (execution.EventKey, execution.TriggerKind, execution.Status, execution.TriggeredByUserId, execution.CreatedBy)
                .ShouldBe(($"{line.PublicId:D}:Notice", "Event", "Queued", null, "system"));
            using var snapshot = JsonDocument.Parse(execution.ParametersJson);
            snapshot.RootElement.EnumerateObject().Select(field => (field.Name, field.Value.GetString())).ShouldBe([
                ("customerId", holder.Person.PublicId.ToString()), ("pricingErrorId", id.ToString()), ("compensationLineId", line.PublicId.ToString()),
                ("document", "Notice")]);
        }
    }

    /// <summary>R37: nothing for a Tenant without the grant, and nothing for an error that is not material.</summary>
    [TestCase(false, "Material")]
    [TestCase(true, "NotMaterial")]
    public async Task WithoutTheGrant_OrForAnErrorThatIsNotMaterial_ThereIsNone(bool granted, string outcome)
    {
        var (world, id) = await AppliedAsync(granted, outcome);

        (await StoredAsync(world)).ShouldBeEmpty();

        (await LinesAsync(world.Admin, world.FundId, id)).ShouldAllBe(line => line.GetProperty("documents").GetProperty("notice").ValueKind == JsonValueKind.Null);

        // The same three are made once there is a grant, or for the next error, so it is the grant and the outcome that count.
        if (granted)
        {
            var next = await RecordAsync(world.Admin, world.FundId, ExampleBody());
            await DecideAsync(world.Fund, next);
            await world.RunAsync(June(21));
            await DeliverEventsAsync();
        }
        else
        {
            await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, NoticeReportId);
            await RedeliverAsync<PricingErrorApplied>();
        }

        (await StoredAsync(world)).Count.ShouldBe(3);
    }

    [Test]
    public async Task TheNotices_AreMade_AndWhoReadsTheCompensationFindsThem()
    {
        var (world, id) = await AppliedAsync();
        var stored = await StoredAsync(world);
        stored.Count.ShouldBe(3);
        foreach (var execution in stored)
        {
            await FixedClockReportJob.ExecuteAsync(execution.PublicId, RunAt);
            var row = await PerformanceReportHttp.ReadExecutionAsync(execution.PublicId);
            (row.Status, row.ErrorMessage).ShouldBe(("Succeeded", null));
        }

        var today = Text(DateOnly.FromDateTime(DateTime.UtcNow));
        foreach (var (holder, execution, lines) in new[]
                 {
                     (world.Sam, stored[0], new[] { "Application of 20,000.00 NZD", "In all: 97.66 NZD.", "We issued 88.7397 units of", $"on {today}, at no cost to you." }),
                     (world.Taylor, stored[1], new[] { "Application of 3,000.00 NZD", "In all: 14.65 NZD.", $"We paid 14.65 NZD into this account on {today}." }),
                     (world.Riley, stored[2], new[] { "Application of 500.00 NZD", "In all: 2.39 NZD.", "The difference is below 5.00 NZD" })
                 })
        {
            var text = await PdfTextAsync(world.Fund.Tenant.PublicId, execution.PublicId);
            foreach (var line in lines.Concat([
                         "North Advisory", "Notice of a pricing error", $"Customer: {holder.Person.Name}", $"{world.Fund.Fund.Name} (NBF)",
                         "Generated: 2027-06-23 13:10 (UTC)", "What happened", NoticeText, "Page 1 of 1"]))
            {
                text.ShouldContain(line);
            }
        }

        // R43, R44: on the lines of the error, and on the Transaction for the unit holder.
        var read = await LinesAsync(world.Admin, world.FundId, id, "?position=Disadvantaged");
        read.Select(line => FundHttp.Text(line.GetProperty("documents").GetProperty("notice"), "executionId"))
            .ShouldBe([stored[2].PublicId.ToString(), stored[0].PublicId.ToString(), stored[1].PublicId.ToString()]);
        var transaction = (await PricingErrorDb.PostedAsync(id))[0].PublicId;
        var token = (await TestApp.IssueAccessTokenAsync(world.Sam.Person)).AccessToken;
        var listed = (await ReadAsync(token, "/transactions?pageSize=100")).GetProperty("items").EnumerateArray()
            .Single(row => row.GetProperty("id").GetGuid() == transaction);
        foreach (var item in new[] { listed, await ReadAsync(token, $"/transactions/{transaction}") })
        {
            var notice = item.GetProperty("pricingErrorCompensation").GetProperty("documents").GetProperty("notice");
            (FundHttp.Text(notice, "executionId"), FundHttp.Text(notice, "status")).ShouldBe((stored[0].PublicId.ToString(), "Succeeded"));
        }

        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{stored[0].PublicId}/download", token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{stored[1].PublicId}/download", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var other = await FundWorld.ForAsync("South Co", "south-co");
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{stored[0].PublicId}", other.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>R38: a notice of a line that is not the Customer's is refused.</summary>
    [Test]
    public async Task ALineOfAnotherCustomer_IsRefused()
    {
        var (world, id) = await AppliedAsync(granted: false);
        var line = await PricingErrorDb.LineAsync(id, world.Sam.AccountId);
        Guid execution;
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var reportId = await db.Reports.AsNoTracking().Where(row => row.PublicId == NoticeReportId).Select(row => row.Id).SingleAsync();
            var parameters = JsonSerializer.Serialize(new
            {
                customerId = world.Taylor.Person.PublicId, pricingErrorId = id, compensationLineId = line.PublicId, document = "Notice"
            });
            var row = ReportExecution.Queue(
                world.Fund.Tenant.Id, reportId, ReportTriggerKinds.Event, parameters, null, eventKey: $"{line.PublicId:D}:Notice");
            row.CreatedBy = "system";
            db.ReportExecutions.Add(row);
            await db.SaveChangesAsync();
            execution = row.PublicId;
        }

        await FixedClockReportJob.ExecuteAsync(execution, RunAt);

        var refused = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (refused.Status, refused.ErrorMessage).ShouldBe(("Failed", "The compensation of this document was not found."));
    }
}
