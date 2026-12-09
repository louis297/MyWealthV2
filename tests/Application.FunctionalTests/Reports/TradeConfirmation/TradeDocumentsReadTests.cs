using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.TradeSettlements;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>
/// Trade-confirmation R25: <c>documents</c> on the fill item of <c>GET /orders/{id}</c> and on <c>execution</c> of the
/// transaction item, of a fill's Transaction and of its Reversal. The same people read the execution and its file.
/// </summary>
[Parallelizable]
public class TradeDocumentsReadTests : TestBase
{
    private static readonly DateTimeOffset RunAt = new(2026, 12, 10, 10, 0, 13, TimeSpan.Zero);

    /// <summary>North with the report on for Ned and a fill of 4 ACME posted, its confirmation queued.</summary>
    private static async Task<(OrderWorld World, Guid OrderId, string FillReport, Guid Confirmation)> ConfirmedAsync()
    {
        var world = await OrderWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        await TurnAsync(world.TenantAdmin, world.Customer.PublicId, enabled: true);
        var (orderId, fillReport) = await BrokenTradeTests.FilledAsync(world, 4m);
        await DeliverEventsAsync();
        return (world, orderId, fillReport, (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId);
    }

    private static async Task<JsonElement> FillDocumentsAsync(string token, Guid orderId) =>
        (await OrderHttp.GetAsync(token, orderId)).GetProperty("fills").EnumerateArray().Single().GetProperty("documents");

    private static async Task<JsonElement> TransactionAsync(string token, Guid transactionId)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, $"/transactions/{transactionId}", token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static (Guid ExecutionId, string Status)? Document(JsonElement documents, string name)
    {
        var document = documents.GetProperty(name);
        return document.ValueKind == JsonValueKind.Null
            ? null
            : (document.GetProperty("executionId").GetGuid(), document.GetProperty("status").GetString()!);
    }

    [Test]
    public async Task TheFillItem_NamesItsConfirmation_AtEachStatus()
    {
        var (world, orderId, _, confirmation) = await ConfirmedAsync();

        var queued = await FillDocumentsAsync(world.TenantAdmin, orderId);
        Document(queued, "confirmation").ShouldBe((confirmation, "Queued"));
        Document(queued, "cancellation").ShouldBeNull();

        await BatchHttp.SetExecutionStatusAsync(confirmation, "Running");
        Document(await FillDocumentsAsync(world.TenantAdmin, orderId), "confirmation").ShouldBe((confirmation, "Running"));

        await BatchHttp.SetExecutionStatusAsync(confirmation, "Queued");
        await FixedClockReportJob.ExecuteAsync(confirmation, RunAt);
        Document(await FillDocumentsAsync(world.TenantAdmin, orderId), "confirmation").ShouldBe((confirmation, "Succeeded"));

        await BatchHttp.SetExecutionStatusAsync(confirmation, "Failed");
        Document(await FillDocumentsAsync(world.TenantAdmin, orderId), "confirmation").ShouldBe((confirmation, "Failed"));
    }

    [Test]
    public async Task AFillWithNoDocument_HasBothNull_AndTheListOfOrdersIsUnchanged()
    {
        var world = await OrderWorld.CreateAsync();
        var (orderId, _) = await BrokenTradeTests.FilledAsync(world, 4m);
        await DeliverEventsAsync();

        var documents = await FillDocumentsAsync(world.TenantAdmin, orderId);

        documents.ValueKind.ShouldBe(JsonValueKind.Object);
        Document(documents, "confirmation").ShouldBeNull();
        Document(documents, "cancellation").ShouldBeNull();
        foreach (var item in await OrderHttp.ListAsync(world.TenantAdmin))
        {
            (!item.TryGetProperty("fills", out var fills) || fills.ValueKind == JsonValueKind.Null).ShouldBeTrue();
        }
    }

    // R25: after a break, on the order, the Transaction and its Reversal, for every reader of the trade.
    [Test]
    public async Task AfterABreak_BothDocuments_AreOnTheFill_TheTransaction_AndTheReversal()
    {
        var (world, orderId, fillReport, confirmation) = await ConfirmedAsync();
        BrokerHttp.Feed.AddBroken(orderId, fillReport);
        await BrokerHttp.RunReportsAsync();
        await DeliverEventsAsync();
        var cancellation = (await ExecutionsAsync(world.Tenant.Id)).Last().PublicId;
        var fill = await FillAsync(orderId);
        var transaction = await TransactionPublicIdAsync(fill.TransactionId!.Value);
        var reversal = await TransactionPublicIdAsync(fill.ReversalTransactionId!.Value);

        foreach (var token in new[] { world.TenantAdmin, world.Adviser, world.CustomerToken })
        {
            var onFill = await FillDocumentsAsync(token, orderId);
            Document(onFill, "confirmation").ShouldBe((confirmation, "Queued"));
            Document(onFill, "cancellation").ShouldBe((cancellation, "Queued"));
            foreach (var id in new[] { transaction, reversal })
            {
                var documents = (await TransactionAsync(token, id)).GetProperty("execution").GetProperty("documents");
                Document(documents, "confirmation").ShouldBe((confirmation, "Queued"));
                Document(documents, "cancellation").ShouldBe((cancellation, "Queued"));
            }
        }

        var listed = await BatchHttp.ReadAsync(world.TenantAdmin, $"/transactions?accountId={world.AccountId}&page=1&pageSize=20");
        listed.GetProperty("items").EnumerateArray()
            .Where(item => item.GetProperty("execution").ValueKind == JsonValueKind.Object)
            .Select(item => Document(item.GetProperty("execution").GetProperty("documents"), "cancellation"))
            .ShouldBe([(cancellation, "Queued"), (cancellation, "Queued")]);
    }

    // R25: the newest execution of a key, by its creation.
    [Test]
    public async Task TheNewestExecutionOfAKey_IsNamed()
    {
        var (world, orderId, _, first) = await ConfirmedAsync();
        await BatchHttp.SetExecutionStatusAsync(first, "Failed");
        var fill = await FillAsync(orderId);
        var second = await StoreExecutionAsync(world.Tenant.Id, world.Customer.PublicId, orderId, fill.PublicId, "Confirmation");

        Document(await FillDocumentsAsync(world.TenantAdmin, orderId), "confirmation").ShouldBe((second, "Queued"));
    }

    // R2, R25: a Customer and the assigned Adviser read and download it; an Adviser who is not the Customer's does not.
    [Test]
    public async Task TheCustomerAndTheAdviser_ReadAndDownloadIt_AndAnotherAdviserGets404()
    {
        var (world, _, _, confirmation) = await ConfirmedAsync();
        await FixedClockReportJob.ExecuteAsync(confirmation, RunAt);

        foreach (var token in new[] { world.CustomerToken, world.Adviser })
        {
            (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{confirmation}", token)).StatusCode.ShouldBe(HttpStatusCode.OK);
            var download = await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{confirmation}/download", token);
            download.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await download.Content.ReadAsByteArrayAsync()).Take(4).ShouldBe("%PDF"u8.ToArray());
        }

        var other = await world.OtherAdviserAsync();
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{confirmation}", other)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{confirmation}/download", other)).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<Guid> TransactionPublicIdAsync(int transactionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Id == transactionId).Select(row => row.PublicId).SingleAsync();
    }
}
