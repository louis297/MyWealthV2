using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Report-batches R1, R13: retry, by a person, of the failed reports of a batch and of a start that failed.</summary>
[Parallelizable]
public class RetryReportBatchTests : TestBase
{
    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    private static RecordingReportScheduler Scheduler => FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>();

    /// <summary>The batch of the world after its job: Ava Failed, Ned Succeeded.</summary>
    private static async Task<(BatchWorld World, Guid BatchId)> EndedAsync()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        return (w, batchId);
    }

    [Test]
    public async Task WithoutBearer_Is401_AndAnAdviserOrACustomer_Is403()
    {
        var (w, batchId) = await EndedAsync();

        var none = await RetryAsync(null, batchId);
        none.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        none.Headers.Location.ShouldBeNull();
        foreach (var person in new[] { w.World.Adviser, w.Ned })
        {
            (await RetryAsync((await TestApp.IssueAccessTokenAsync(person)).AccessToken, batchId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await RetryAsync(w.Token, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // R13: a new execution for each failed item, Manual and the caller; the failed one stays where it was seen.
    [Test]
    public async Task ARetry_MakesANewExecutionForEachFailedItem_AndKeepsTheFailedOne()
    {
        var (w, batchId) = await EndedAsync();
        var before = await ItemsAsync(batchId);

        var response = await RetryAsync(w.Token, batchId);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        Scheduler.EnqueuedBatches.ShouldBe([batchId]);
        var after = await ItemsAsync(batchId);
        after.Select(item => item.CustomerId).ShouldBe([w.Ava.PublicId, w.Ned.PublicId]);
        after[1].ShouldBe(before[1]);
        after[0].ExecutionId.ShouldNotBe(before[0].ExecutionId);
        (after[0].TriggerKind, after[0].Status, after[0].TriggeredByUserId, after[0].ScheduleId, after[0].Parameters)
            .ShouldBe(("Manual", "Queued", (int?)w.AdminId, (int?)null, before[0].Parameters));
        var failed = await ExecutionAsync(before[0].ExecutionId);
        (failed.Status, failed.FailureKind, failed.ErrorMessage).ShouldBe(("Failed", "Refused", BatchWorld.Refusal));

        // Both are in Ava's History.
        var ava = (await TestApp.IssueAccessTokenAsync(w.Ava)).AccessToken;
        var history = await ReadAsync(ava, "/reports/executions?scope=Customer");
        history.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())
            .ShouldBe([after[0].ExecutionId, before[0].ExecutionId], ignoreOrder: true);
    }

    // R13: once the cause is put right, the job makes the new execution and the batch is Completed.
    [Test]
    public async Task AfterTheCauseIsPutRight_TheRetriedBatchIsCompleted()
    {
        var (w, batchId) = await EndedAsync();
        await StoreDaysAsync(w.AvaAccount, Jul(5), Jul(5), 0m);

        (await RetryAsync(w.Token, batchId)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await RunBatchAsync(batchId, BatchWorld.RunAt);

        Counts(await ReadAsync(w.Token, $"/reports/batches/{batchId}")).ShouldBe(("Completed", 2, 0, 0, 2, 0));
        (await ExecutionCountAsync(w.TenantId)).ShouldBe(3);
    }

    // R13: a retry adds no Customer.
    [Test]
    public async Task ARetry_AddsNoCustomer()
    {
        var (w, batchId) = await EndedAsync();
        var late = await TestApp.CreatePersonAsync(UserRole.Customer, "Lee Late", "lee@north.example", "Password1!", w.TenantId, w.World.Adviser.Id);
        await OpenCustodialAsync(w.Token, late.PublicId, "NZD", Jun(20));
        await TurnAsync(w.Token, late.PublicId, StatementId, enabled: true);

        (await RetryAsync(w.Token, batchId)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await RunBatchAsync(batchId, BatchWorld.RunAt);

        (await ItemsAsync(batchId)).Select(item => item.CustomerId).ShouldBe([w.Ava.PublicId, w.Ned.PublicId]);
    }

    // R12, R13: a batch whose start failed starts again.
    [Test]
    public async Task ARetryOfAStartThatFailed_StartsTheBatchAgain()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, "not a snapshot", w.AdminId);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        Counts(await ReadAsync(w.Token, $"/reports/batches/{batchId}")).Status.ShouldBe("Failed");
        await SetParametersAsync(batchId, BatchWorld.Period);

        (await RetryAsync(w.Token, batchId)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var cleared = await ReadBatchAsync(batchId);
        (cleared.StartFailedAt, cleared.StartError).ShouldBe(((DateTimeOffset?)null, (string?)null));
        Scheduler.EnqueuedBatches.ShouldBe([batchId]);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        Counts(await ReadAsync(w.Token, $"/reports/batches/{batchId}")).ShouldBe(("CompletedWithFailures", 2, 0, 0, 1, 1));
    }

    [Test]
    public async Task ARetryOfABatchStillRunning_OrCompleted_Is400WithItsMessage()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);

        (await ErrorsAsync(w.Token, batchId))["Status"].ShouldBe(["The batch is still running."]);

        await RunBatchAsync(batchId, BatchWorld.RunAt);
        var items = await ItemsAsync(batchId);
        await SetExecutionStatusAsync(items[1].ExecutionId, "Running");
        (await ErrorsAsync(w.Token, batchId))["Status"].ShouldBe(["The batch is still running."]);

        await SetExecutionStatusAsync(items[0].ExecutionId, "Succeeded");
        await SetExecutionStatusAsync(items[1].ExecutionId, "Succeeded");
        (await ErrorsAsync(w.Token, batchId))["Status"].ShouldBe(["No report of this batch failed."]);
        Scheduler.EnqueuedBatches.ShouldBeEmpty();
    }

    [Test]
    public async Task ARetryWhenTheReportIsNoLongerActiveOrGranted_Is400()
    {
        var (w, batchId) = await EndedAsync();

        await SetCatalogAsync(StatementId, active: false);
        (await ErrorsAsync(w.Token, batchId))["Status"].ShouldBe(["The report of this batch is no longer available."]);

        await SetCatalogAsync(StatementId, active: true);
        await RevokeAsync(w.TenantId);
        (await ErrorsAsync(w.Token, batchId))["Status"].ShouldBe(["The report of this batch is no longer available."]);
        (await ItemsAsync(batchId))[0].Status.ShouldBe("Failed");
    }

    [Test]
    public async Task TwoTenants_ARetryOfTheOtherTenantsBatch_Is404()
    {
        var (north, _) = await EndedAsync();
        var (southTenant, _, _, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example", adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        await GrantAsync(southTenant.PublicId, StatementId);
        var southBatch = await StoreBatchAsync(southTenant.Id, StatementId, BatchWorld.Period, await PersonIdAsync("tess@south.example"));
        await RunBatchAsync(southBatch, BatchWorld.RunAt);

        (await RetryAsync(north.Token, southBatch)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Scheduler.EnqueuedBatches.ShouldBeEmpty();
    }

    private static async Task<Dictionary<string, string[]>> ErrorsAsync(string token, Guid batchId) =>
        await CorporateActionHttp.ErrorsAsync(await RetryAsync(token, batchId));

    private static async Task<(string Status, string? FailureKind, string? ErrorMessage)> ExecutionAsync(Guid executionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking().SingleAsync(execution => execution.PublicId == executionId);
        return (row.Status, row.FailureKind, row.ErrorMessage);
    }

    private static async Task SetParametersAsync(Guid batchId, string parametersJson)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [ReportBatches] SET [ParametersJson] = {parametersJson} WHERE [PublicId] = {batchId}");
    }

    private static async Task RevokeAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM [TenantReports] WHERE [TenantId] = {tenantId}
                AND [ReportId] = (SELECT [Id] FROM [Reports] WHERE [PublicId] = {StatementId});
            """);
    }
}
