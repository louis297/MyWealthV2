using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceDocuments.AdviceDocumentHttp;
using TradeConfirmationHttp = MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceDocuments;

/// <summary>Advice-document R2, R9, R10: a document that a person has made, for a given record that has none.</summary>
[Parallelizable]
public class MakeAdviceDocumentTests : TestBase
{
    private const string NotAvailable = "The advice document is not available to this firm.";
    private const string Exists = "The document of this advice record exists or is being made.";

    [SetUp]
    public void ClearScheduler() => Scheduler.Clear();

    // R9, R12: a record that was given before the firm had the report.
    [Test]
    public async Task ARecordWithNoDocument_GetsOne_InTheNameOfTheCaller()
    {
        var world = await NominatedWorld.CreateAsync();
        var record = await GivenAsync(world);
        await TradeConfirmationHttp.DeliverEventsAsync();
        await BatchHttp.GrantAsync(world.Tenant.PublicId, ReportId);

        var response = await MakeAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, record);

        var id = await IdOfAsync(response);
        response.Headers.Location!.ToString().ShouldEndWith($"/reports/executions/{id}");
        var execution = (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        SnapshotOf(execution).ShouldBe((world.Customer.PublicId, record));
        (execution.PublicId, execution.EventKey, execution.TriggerKind, execution.Status, execution.TriggeredByUserId)
            .ShouldBe((id, $"{record:D}:Document", "Event", "Queued", (int?)world.Adviser.Id));
        execution.CreatedBy.ShouldNotBe("system");
        Scheduler.Enqueued.ShouldBe([id]);

        await RunAsync(id);
        var document = (await AdviceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, record)).GetProperty("document");
        (document.GetProperty("executionId").GetGuid(), AdviceHttp.TextOf(document, "status")).ShouldBe((id, "Succeeded"));
    }

    // R7: the event that comes after a person asked meets the same key.
    [Test]
    public async Task AnEventThatComesLater_MakesNoSecondDocument()
    {
        var world = await GrantedAsync();
        var record = await GivenAsync(world);
        await IdOfAsync(await MakeAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, record));

        await TradeConfirmationHttp.DeliverEventsAsync();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem().TriggeredByUserId.ShouldNotBeNull();
    }

    [Test]
    public async Task AfterAFailure_ANewOneIsMade_AndTheFailedOneStays_WhileAnyOtherIsTheDocument()
    {
        var world = await GrantedAsync();
        var token = world.TenantAdmin.AccessToken;
        var record = await GivenAsync(world);
        await TradeConfirmationHttp.DeliverEventsAsync();
        var first = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        foreach (var status in new[] { "Queued", "Running", "Succeeded" })
        {
            await BatchHttp.SetExecutionStatusAsync(first, status);
            await ShouldBeRefusedAsync(world, record, Exists);
        }

        await BatchHttp.SetExecutionStatusAsync(first, "Failed");
        var second = await IdOfAsync(await MakeAsync(token, world.Customer.PublicId, record));

        (await ExecutionsAsync(world.Tenant.Id)).Select(row => (row.PublicId, row.Status))
            .ShouldBe([(first, "Failed"), (second, "Queued")]);
        await ShouldBeRefusedAsync(world, record, Exists);
    }

    [Test]
    public async Task ARecordThatIsNotGiven_IsRefused_AndAReplacedOneIsTaken()
    {
        var world = await GrantedAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await ShouldBeRefusedAsync(
            world, await AdviceHttp.OpenAsync(token, customer, AdviceHttp.TitleOnly()), "The advice record is not given.");
        var withdrawn = await GivenAsync(world);
        await WithdrawAsync(world, withdrawn);
        await ShouldBeRefusedAsync(world, withdrawn, "The advice record was withdrawn.");
        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();

        var replaced = await GivenAsync(world, title: "The first plan");
        await GivenAsync(world, title: "The second plan", replaces: replaced);
        await IdOfAsync(await MakeAsync(token, customer, replaced));
        SnapshotOf((await ExecutionsAsync(world.Tenant.Id)).Single()).AdviceRecordId.ShouldBe(replaced);
    }

    [Test]
    public async Task WithoutTheGrant_OrWithTheReportOff_ItIsRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        var record = await GivenAsync(world);
        await ShouldBeRefusedAsync(world, record, NotAvailable);

        await BatchHttp.GrantAsync(world.Tenant.PublicId, ReportId);
        await BatchHttp.SetCatalogAsync(ReportId, active: false, triggers: """["event"]""");
        await ShouldBeRefusedAsync(world, record, NotAvailable);

        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task ItTakesNoField()
    {
        var world = await GrantedAsync();
        var record = await GivenAsync(world);

        foreach (var body in new object[] { new { note = "x" }, new { customerId = world.Customer.PublicId }, new { rowVersion = "x" } })
        {
            await MakeAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, record, body).ShouldBeAsync(HttpStatusCode.BadRequest);
        }

        await MakeAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, record, new { }).ShouldBeAsync(HttpStatusCode.Accepted);
    }

    // R2: advice.manage, with the scope and the 404s of the advice record routes.
    [Test]
    public async Task WhoMayAsk_AndWhichRecordTheyFind()
    {
        var world = await GrantedAsync();
        var south = await GrantedAsync("South Advisory", "south-advisory");
        var (customer, record) = (world.Customer.PublicId, await GivenAsync(world));
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var bob = await FunctionalTestSetup.Oidc.SignInAsync("bob@north-advisory.example", "Password1!", "north-advisory");

        await MakeAsync(null, customer, record).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { world.CustomerToken.AccessToken, officer, (await AccountHttp.SignInSystemAdmin()).AccessToken })
        {
            await MakeAsync(token, customer, record).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { bob.AccessToken, south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken })
        {
            await MakeAsync(token, customer, record).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        await MakeAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, record).ShouldBeAsync(HttpStatusCode.NotFound);
        await MakeAsync(world.TenantAdmin.AccessToken, customer, Guid.NewGuid()).ShouldBeAsync(HttpStatusCode.NotFound);
        await MakeAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, record).ShouldBeAsync(HttpStatusCode.NotFound);
        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
        (await ExecutionsAsync(south.Tenant.Id)).ShouldBeEmpty();
    }

    // R10: the route of a failed execution, with the report's own check.
    [Test]
    public async Task TheRetryRoute_MakesAFailedOneAgain_AndNotForAWithdrawnRecord()
    {
        var world = await GrantedAsync();
        var token = world.TenantAdmin.AccessToken;
        var record = await GivenAsync(world);
        await TradeConfirmationHttp.DeliverEventsAsync();
        var first = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        await BatchHttp.SetExecutionStatusAsync(first, "Failed");

        var second = await IdOfAsync(await RetryAsync(token, first));
        SnapshotOf((await ExecutionsAsync(world.Tenant.Id)).Single(row => row.PublicId == second)).AdviceRecordId.ShouldBe(record);

        await BatchHttp.SetExecutionStatusAsync(second, "Failed");
        await WithdrawAsync(world, record);
        await AdviceHttp.ShouldBeRefusedAsync(await RetryAsync(token, second), "Status", "This advice record was withdrawn.");
        (await ExecutionsAsync(world.Tenant.Id)).Count.ShouldBe(2);
    }

    // A document stored by the outbox between the check and the write: one of the two is stored, and nothing is a 500.
    [Test]
    public async Task SeveralAtOnce_MakeOneDocument()
    {
        var world = await GrantedAsync();
        var record = await GivenAsync(world);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => MakeAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, record)));

        responses.Count(response => response.StatusCode == HttpStatusCode.Accepted).ShouldBe(1);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.Accepted))
        {
            await AdviceHttp.ShouldBeRefusedAsync(refused, "Status", Exists);
        }

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
    }

    private static Task<HttpResponseMessage> MakeAsync(string? token, Guid customerId, Guid record, object? body = null) =>
        AdviceHttp.Send(HttpMethod.Post, $"{AdviceHttp.Path(customerId, record)}/document", token, body);

    private static Task<HttpResponseMessage> RetryAsync(string token, Guid execution) =>
        AdviceHttp.Send(HttpMethod.Post, $"/reports/executions/{execution}/retry", token);

    private static async Task ShouldBeRefusedAsync(NominatedWorld world, Guid record, string message) =>
        await AdviceHttp.ShouldBeRefusedAsync(
            await MakeAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, record), "Status", message);

    private static async Task<Guid> IdOfAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, content);
        using var json = JsonDocument.Parse(content);
        AdviceHttp.Names(json.RootElement).ShouldBe(["id"]);
        return json.RootElement.GetProperty("id").GetGuid();
    }
}
