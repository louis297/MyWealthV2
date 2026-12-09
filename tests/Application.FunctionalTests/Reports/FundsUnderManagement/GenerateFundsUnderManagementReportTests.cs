using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NetWorth;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Infrastructure.Data;
using UglyToad.PdfPig;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement.FundsReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement;

/// <summary>Funds-under-management-report R27–R31: the world of §1.1 with an External account with entries, the job,
/// and the stored PDF.</summary>
[Parallelizable]
public class GenerateFundsUnderManagementReportTests : TestBase
{
    private static readonly DateTimeOffset RunAt = new(2026, 12, 8, 1, 15, 0, TimeSpan.Zero);

    /// <summary>The world of §1.1 with the report granted and a valuation run of the Tenant ended through 5 July.</summary>
    private static async Task<MovementWorld> WorldAsync()
    {
        var world = await MovementWorld.CreateAsync();
        await PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, ReportId);
        await EndRunsAsync(world.Tenant.Id);
        return world;
    }

    [Test]
    public async Task TheWorkedExample_Succeeds_AndThePdfHoldsItsFigures_AndNoneOfAnExternalAccount()
    {
        var world = await WorldAsync();

        var executionId = await QueueAsync(world.Token, Days(Jun(15), Jul(5)));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.AsOf, row.ResultKey, row.ErrorMessage)
            .ShouldBe(("Succeeded", null, $"{world.Tenant.PublicId:D}/{executionId:D}.pdf", (string?)null));
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain($"Tenant: {world.Tenant.Name}");
        text.ShouldContain("Period: 2026-06-15 to 2026-07-05 (21 days)");
        text.ShouldContain("Generated: 2026-12-08 01:15 UTC");
        text.ShouldContain("Status: Complete");
        foreach (var figure in new[]
                 {
                     "25,000.00", "63,460.00", "-7,000.00", "1,947.09", "-35.51", "83,371.58", "Net paid in: 56,460.00", "+9,860.00", "-17,000.00",
                     "59,961.58", "23,410.00", "Ben Adviser", world.A.Adviser.Name, "Bea Customer", "2,000.00 USD", "3,460.00", "81,460.00"
                 })
        {
            text.ShouldContain(figure);
        }

        text.ShouldNotContain("Held elsewhere");
        text.ShouldNotContain("9,999.00");
        text.ShouldNotContain("9,000.00");
    }

    [Test]
    public async Task APeriodThatEndsOnAnIncompleteDay_Succeeds_AndIsIncomplete()
    {
        var world = await WorldAsync();

        var executionId = await QueueAsync(world.Token, Days(Jun(15), Jun(29)));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain("Status: Incomplete. See section 6.");
        text.ShouldContain("61,650.00 incomplete");
        text.ShouldContain("2026-06-29: USD not converted (exchange rate too old).");
    }

    [Test]
    public async Task APeriodTheJobCannotRead_IsFailed_WithItsMessage_AndNoFile()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, Days(Jun(15), Jul(5)));

        await FixedClockReportJob.ExecuteAsync(executionId, new DateTimeOffset(2026, 7, 6, 9, 0, 0, TimeSpan.Zero));

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey, row.ErrorMessage)
            .ShouldBe(("Failed", null, "to must be on or before 2026-07-04, the last day whose prices are final."));
        (await PerformanceReportHttp.ReadFailureKindAsync(executionId)).ShouldBe("Refused");
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    [Test]
    public async Task APeriodTheFirmIsNotValuedThroughAtTheJob_IsFailed_WithItsMessage_AndNoFile()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, Days(Jun(15), Jul(5)));
        await ReopenRunsAsync(world.Tenant.Id);

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey, row.ErrorMessage).ShouldBe(("Failed", null, "The accounts of the firm are not valued through 2026-07-05 yet."));
        (await PerformanceReportHttp.ReadFailureKindAsync(executionId)).ShouldBe("Refused");
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    [Test]
    public async Task TheSamePeriodMadeTwice_GivesTheSameContent()
    {
        var world = await WorldAsync();
        var first = await QueueAsync(world.Token, Days(Jun(15), Jul(5)));
        var second = await QueueAsync(world.Token, Days(Jun(15), Jul(5)));

        await FixedClockReportJob.ExecuteAsync(first, RunAt);
        await FixedClockReportJob.ExecuteAsync(second, RunAt);

        Text(await ReadFileAsync(world.Tenant.PublicId, second)).ShouldBe(Text(await ReadFileAsync(world.Tenant.PublicId, first)));
    }

    [Test]
    public async Task TheGeneration_WritesNothingButItsFileAndItsStatus()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, Days(Jun(15), Jul(5)));
        var before = await CountsAsync();

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        (await CountsAsync()).ShouldBe(before);
    }

    /// <summary>Ends every valuation run of the Tenant: the world stores its days by runs that never end.</summary>
    internal static async Task EndRunsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [ValuationRuns] SET [CompletedAt] = SYSDATETIMEOFFSET() WHERE [TenantId] = {tenantId} AND [CompletedAt] IS NULL");
    }

    private static async Task ReopenRunsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [ValuationRuns] SET [CompletedAt] = NULL WHERE [TenantId] = {tenantId}");
    }

    private static async Task<(int Transactions, int Stored, int Rates, int Executions, int Runs)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (
            await db.Transactions.IgnoreQueryFilters().CountAsync(),
            await db.StoredValuations.IgnoreQueryFilters().CountAsync(),
            await db.FxRates.CountAsync(),
            await db.ReportExecutions.IgnoreQueryFilters().CountAsync(),
            await db.ValuationRuns.IgnoreQueryFilters().CountAsync());
    }

    internal static async Task<byte[]> ReadFileAsync(Guid tenantId, Guid executionId)
    {
        var path = PathOf(tenantId, executionId);
        File.Exists(path).ShouldBeTrue();
        return await File.ReadAllBytesAsync(path);
    }

    internal static string PathOf(Guid tenantId, Guid executionId) =>
        Path.Combine(ReportStoragePaths.Root, tenantId.ToString("D"), $"{executionId:D}.pdf");

    internal static string Text(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return string.Join('\n', document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))));
    }
}
