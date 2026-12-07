using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.Reports;
using MyWealthV2.Infrastructure.Data;
using UglyToad.PdfPig;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance.PerformanceReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;

/// <summary>Performance-report R12–R15: the world of customer-performance §1.1 through the API, then the job, and the
/// stored PDF.</summary>
[Parallelizable]
public class GenerateCustomerPerformanceTests : TestBase
{
    private static async Task<CustomerPerformanceWorld> WorldAsync()
    {
        var world = await CustomerPerformanceWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        await OpenAsync(world.Token, world.Customer.PublicId, "NZD", "Old broker");
        return world;
    }

    [Test]
    public async Task TheWorkedExample_Succeeds_WithNoAsOf_AndThePdfHoldsItsFigures()
    {
        var world = await WorldAsync();

        var executionId = await QueueAsync(world.Token, new { customerId = world.Customer.PublicId });
        await RunAsync(executionId);

        var row = await ReadExecutionAsync(executionId);
        (row.Status, row.AsOf, row.ResultKey).ShouldBe(("Succeeded", null, $"{world.Tenant.PublicId:D}/{executionId:D}.pdf"));
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain("Performance Report");
        text.ShouldContain("Tenant: North Advisory");
        text.ShouldContain($"Customer: {world.Customer.Name}");
        text.ShouldContain("Period reported: 2026-06-15 to 2026-07-05 (21 days)");
        text.ShouldContain("Period asked for: the first valued day to the last valued day");
        text.ShouldContain("All amounts are in NZD, the reporting currency of North Advisory");
        text.ShouldContain("Status: Approximate. 2 days could not be used. See section 8.");
        foreach (var figure in new[]
                 {
                     "2.4703 %", "2.5136 %", "2.4664 %", "2.5078 %", "63,460.00", "1,501.58", "59,961.58", "25.11", "1,526.69", "47.25",
                     "1.0493 %", "1.4063 %", "2.0505 %", "2.3919 %", "16,959.20", "58,460.00", "+2.47%", "+1.05%", "+1.41%"
                 })
        {
            text.ShouldContain(figure);
        }

        text.ShouldContain("Old broker: held elsewhere.");
        text.ShouldContain("Moved between your accounts");
        text.ShouldContain("USD to NZD 2026-06-17 1.715");
        text.ShouldContain("2026-06-29 to 2026-06-30 (2 days): the exchange rate for USD was too old (row of 2026-06-24).");
    }

    [Test]
    public async Task NoTo_ReadsThroughTheLastValuedDayAtTheTimeOfTheJob()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, new { customerId = world.Customer.PublicId });

        await PerformanceDb.StoreAsync(world.N1, [new PerformanceDb.Day(Jul(6), 38_852.25m)]);
        await PerformanceDb.StoreAsync(world.U1, [new PerformanceDb.Day(Jul(6), 12_145.76m)]);
        await Valuations.ValuationHttp.AddRateAsync("USD", "NZD", Jul(6), 1.7380m);
        await RunAsync(executionId);

        (await ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain("Period reported: 2026-06-15 to 2026-07-06 (22 days)");
        text.ShouldContain("Period asked for: the first valued day to the last valued day");
    }

    [Test]
    public async Task APeriodThatEndsOnAnIncompleteDay_Succeeds_AndIsIncomplete()
    {
        var world = await WorldAsync();

        var executionId = await QueueAsync(world.Token, new { customerId = world.Customer.PublicId, from = "2026-06-01", to = "2026-06-29" });
        await RunAsync(executionId);

        (await ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain("Period reported: 2026-06-15 to 2026-06-29 (15 days)");
        text.ShouldContain("Period asked for: 2026-06-01 to 2026-06-29");
        text.ShouldContain("Status: Incomplete. See section 8.");
        text.ShouldContain("No return is given: the value of 2026-06-29, the last day of the period, is incomplete.");
    }

    [Test]
    public async Task APeriodTheReadRefusesAtTheJob_IsFailed_WithNoFile()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, new { customerId = world.Customer.PublicId, to = "2026-07-05" });

        await DeleteStoredFromAsync(world.N1, Jul(4));
        await RunAsync(executionId);

        var row = await ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey).ShouldBe(("Failed", null));
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    [Test]
    public async Task TheGeneration_WritesNothingButItsFileAndItsStatus()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.Token, new { customerId = world.Customer.PublicId });
        var before = await CountsAsync();

        await RunAsync(executionId);

        (await ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        (await CountsAsync()).ShouldBe(before);
    }

    private static async Task RunAsync(Guid executionId)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);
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
            """);
    }

    private static async Task<(int Transactions, int Stored, int Rates, int Executions)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (
            await db.Transactions.IgnoreQueryFilters().CountAsync(),
            await db.StoredValuations.IgnoreQueryFilters().CountAsync(),
            await db.FxRates.CountAsync(),
            await db.ReportExecutions.IgnoreQueryFilters().CountAsync());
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
