using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Fees;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeDb;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeWorld;
using static MyWealthV2.Application.FunctionalTests.Reports.FeeIncome.FeeReportHttp;
using static MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement.GenerateFundsUnderManagementReportTests;

namespace MyWealthV2.Application.FunctionalTests.Reports.FeeIncome;

/// <summary>Fee-income-report R27–R31: the world of §1.1 with an External account with entries, the job, and the
/// stored PDF.</summary>
[Parallelizable]
public class GenerateFeeIncomeReportTests : TestBase
{
    private static readonly DateTimeOffset RunAt = new(2026, 12, 8, 1, 15, 0, TimeSpan.Zero);

    /// <summary>The world of §1.1 with the report granted.</summary>
    private static async Task<FeeIncomeWorld> WorldAsync()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        await PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, ReportId);
        return world;
    }

    [Test]
    public async Task TheWorkedExample_Succeeds_AndThePdfHoldsItsFigures_AndNoneOfAnExternalAccount()
    {
        var world = await WorldAsync();

        var executionId = await QueueAsync(world.Token, Days(From, To));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.AsOf, row.ResultKey, row.ErrorMessage)
            .ShouldBe(("Succeeded", null, $"{world.Tenant.PublicId:D}/{executionId:D}.pdf", (string?)null));
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain($"Tenant: {world.Tenant.Name}");
        text.ShouldContain("Period: 2026-07-01 to 2026-09-30 (92 days)");
        text.ShouldContain("Generated: 2026-12-08 01:15 UTC");
        text.ShouldContain("Status: Complete");
        foreach (var figure in new[]
                 {
                     "Advisory fees collected 1,456.31", "Brokerage charged 76.25", "Fees taken in the period 1,532.56",
                     "Accrued for the days of the period 1,688.50", "Unpaid at the end (2026-09-30) 100.00",
                     "USD 184.00 0.00 164.00 164.00 0.00 0.00 12.50 176.50", "2026-06-30 USD 1.65 2026-06-30 Frankfurter",
                     "2026-09 NZD 2 450.00 300.00 0.00 150.00", "Ben Adviser 1 460.00", "Amy Customer Ann Adviser 1,228.50",
                     "NZD 1,285.00 70.00 1,355.00"
                 })
        {
            text.ShouldContain(figure);
        }

        text.ShouldNotContain("9.99");
    }

    /// <summary>R31: an account that is behind makes the report Incomplete, and its execution still succeeds.</summary>
    [Test]
    public async Task AnAccountThatIsBehind_Succeeds_AndIsIncomplete()
    {
        var world = await WorldAsync();
        await SetAccruedThroughAsync(world.N1, D(9, 29));

        var executionId = await QueueAsync(world.Token, Days(From, To));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain("Status: Incomplete. See section 7.");
        text.ShouldContain("1 account is not accrued through 2026-09-30.");
    }

    [Test]
    public async Task APeriodTheJobCannotRead_IsFailed_WithItsMessage_AndNoFile()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, Days(From, To));

        await FixedClockReportJob.ExecuteAsync(executionId, new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero));

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey, row.ErrorMessage)
            .ShouldBe(("Failed", null, "to must be on or before 2026-09-29, the last day whose prices are final."));
        (await PerformanceReportHttp.ReadFailureKindAsync(executionId)).ShouldBe("Refused");
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    [Test]
    public async Task APeriodTheFirmIsNotAccruedThroughAtTheJob_IsFailed_WithItsMessage_AndNoFile()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, Days(From, To));
        await ReopenAdvisoryFeeRunsAsync(world.Tenant.Id);

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey, row.ErrorMessage)
            .ShouldBe(("Failed", null, "The advisory fee of the firm is not accrued through 2026-09-30 yet."));
        (await PerformanceReportHttp.ReadFailureKindAsync(executionId)).ShouldBe("Refused");
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    [Test]
    public async Task TheSamePeriodMadeTwice_GivesTheSameContent()
    {
        var world = await WorldAsync();
        var first = await QueueAsync(world.Token, Days(From, To));
        var second = await QueueAsync(world.Token, Days(From, To));

        await FixedClockReportJob.ExecuteAsync(first, RunAt);
        await FixedClockReportJob.ExecuteAsync(second, RunAt);

        Text(await ReadFileAsync(world.Tenant.PublicId, second)).ShouldBe(Text(await ReadFileAsync(world.Tenant.PublicId, first)));
    }

    [Test]
    public async Task TheGeneration_WritesNothingButItsFileAndItsStatus()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, Days(From, To));
        var before = await CountsAsync();

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        (await CountsAsync()).ShouldBe(before);
    }

    private static async Task ReopenAdvisoryFeeRunsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [AdvisoryFeeRuns] SET [CompletedAt] = NULL WHERE [TenantId] = {tenantId}");
    }

    private static async Task<(int Transactions, int Accruals, int Charges, decimal Collected, int Executions, int Runs)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (
            await db.Transactions.IgnoreQueryFilters().CountAsync(),
            await db.AdvisoryFeeAccruals.IgnoreQueryFilters().CountAsync(),
            await db.AdvisoryFeeCharges.IgnoreQueryFilters().CountAsync(),
            await db.AdvisoryFeeCharges.IgnoreQueryFilters().SumAsync(row => row.CollectedAmount),
            await db.ReportExecutions.IgnoreQueryFilters().CountAsync(),
            await db.AdvisoryFeeRuns.IgnoreQueryFilters().CountAsync());
    }
}
