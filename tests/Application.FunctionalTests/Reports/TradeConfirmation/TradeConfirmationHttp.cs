using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Reports;
using MyWealthV2.Infrastructure.Data;
using UglyToad.PdfPig;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>Calls of the Trade Confirmation tests (trade-confirmation §10).</summary>
internal static class TradeConfirmationHttp
{
    public static readonly Guid ReportId = Guid.Parse("6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88");

    public const string Code = "customer-trade-confirmation";

    /// <summary>A SystemAdmin grants the Trade Confirmation to the Tenant.</summary>
    public static Task GrantAsync(Guid tenantId) => BatchHttp.GrantAsync(tenantId, ReportId);

    /// <summary>A TenantAdmin turns the Trade Confirmation on or off for the Customer.</summary>
    public static Task TurnAsync(string token, Guid customerId, bool enabled) => BatchHttp.TurnAsync(token, customerId, ReportId, enabled);

    public static async Task<List<string>> CatalogCodesAsync(string token)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, "/reports", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray().Select(item => item.GetProperty("code").GetString()!).ToList();
    }

    /// <summary>Delivers the stored domain events as the worker's outbox job does, until none is waiting.</summary>
    public static async Task DeliverEventsAsync()
    {
        for (var run = 0; run < 20; run++)
        {
            await new OutboxProcessor(FunctionalTestSetup.ScopeFactory, TimeProvider.System).Process();
            using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (!await db.OutboxMessages.AnyAsync(row => row.Status == "Pending"))
            {
                return;
            }
        }
    }

    /// <summary>Marks the stored events of a type Pending again, as a second delivery of the outbox would see them.</summary>
    public static async Task RedeliverAsync<TEvent>()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var type = typeof(TEvent).FullName!;
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [OutboxMessages] SET [Status] = N'Pending', [ProcessedAt] = NULL WHERE [Type] = {type}");
        await DeliverEventsAsync();
    }

    /// <summary>The executions of the Trade Confirmation in the Tenant, oldest first.</summary>
    public static async Task<List<ReportExecution>> ExecutionsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && db.Reports.Any(report => report.Id == row.ReportId && report.Code == Code))
            .OrderBy(row => row.Id)
            .ToListAsync();
    }

    /// <summary>The fill of an order with its PublicId.</summary>
    public static async Task<OrderFill> FillAsync(Guid orderId) =>
        (await Orders.OrderHttp.OrderAsync(orderId)).Fills.Single();

    /// <summary>The snapshot of R13 as <c>(customerId, orderId, fillId, document)</c>.</summary>
    public static (Guid CustomerId, Guid OrderId, Guid FillId, string Document) SnapshotOf(ReportExecution execution)
    {
        using var json = JsonDocument.Parse(execution.ParametersJson);
        var root = json.RootElement;
        root.EnumerateObject().Select(property => property.Name).ShouldBe(["customerId", "orderId", "fillId", "document"]);
        return (root.GetProperty("customerId").GetGuid(), root.GetProperty("orderId").GetGuid(), root.GetProperty("fillId").GetGuid(),
            root.GetProperty("document").GetString()!);
    }

    /// <summary>The text of the stored file of an execution, page by page joined by new lines.</summary>
    public static async Task<string> PdfTextAsync(Guid tenantId, Guid executionId)
    {
        var path = Path.Combine(ReportStoragePaths.Root, tenantId.ToString("D"), $"{executionId:D}.pdf");
        File.Exists(path).ShouldBeTrue();
        using var document = PdfDocument.Open(await File.ReadAllBytesAsync(path));
        return string.Join('\n', document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))));
    }

    /// <summary>Stores an execution of the report for the Customer with the trigger kind, without its job; an execution of
    /// an event gets a key of its own.</summary>
    public static async Task<Guid> StoreAsync(int tenantId, Guid customerId, string triggerKind)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reportId = await db.Reports.AsNoTracking().Where(row => row.PublicId == ReportId).Select(row => row.Id).SingleAsync();
        var fillId = Guid.NewGuid();
        var parameters = JsonSerializer.Serialize(new { customerId, orderId = Guid.NewGuid(), fillId, document = "Confirmation" });
        var execution = ReportExecution.Queue(tenantId, reportId, triggerKind, parameters, null,
            eventKey: triggerKind == ReportTriggerKinds.Event ? $"{fillId:D}:Confirmation" : null);
        execution.CreatedBy = "test";
        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync();
        return execution.PublicId;
    }

    /// <summary>Stores an execution of the report for an event, as the handlers do, without its job.</summary>
    public static async Task<Guid> StoreExecutionAsync(int tenantId, Guid customerId, Guid orderId, Guid fillId, string document)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reportId = await db.Reports.AsNoTracking().Where(row => row.PublicId == ReportId).Select(row => row.Id).SingleAsync();
        var parameters = JsonSerializer.Serialize(new { customerId, orderId, fillId, document });
        var execution = ReportExecution.Queue(tenantId, reportId, ReportTriggerKinds.Event, parameters, null, eventKey: $"{fillId:D}:{document}");
        execution.CreatedBy = "system";
        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync();
        return execution.PublicId;
    }
}
