using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Events;
using static MyWealthV2.Application.FunctionalTests.AdviceDocuments.AdviceDocumentHttp;
using TradeConfirmationHttp = MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceDocuments;

/// <summary>Advice-document R3, R5 to R8, R12, R13: from the give of an advice record to one execution of its document.</summary>
[Parallelizable]
public class AdviceDocumentEventTests : TestBase
{
    [SetUp]
    public void ClearScheduler() => Scheduler.Clear();

    [Test]
    public async Task AGivenRecord_GetsOneExecution_WithTheSnapshotAndTheKey_AndItsJobIsQueued()
    {
        var world = await GrantedAsync();
        await TurnOffAsync(world);
        var record = await GivenAsync(world);
        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty("a give does not wait for its document");

        await TradeConfirmationHttp.DeliverEventsAsync();

        var execution = (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        SnapshotOf(execution).ShouldBe((world.Customer.PublicId, record));
        (execution.EventKey, execution.TriggerKind, execution.Status, execution.TriggeredByUserId, execution.CreatedBy)
            .ShouldBe(($"{record:D}:Document", "Event", "Queued", (int?)null, "system"));
        Scheduler.Enqueued.ShouldBe([execution.PublicId]);
    }

    [Test]
    public async Task ASecondDelivery_StoresNothing_AlsoOnceTheDocumentIsMade()
    {
        var world = await GrantedAsync();
        await GivenAsync(world);
        await TradeConfirmationHttp.DeliverEventsAsync();
        var first = (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();

        await TradeConfirmationHttp.RedeliverAsync<AdviceRecordGiven>();
        await BatchHttp.SetExecutionStatusAsync(first.PublicId, "Succeeded");
        await TradeConfirmationHttp.RedeliverAsync<AdviceRecordGiven>();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem().PublicId.ShouldBe(first.PublicId);
        Scheduler.Enqueued.ShouldBe([first.PublicId, first.PublicId], "while it is queued its job is queued again");
    }

    [Test]
    public async Task WithoutTheGrant_OrWithTheReportOff_TheRecordIsGiven_TheEventIsDone_AndNothingIsStored()
    {
        var without = await NominatedWorld.CreateAsync();
        await GivenAsync(without);
        var inactive = await GrantedAsync("South Advisory", "south-advisory");
        await BatchHttp.SetCatalogAsync(ReportId, active: false, triggers: """["event"]""");
        await GivenAsync(inactive);

        await TradeConfirmationHttp.DeliverEventsAsync();

        (await ExecutionsAsync(without.Tenant.Id)).ShouldBeEmpty();
        (await ExecutionsAsync(inactive.Tenant.Id)).ShouldBeEmpty();
        var type = typeof(AdviceRecordGiven).FullName;
        (await AdviceHttp.InDatabaseAsync(db => db.OutboxMessages.Where(row => row.Type == type).Select(row => row.Status).ToListAsync()))
            .ShouldBe(["Processed", "Processed"]);
    }

    [Test]
    public async Task ARecordWithdrawnBeforeTheDelivery_GetsNone_AndAReplacedOneGetsItsOwn()
    {
        var world = await GrantedAsync();
        var withdrawn = await GivenAsync(world, title: "By mistake");
        await WithdrawAsync(world, withdrawn);
        var earlier = await GivenAsync(world, title: "The first plan");
        var later = await GivenAsync(world, title: "The second plan", replaces: earlier);

        await TradeConfirmationHttp.DeliverEventsAsync();

        (await ExecutionsAsync(world.Tenant.Id)).Select(row => SnapshotOf(row).AdviceRecordId)
            .ShouldBe([earlier, later], ignoreOrder: true);
    }

    [Test]
    public async Task ADisabledCustomer_GetsADocument()
    {
        var world = await GrantedAsync();
        var record = await GivenAsync(world);
        await BatchHttp.DisableAsync(world.Customer.PublicId);

        await TradeConfirmationHttp.DeliverEventsAsync();

        SnapshotOf((await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem()).AdviceRecordId.ShouldBe(record);
    }

    // R12: nothing looks for the records that were given before the event existed.
    [Test]
    public async Task ARecordWhoseEventWasNeverStored_HasNone()
    {
        var world = await GrantedAsync();
        await GivenAsync(world);
        await AdviceHttp.InDatabaseAsync(db => db.OutboxMessages.ExecuteDeleteAsync());

        await TradeConfirmationHttp.DeliverEventsAsync();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnEventOfOneTenant_StoresNothingInAnother()
    {
        var north = await GrantedAsync();
        var south = await GrantedAsync("South Advisory", "south-advisory");
        var record = await GivenAsync(north);
        await AdviceHttp.InDatabaseAsync(db => db.OutboxMessages.ExecuteDeleteAsync());

        await PublishAsync(new AdviceRecordGiven(south.Tenant.Id, record, DateTimeOffset.UtcNow));
        (await ExecutionsAsync(south.Tenant.Id)).ShouldBeEmpty();
        (await ExecutionsAsync(north.Tenant.Id)).ShouldBeEmpty();

        await PublishAsync(new AdviceRecordGiven(north.Tenant.Id, record, DateTimeOffset.UtcNow));
        (await ExecutionsAsync(north.Tenant.Id)).ShouldHaveSingleItem();
        (await ExecutionsAsync(south.Tenant.Id)).ShouldBeEmpty();
    }

    /// <summary>R8: a stored "off" for this report, which no route writes.</summary>
    private static Task TurnOffAsync(NominatedWorld world) => AdviceHttp.InDatabaseAsync(async db =>
    {
        var reportId = await db.Reports.Where(row => row.PublicId == ReportId).Select(row => row.Id).SingleAsync();
        var choice = CustomerAutomaticReport.Create(world.Tenant.Id, world.Customer.Id, reportId, enabled: false);
        choice.CreatedBy = "test";
        db.CustomerAutomaticReports.Add(choice);
        await db.SaveChangesAsync();
    });

    private static async Task PublishAsync(AdviceRecordGiven raised)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPublisher>().Publish(raised);
    }
}
