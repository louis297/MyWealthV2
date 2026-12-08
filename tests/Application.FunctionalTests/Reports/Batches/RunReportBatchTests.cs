using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Report-batches R8–R10, R12, R33: the job of a batch. Its start, one report after another, the resume, and a
/// start that fails.</summary>
[Parallelizable]
public class RunReportBatchTests : TestBase
{
    private static string Snapshot(Guid customerId) =>
        $$"""{"customerId":"{{customerId}}","from":"2026-06-15","to":"2026-07-05"}""";

    // R8: one execution per Customer, the record of a request by hand; R10: one failure does not stop the others.
    [Test]
    public async Task TheJob_StoresOneExecutionPerCustomer_AsARequestWould_AndMakesThemOneAfterAnother()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);

        await RunBatchAsync(batchId, BatchWorld.RunAt);

        (await ReadBatchAsync(batchId)).StartedAt.ShouldNotBeNull();
        var items = await ItemsAsync(batchId);
        items.Select(item => item.CustomerId).ShouldBe([w.Ava.PublicId, w.Ned.PublicId]);
        foreach (var item in items)
        {
            (item.TriggerKind, item.TriggeredByUserId, item.ScheduleId, item.AsOf).ShouldBe(("Manual", (int?)w.AdminId, (int?)null, (DateTimeOffset?)null));
            item.Parameters.ShouldBe(Snapshot(item.CustomerId));
        }

        (items[0].Status, items[0].ResultKey, items[0].ErrorMessage, items[0].FailureKind)
            .ShouldBe(("Failed", (string?)null, BatchWorld.Refusal, "Refused"));
        (items[1].Status, items[1].ResultKey).ShouldBe(("Succeeded", $"{w.World.Tenant.PublicId:D}/{items[1].ExecutionId:D}.pdf"));
    }

    // R9: a start that runs again for a batch that has started stores nothing; nothing is made again.
    [Test]
    public async Task ASecondRunOfTheJob_StoresNothing_AndMakesNothingAgain()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        var first = await ItemsAsync(batchId);
        var started = (await ReadBatchAsync(batchId)).StartedAt;

        await RunBatchAsync(batchId, BatchWorld.RunAt);

        (await ItemsAsync(batchId)).ShouldBe(first);
        (await ReadBatchAsync(batchId)).StartedAt.ShouldBe(started);
        (await ExecutionCountAsync(w.TenantId)).ShouldBe(2);
    }

    // R10: when the worker stopped, the job goes on with the executions Queued or left Running.
    [Test]
    public async Task TheJob_GoesOn_WithTheExecutionsLeftQueuedOrRunning()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        var items = await ItemsAsync(batchId);
        await SetStatusAsync(items[0].ExecutionId, "Queued");
        await SetStatusAsync(items[1].ExecutionId, "Running");

        await RunBatchAsync(batchId, BatchWorld.RunAt);

        var again = await ItemsAsync(batchId);
        again.Select(item => (item.ExecutionId, item.Status, item.FailureKind))
            .ShouldBe([(items[0].ExecutionId, "Failed", (string?)"Refused"), (items[1].ExecutionId, "Succeeded", (string?)null)]);
        (await ExecutionCountAsync(w.TenantId)).ShouldBe(2);
    }

    // R12: nothing of the start is stored, the batch keeps the failure, and a second run waits for a retry.
    [Test]
    public async Task AStartThatFails_StoresNoExecution_AndTheBatchKeepsTheFailure()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, "not a snapshot", w.AdminId);

        await RunBatchAsync(batchId, BatchWorld.RunAt);

        var batch = await ReadBatchAsync(batchId);
        (batch.StartedAt, batch.StartFailedAt is null, string.IsNullOrEmpty(batch.StartError)).ShouldBe(((DateTimeOffset?)null, false, false));
        (await ItemsAsync(batchId)).ShouldBeEmpty();
        (await ExecutionCountAsync(w.TenantId)).ShouldBe(0);

        await RunBatchAsync(batchId, BatchWorld.RunAt);

        (await ReadBatchAsync(batchId)).StartFailedAt.ShouldBe(batch.StartFailedAt);
        (await ExecutionCountAsync(w.TenantId)).ShouldBe(0);
    }

    // R7, R11: a batch that no Customer is in starts with no item.
    [Test]
    public async Task ABatchThatNoCustomerIsIn_StartsWithNoItem()
    {
        var w = await BatchWorld.CreateAsync();
        await TurnAsync(w.Token, w.Ned.PublicId, StatementId, enabled: false);
        await TurnAsync(w.Token, w.Ava.PublicId, StatementId, enabled: false);
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);

        await RunBatchAsync(batchId, BatchWorld.RunAt);

        (await ReadBatchAsync(batchId)).StartedAt.ShouldNotBeNull();
        (await ItemsAsync(batchId)).ShouldBeEmpty();
    }

    // R8: a batch of a schedule makes Scheduled executions of its schedule, with no person.
    [Test]
    public async Task ABatchOfASchedule_MakesScheduledExecutionsOfItsSchedule_WithNoPerson()
    {
        var w = await BatchWorld.CreateAsync();
        var schedule = await StatementHttp.ScheduleAsync(w.Token, new { customerId = w.Ned.PublicId, period = "LastQuarter" });
        schedule.StatusCode.ShouldBe(HttpStatusCode.Created);
        var scheduleId = await ScheduleIdAsync(w.TenantId);
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, personId: null, scheduleId);

        await RunBatchAsync(batchId, BatchWorld.RunAt);

        (await ItemsAsync(batchId)).Select(item => (item.TriggerKind, item.ScheduleId, item.TriggeredByUserId, item.CreatedBy))
            .ShouldBe([("Scheduled", (int?)scheduleId, (int?)null, (string?)"system"), ("Scheduled", scheduleId, null, "system")]);
    }

    // R33: a choice changed after the start changes nothing of the batch.
    [Test]
    public async Task AReportTurnedOnOrOffAfterTheStart_ChangesNoItem()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        var items = await ItemsAsync(batchId);
        var late = await TestApp.CreatePersonAsync(UserRole.Customer, "Lee Late", "lee@north.example", "Password1!", w.TenantId, w.World.Adviser.Id);
        await OpenCustodialAsync(w.Token, late.PublicId, "NZD", Jun(20));

        await TurnAsync(w.Token, late.PublicId, StatementId, enabled: true);
        await TurnAsync(w.Token, w.Ned.PublicId, StatementId, enabled: false);
        await RunBatchAsync(batchId, BatchWorld.RunAt);

        (await ItemsAsync(batchId)).ShouldBe(items);
    }

    // R2: the execution of a batch is seen and downloaded as the execution of a request.
    [Test]
    public async Task TheCustomerAndTheAssignedAdviser_SeeAndDownloadTheExecution()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        var ned = (await ItemsAsync(batchId)).Single(item => item.CustomerId == w.Ned.PublicId).ExecutionId;
        var tokens = new[]
        {
            w.Token,
            (await TestApp.IssueAccessTokenAsync(w.World.Adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(w.Ned)).AccessToken
        };

        foreach (var token in tokens)
        {
            (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{ned}", token)).StatusCode.ShouldBe(HttpStatusCode.OK);
            var download = await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{ned}/download", token);
            download.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await download.Content.ReadAsByteArrayAsync()).Take(4).ShouldBe("%PDF"u8.ToArray());
        }

        var ava = (await TestApp.IssueAccessTokenAsync(w.Ava)).AccessToken;
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{ned}", ava)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task SetStatusAsync(Guid executionId, string status)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [ReportExecutions] SET [Status] = {status}, [ResultStorageKey] = NULL, [ErrorMessage] = NULL, [FailureKind] = NULL
            WHERE [PublicId] = {executionId};
            """);
    }

    private static async Task<int> ScheduleIdAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportSchedules.IgnoreQueryFilters().Where(row => row.TenantId == tenantId).Select(row => row.Id).SingleAsync();
    }
}
