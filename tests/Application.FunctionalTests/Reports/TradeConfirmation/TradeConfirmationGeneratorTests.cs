using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.TradeSettlements;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>Trade-confirmation R15, R16: the report job makes the confirmation of a posted fill, or refuses.</summary>
[Parallelizable]
public class TradeConfirmationGeneratorTests : TestBase
{
    private static readonly DateTimeOffset RunAt = new(2026, 12, 10, 10, 0, 13, TimeSpan.Zero);

    /// <summary>North with the report on for Ned, a fill of 4 ACME at 100.12 posted and its confirmation queued.</summary>
    private static async Task<(OrderWorld World, Guid OrderId, Guid FillId, Guid ExecutionId)> ConfirmedAsync()
    {
        var world = await OrderWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        await TurnAsync(world.TenantAdmin, world.Customer.PublicId, enabled: true);
        var (orderId, _) = await BrokenTradeTests.FilledAsync(world, 4m);
        await DeliverEventsAsync();
        var fill = await FillAsync(orderId);
        var execution = (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        return (world, orderId, fill.PublicId, execution.PublicId);
    }

    [Test]
    public async Task TheConfirmationOfAPostedFill_Succeeds_AndThePdfHoldsItsLines()
    {
        var (world, orderId, _, executionId) = await ConfirmedAsync();
        var transactionId = await TransactionPublicIdAsync(orderId);

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ErrorMessage).ShouldBe(("Succeeded", (string?)null));
        var text = await PdfTextAsync(world.Tenant.PublicId, executionId);
        foreach (var line in new[]
                 {
                     "North Advisory", "Trade Confirmation", $"Customer: {world.Customer.Name}", "(USD)",
                     $"Reference: {transactionId.ToString("D")[..8]}", "Generated: 2026-12-10 10:00 (UTC)",
                     "We bought for you", "4 ACME, ACME Holdings", "Price", "100.12 USD per unit", "Broker reference", "CN-1",
                     "Order", "Buy 10 ACME, placed", "Gross amount", "400.48 USD", "Brokerage", "5.00 USD",
                     "Total paid from your account", "405.48 USD",
                     "This confirms a trade North Advisory made for you through its broker. It is not advice.", "Page 1 of 1"
                 })
        {
            text.ShouldContain(line);
        }
    }

    // R16: the fill is not found in the Tenant.
    [Test]
    public async Task AFillThatIsNotFound_IsRefused()
    {
        var (world, orderId, _, _) = await ConfirmedAsync();
        var executionId = await StoreExecutionAsync(world.Tenant.Id, world.Customer.PublicId, orderId, Guid.NewGuid(), "Confirmation");

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        await ShouldBeRefusedAsync(executionId, "The trade of this document was not found.");
    }

    // R16: the Account of the fill is not the Customer's.
    [Test]
    public async Task AFillOfAnotherCustomer_IsRefused()
    {
        var (world, orderId, fillId, first) = await ConfirmedAsync();
        await Batches.BatchHttp.SetExecutionStatusAsync(first, "Failed");
        var executionId = await StoreExecutionAsync(world.Tenant.Id, world.People.OtherCustomer.PublicId, orderId, fillId, "Confirmation");

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        await ShouldBeRefusedAsync(executionId, "The trade of this document was not found.");
    }

    // R16: a notice of a fill that is not Broken.
    [Test]
    public async Task ANoticeOfAFillThatWasNotCancelled_IsRefused()
    {
        var (world, orderId, fillId, _) = await ConfirmedAsync();
        var executionId = await StoreExecutionAsync(world.Tenant.Id, world.Customer.PublicId, orderId, fillId, "Cancellation");

        await FixedClockReportJob.ExecuteAsync(executionId, RunAt);

        await ShouldBeRefusedAsync(executionId, "This trade was not cancelled.");
    }

    private static async Task ShouldBeRefusedAsync(Guid executionId, string message)
    {
        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ErrorMessage, row.ResultKey).ShouldBe(("Failed", message, (string?)null));
        (await PerformanceReportHttp.ReadFailureKindAsync(executionId)).ShouldBe("Refused");
    }

    private static async Task<Guid> TransactionPublicIdAsync(Guid orderId)
    {
        var fill = await FillAsync(orderId);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Id == fill.TransactionId).Select(row => row.PublicId).SingleAsync();
    }
}
