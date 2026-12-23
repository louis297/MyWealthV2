using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.Reports;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>
/// Trade-confirmation R6, R7: the one service that stores an execution for an event. Grant, trigger, choice, key, once.
/// </summary>
[Parallelizable]
public class ReportEventExecutionsTests : TestBase
{
    private const string Snapshot = """{"customerId":"c","orderId":"o","fillId":"f","document":"Confirmation"}""";

    private const string Key = "f:Confirmation";

    private static RecordingReportScheduler Scheduler =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>();

    [SetUp]
    public void ClearScheduler() => Scheduler.Clear();

    /// <summary>North with the report granted and turned on for Ned.</summary>
    private static async Task<OrderWorld> NorthAsync(bool granted = true, bool turnedOn = true)
    {
        var world = await OrderWorld.CreateAsync();
        if (granted)
        {
            await GrantAsync(world.Tenant.PublicId);
        }

        if (granted && turnedOn)
        {
            await ChooseAsync(world, enabled: true);
        }

        return world;
    }

    [Test]
    public async Task OnGrantedActiveAndEvent_StoresOneExecution_WithTheSnapshotTheKeyAndEvent_AndQueuesItsJob()
    {
        var world = await NorthAsync();

        var stored = await QueueAsync(world, readChoice: true);

        stored.ShouldNotBeNull();
        var row = (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        (row.PublicId, row.TriggerKind, row.Status, row.EventKey, row.ParametersJson, row.TriggeredByUserId, row.ScheduleId, row.CreatedBy)
            .ShouldBe((stored.PublicId, "Event", "Queued", Key, Snapshot, (int?)null, (int?)null, "system"));
        (await ReportCodeAsync(row.ReportId)).ShouldBe(Code);
        Scheduler.Enqueued.ShouldBe([stored.PublicId]);
    }

    [Test]
    public async Task TurnedOff_OrNeverChosen_StoresNothing()
    {
        var never = await NorthAsync(turnedOn: false);
        (await QueueAsync(never, readChoice: true)).ShouldBeNull();

        await ChooseAsync(never, enabled: false);
        (await QueueAsync(never, readChoice: true)).ShouldBeNull();

        (await ExecutionsAsync(never.Tenant.Id)).ShouldBeEmpty();
        Scheduler.Enqueued.ShouldBeEmpty();
    }

    [Test]
    public async Task WhenTheChoiceIsNotRead_ACustomerItIsOffFor_GetsOne()
    {
        var world = await NorthAsync(turnedOn: false);

        (await QueueAsync(world, readChoice: false)).ShouldNotBeNull();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task NotGranted_StoresNothing()
    {
        var world = await NorthAsync(granted: false);

        (await QueueAsync(world, readChoice: false)).ShouldBeNull();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task NotActive_OrWithoutTheTriggerEvent_StoresNothing()
    {
        var world = await NorthAsync();

        await BatchHttp.SetCatalogAsync(ReportId, active: false, triggers: """["event"]""");
        (await QueueAsync(world, readChoice: true)).ShouldBeNull();

        await BatchHttp.SetCatalogAsync(ReportId, active: true, triggers: """["manual"]""");
        (await QueueAsync(world, readChoice: true)).ShouldBeNull();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
        Scheduler.Enqueued.ShouldBeEmpty();
    }

    // R7: a second delivery of the same event stores nothing; while the first is Queued its job is queued again.
    [Test]
    public async Task ASecondDelivery_StoresNothing_AndQueuesTheJobAgainWhileQueued()
    {
        var world = await NorthAsync();
        var first = (await QueueAsync(world, readChoice: true)).ShouldNotBeNull();

        (await QueueAsync(world, readChoice: true)).ShouldBeNull();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        Scheduler.Enqueued.ShouldBe([first.PublicId, first.PublicId]);
    }

    [TestCase("Running")]
    [TestCase("Succeeded")]
    public async Task ASecondDelivery_AfterTheJobStarted_StoresAndQueuesNothing(string status)
    {
        var world = await NorthAsync();
        var first = (await QueueAsync(world, readChoice: true)).ShouldNotBeNull();
        await BatchHttp.SetExecutionStatusAsync(first.PublicId, status);
        Scheduler.Clear();

        (await QueueAsync(world, readChoice: true)).ShouldBeNull();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        Scheduler.Enqueued.ShouldBeEmpty();
    }

    // R7: a Failed execution does not hold the key.
    [Test]
    public async Task AFailedExecution_DoesNotHoldTheKey()
    {
        var world = await NorthAsync();
        var first = (await QueueAsync(world, readChoice: true)).ShouldNotBeNull();
        await BatchHttp.SetExecutionStatusAsync(first.PublicId, "Failed");

        var second = (await QueueAsync(world, readChoice: true)).ShouldNotBeNull();

        second.PublicId.ShouldNotBe(first.PublicId);
        (await ExecutionsAsync(world.Tenant.Id)).Select(row => (row.PublicId, row.Status))
            .ShouldBe([(first.PublicId, "Failed"), (second.PublicId, "Queued")], ignoreOrder: true);
    }

    // R7: the key is unique within one report and one Tenant only.
    [Test]
    public async Task TheSameKeyInAnotherTenant_IsAnotherDocument()
    {
        var north = await NorthAsync();
        var south = await OrderWorld.CreateAsync("South Advisory", "south-advisory");
        await GrantAsync(south.Tenant.PublicId);
        await ChooseAsync(south, enabled: true);

        (await QueueAsync(north, readChoice: true)).ShouldNotBeNull();
        (await QueueAsync(south, readChoice: true)).ShouldNotBeNull();

        (await ExecutionsAsync(north.Tenant.Id)).ShouldHaveSingleItem();
        (await ExecutionsAsync(south.Tenant.Id)).ShouldHaveSingleItem();
    }

    /// <summary>Stores the choice of the Customer as <c>PUT /users/customers/{id}/automatic-reports/{reportId}</c> does.</summary>
    private static async Task ChooseAsync(OrderWorld world, bool enabled)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reportId = await db.Reports.AsNoTracking().Where(row => row.PublicId == ReportId).Select(row => row.Id).SingleAsync();
        var choice = CustomerAutomaticReport.Create(world.Tenant.Id, world.Customer.Id, reportId, enabled);
        choice.CreatedBy = "test";
        db.CustomerAutomaticReports.Add(choice);
        await db.SaveChangesAsync();
    }

    private static async Task<ReportExecution?> QueueAsync(OrderWorld world, bool readChoice)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ReportEventExecutions>();
        return await service.QueueAsync(world.Tenant.Id, Code, world.Customer.Id, Snapshot, Key, readChoice, null, CancellationToken.None);
    }

    internal static async Task<List<ReportExecution>> ExecutionsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId).ToListAsync();
    }

    private static async Task<string> ReportCodeAsync(int reportId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Reports.AsNoTracking().Where(row => row.Id == reportId).Select(row => row.Code).SingleAsync();
    }
}
