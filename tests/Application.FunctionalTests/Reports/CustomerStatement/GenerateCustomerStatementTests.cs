using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Infrastructure.Data;
using UglyToad.PdfPig;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement.StatementHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement;

/// <summary>Customer-statement R9–R14: the world of customer-performance §1.1 through the API, then the job, and the
/// stored PDF.</summary>
[Parallelizable]
public class GenerateCustomerStatementTests : TestBase
{
    private static readonly DateTimeOffset RunAt = new(2026, 12, 8, 1, 15, 0, TimeSpan.Zero);

    private static object Period(CustomerPerformanceWorld world, string from = "2026-06-15", string to = "2026-07-05") =>
        new { customerId = world.Customer.PublicId, from, to };

    [Test]
    public async Task TheWorkedExample_Succeeds_AndThePdfHoldsItsFigures()
    {
        var world = await StatementWorld.CreateAsync();

        var executionId = await QueueAsync(world.Token, Period(world));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.AsOf, row.ResultKey, row.ErrorMessage)
            .ShouldBe(("Succeeded", null, $"{world.Tenant.PublicId:D}/{executionId:D}.pdf", (string?)null));
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain("Customer Statement");
        text.ShouldContain($"Customer: {world.Customer.Name}");
        text.ShouldContain("Period: 2026-06-15 to 2026-07-05");
        text.ShouldContain("Status: Complete");
        foreach (var figure in new[]
                 {
                     "63,460.00", "-5,000.00", "1,526.69", "-25.11", "59,961.58", "2.4703 %", "17,952.25", "4,345.76 USD", "20,900.00",
                     "7,800.00 USD", "-17,000.00", "9,860.00", "-17.75", "-4.24", "25.11", "47.25", "72.36"
                 })
        {
            text.ShouldContain(figure);
        }

        text.ShouldContain("Old broker: held elsewhere.");
        text.ShouldContain("The custodian of securities quoted in NZD is not recorded.");
        text.ShouldContain("You may ask North Advisory for a copy of its latest assurance report");
        text.ShouldContain("Customer Statement, 2026-06-15 to 2026-07-05");
    }

    [Test]
    public async Task NoFigureAndNoEntryOfAnExternalAccount_IsInTheStatement()
    {
        var world = await StatementWorld.CreateAsync();

        var executionId = await QueueAsync(world.Token, Period(world));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldNotContain("1,234.56");
        text.ShouldNotContain("Old broker (NZD)");
    }

    [Test]
    public async Task APeriodThatEndsOnAnIncompleteDay_Succeeds_AndIsIncomplete()
    {
        var world = await StatementWorld.CreateAsync();

        var executionId = await QueueAsync(world.Token, Period(world, to: "2026-06-30"));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain("Status: Incomplete. See section 1.");
        text.ShouldContain("The value at the end is incomplete: on 2026-06-30");
        text.ShouldContain("17,970.00");
    }

    [Test]
    public async Task FiguresThatDoNotAddUp_AreAFailedExecution_WithNoFile()
    {
        var world = await StatementWorld.CreateAsync();
        await StatementWorld.SetDayAsync(world.N1, Jul(5), 17_952.26m, [("AAA", 10_000m, 2.09m, 20_899.99m, 20_030.00m)]);

        var executionId = await QueueAsync(world.Token, Period(world));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey, row.ErrorMessage).ShouldBe(("Failed", null, "The figures of this statement do not add up: the cash of N1."));
        // Report-batches R15: an exception of the generator is Faulted, also for a request by hand.
        (await PerformanceReportHttp.ReadFailureKindAsync(executionId)).ShouldBe("Faulted");
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    [Test]
    public async Task APeriodTheReadRefusesAtTheJob_IsFailed_WithItsMessage_AndNoFile()
    {
        var world = await StatementWorld.CreateAsync();
        var executionId = await QueueAsync(world.Token, Period(world));

        await DeleteStoredFromAsync(world.N1, Jul(4));
        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey, row.ErrorMessage)
            .ShouldBe(("Failed", null, "A return can be read only up to the last day the Customer is valued for."));
        // Report-batches R15: a refusal of the read is Refused, also for a request by hand.
        (await PerformanceReportHttp.ReadFailureKindAsync(executionId)).ShouldBe("Refused");
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    [Test]
    public async Task TheSamePeriodMadeTwice_GivesTheSameContent()
    {
        var world = await StatementWorld.CreateAsync();
        var first = await QueueAsync(world.Token, Period(world));
        var second = await QueueAsync(world.Token, Period(world));

        await FixedClockReportJob.ExecuteAsync(first, RunAt);
        await FixedClockReportJob.ExecuteAsync(second, RunAt);

        Text(await ReadFileAsync(world.Tenant.PublicId, second)).ShouldBe(Text(await ReadFileAsync(world.Tenant.PublicId, first)));
    }

    [Test]
    public async Task TheGeneration_WritesNothingButItsFileAndItsStatus()
    {
        var world = await StatementWorld.CreateAsync();
        var executionId = await QueueAsync(world.Token, Period(world));
        var before = await CountsAsync();

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        (await CountsAsync()).ShouldBe(before);
    }

    private static async Task DeleteStoredFromAsync(Guid accountId, DateOnly from)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM [StoredValuationLines] WHERE [StoredValuationId] IN
                (SELECT [Id] FROM [StoredValuations] WHERE [AccountId] = {account.Id} AND [ValuationDate] >= {from});
            DELETE FROM [StoredValuations] WHERE [AccountId] = {account.Id} AND [ValuationDate] >= {from};
            UPDATE [Accounts] SET [ValuedThrough] = {from.AddDays(-1).ToDateTime(TimeOnly.MinValue)} WHERE [Id] = {account.Id};
            """);
    }

    private static async Task<(int Transactions, int Stored, int Lines, int Rates, int Executions, int Tenants)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (
            await db.Transactions.IgnoreQueryFilters().CountAsync(),
            await db.StoredValuations.IgnoreQueryFilters().CountAsync(),
            (await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [StoredValuationLines]").ToListAsync()).Single(),
            await db.FxRates.CountAsync(),
            await db.ReportExecutions.IgnoreQueryFilters().CountAsync(),
            await db.Tenants.CountAsync());
    }

    private static async Task<byte[]> ReadFileAsync(Guid tenantId, Guid executionId)
    {
        var path = PathOf(tenantId, executionId);
        File.Exists(path).ShouldBeTrue();
        return await File.ReadAllBytesAsync(path);
    }

    private static string PathOf(Guid tenantId, Guid executionId) =>
        Path.Combine(ReportStoragePaths.Root, tenantId.ToString("D"), $"{executionId:D}.pdf");

    private static string Text(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return string.Join('\n', document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))));
    }
}
