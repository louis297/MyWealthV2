using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R18 to R22: the send step of <c>identity-check-sync:{connection}</c>, with
/// the port replaced by a fake (ADR 0021 rule 19).</summary>
[Parallelizable]
public class IdentityCheckSendTests : TestBase
{
    private static InMemoryIdentityChecks Provider => FunctionalTestSetup.WebApiServices.GetRequiredService<InMemoryIdentityChecks>();

    private static async Task<IdentityCheckSendOutcome> SendAsync(string connection = FakeIdentityCheckConnections.Simulator)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<SendIdentityChecks>().RunAsync(connection);
    }

    /// <summary>The world of the evidence tests on the connection <c>simulator</c>, with Ned's passport and a check of it
    /// that waits.</summary>
    private static async Task<(NominatedWorld World, Guid Party, Guid Passport, Guid Check)> WaitingWorldAsync()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.TenantAdmin.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        return (world, party, passport, await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party, passport));
    }

    /// <summary>A whole record for Olga with <paramref name="familyName"/>, and a check of her with no document that
    /// waits.</summary>
    private static async Task<Guid> OlgaWaitsAsync(NominatedWorld world, string familyName)
    {
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["firstName"] = "Olga";
        DueDiligenceHttp.PersonOf(body)["middleNames"] = null;
        DueDiligenceHttp.PersonOf(body)["familyName"] = familyName;
        var token = world.TenantAdmin.AccessToken;
        await DueDiligenceHttp.SaveAsync(token, world.OtherCustomer.PublicId, body);
        var party = EvidenceHttp.PartyIdOf(await DueDiligenceHttp.GetAsync(token, world.OtherCustomer.PublicId));
        return await IdentityCheckHttp.AskAsync(token, world.OtherCustomer.PublicId, party);
    }

    private static IdentityCheckAnswerResult Result(string source, string document = "Matched", string? detail = null) =>
        new(source, "Matched", "Matched", document, detail);

    private static async Task<IdentityCheckConnectionState?> StateAsync(string connection = FakeIdentityCheckConnections.Simulator)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.IdentityCheckConnectionStates.AsNoTracking().SingleOrDefaultAsync(row => row.Connection == connection);
    }

    private static async Task<DueDiligenceIdentityCheck> StoredAsync(Guid customerId, Guid check) =>
        (await IdentityCheckHttp.StoredChecksAsync(customerId)).Single(row => row.PublicId == check);

    [Test]
    public async Task ACheckOfADocument_SendsTheIdTheNameTheDateOfBirthAndTheDocument_AndNothingElse()
    {
        var (world, party, _, check) = await WaitingWorldAsync();

        (await SendAsync()).ShouldBe(new IdentityCheckSendOutcome(1, 0, false));

        var (connection, sent) = Provider.Requests.ShouldHaveSingleItem();
        connection.ShouldBe("simulator");
        sent.ShouldBe(new IdentityCheckQuestion(
            check, "Jordan", "Mere", DueDiligenceHttp.FamilyName, new DateOnly(1984, 3, 17),
            new IdentityCheckQuestionDocument("Passport", "NZ", EvidenceHttp.Number, new DateOnly(2032, 5, 4))));
        var json = JsonSerializer.Serialize(sent);
        json.ShouldNotContain(world.Customer.PublicId.ToString());
        json.ShouldNotContain(party.ToString());
        json.ShouldNotContain(IdentityCheckHttp.ConsentHow);
    }

    [Test]
    public async Task ACheckWithNoDocument_SendsNoDocument()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        await IdentityCheckHttp.AskAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);

        await SendAsync();

        Provider.Requests.ShouldHaveSingleItem().Check.Document.ShouldBeNull();
    }

    [Test]
    public async Task AnAnswerWithTwoResults_AnswersTheCheck_WithTheResultsInTheirOrder_OnTheEvidenceRead()
    {
        var (world, party, _, check) = await WaitingWorldAsync();
        Provider.Script(DueDiligenceHttp.FamilyName, IdentityCheckCallResult.Answered(new IdentityCheckAnswer(
            "w-IC7", [Result("Sample passport register"), Result("Sample credit file", "NotChecked", "  Address on file.  ")])));

        await SendAsync();

        var stored = await StoredAsync(world.Customer.PublicId, check);
        (stored.Status, stored.Reference, stored.Attempts).ShouldBe((IdentityCheckStatus.Answered, "w-IC7", 1));
        stored.AnsweredAt.ShouldNotBeNull();
        var item = IdentityCheckHttp.Checks(await EvidenceHttp.GetEvidenceAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId), party)
            .ShouldHaveSingleItem();
        item.GetProperty("status").GetString().ShouldBe("Answered");
        item.GetProperty("reference").GetString().ShouldBe("w-IC7");
        item.GetProperty("answeredAt").ValueKind.ShouldBe(JsonValueKind.String);
        var results = item.GetProperty("results").EnumerateArray().ToArray();
        results.Select(result => (
                result.GetProperty("source").GetString(), result.GetProperty("name").GetString(),
                result.GetProperty("dateOfBirth").GetString(), result.GetProperty("document").GetString(),
                result.GetProperty("detail").GetString()))
            .ShouldBe([
                ("Sample passport register", "Matched", "Matched", "Matched", null),
                ("Sample credit file", "Matched", "Matched", "NotChecked", "Address on file.")
            ]);
    }

    [Test]
    public async Task AnAnswerWithNoResult_AnswersTheCheck()
    {
        var (world, _, _, check) = await WaitingWorldAsync();

        await SendAsync();

        var stored = await StoredAsync(world.Customer.PublicId, check);
        stored.Status.ShouldBe(IdentityCheckStatus.Answered);
        stored.Reference.ShouldStartWith("fake-IC");
        stored.Results.ShouldBeEmpty();
    }

    [TestCase(IdentityCheckFailure.Unreachable)]
    [TestCase(IdentityCheckFailure.Timeout)]
    [TestCase(IdentityCheckFailure.Unauthorized)]
    [TestCase(IdentityCheckFailure.Unavailable)]
    [TestCase(IdentityCheckFailure.BadResponse)]
    public async Task AFailure_LeavesTheCheckWaiting_WithItsKind_AndTheNextRunSendsTheSameIdAndContent(IdentityCheckFailure failure)
    {
        var (world, party, _, check) = await WaitingWorldAsync();
        Provider.Failure = failure;

        (await SendAsync()).ShouldBe(new IdentityCheckSendOutcome(0, 1, false));

        var stored = await StoredAsync(world.Customer.PublicId, check);
        (stored.Status, stored.LastFailure, stored.Attempts).ShouldBe((IdentityCheckStatus.Pending, (IdentityCheckFailure?)failure, 1));
        var item = IdentityCheckHttp.Checks(await EvidenceHttp.GetEvidenceAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId), party)
            .ShouldHaveSingleItem();
        item.GetProperty("lastFailure").GetString().ShouldBe(failure.ToString());
        item.GetProperty("attempts").GetInt32().ShouldBe(1);
        item.GetProperty("lastAttemptAt").ValueKind.ShouldBe(JsonValueKind.String);

        Provider.Failure = null;
        await SendAsync();

        var requests = Provider.Requests.Select(request => request.Check).ToList();
        requests.Count.ShouldBe(2);
        requests[1].ShouldBe(requests[0]);
        requests[0].CheckId.ShouldBe(check);
        (await StoredAsync(world.Customer.PublicId, check)).Status.ShouldBe(IdentityCheckStatus.Answered);
    }

    [Test]
    public async Task AnAnswerThatCannotBeStored_IsStoredInNoPart_AndFailsAsInvalidAnswer()
    {
        var (world, _, _, check) = await WaitingWorldAsync();
        Provider.Script(DueDiligenceHttp.FamilyName, IdentityCheckCallResult.Answered(new IdentityCheckAnswer(
            "w-IC7", [Result("Sample passport register"), Result("Sample passport register")])));

        (await SendAsync()).ShouldBe(new IdentityCheckSendOutcome(0, 1, false));

        var stored = await StoredAsync(world.Customer.PublicId, check);
        (stored.Status, stored.LastFailure, stored.Reference)
            .ShouldBe((IdentityCheckStatus.Pending, (IdentityCheckFailure?)IdentityCheckFailure.InvalidAnswer, (string?)null));
        stored.Results.ShouldBeEmpty();
    }

    [Test]
    public async Task ADisabledTenant_GetsNoFirstSend_ButACheckAlreadyTriedIsSentAgain()
    {
        var (world, _, _, first) = await WaitingWorldAsync();
        Provider.Failure = IdentityCheckFailure.Timeout;
        await SendAsync();
        Provider.Failure = null;
        var second = await OlgaWaitsAsync(world, "Ormsby");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var tenant = await db.Tenants.SingleAsync(row => row.Id == world.Tenant.Id);
            tenant.Disable();
            await db.SaveChangesAsync();
        }

        await SendAsync();

        Provider.Requests.Select(request => request.Check.CheckId).ShouldBe([first, first]);
        (await StoredAsync(world.OtherCustomer.PublicId, second)).Attempts.ShouldBe(0);
    }

    [Test]
    public async Task ACancelledCheck_IsNotSent()
    {
        var (world, _, _, check) = await WaitingWorldAsync();
        await DecisionHttp.ShouldBeNoContent(await IdentityCheckHttp.CancelAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, check));

        (await SendAsync()).ShouldBe(new IdentityCheckSendOutcome(0, 0, false));

        Provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task AnAnswer_ForACheckCancelledWhileItWasWithTheProvider_IsDropped()
    {
        var (world, _, _, check) = await WaitingWorldAsync();
        Provider.WhileChecking = async _ =>
            await DecisionHttp.ShouldBeNoContent(
                await IdentityCheckHttp.CancelAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, check));
        Provider.Script(DueDiligenceHttp.FamilyName, IdentityCheckCallResult.Answered(new IdentityCheckAnswer(
            "w-IC7", [Result("Sample passport register")])));

        await SendAsync();

        var stored = await StoredAsync(world.Customer.PublicId, check);
        (stored.Status, stored.Reference, stored.Attempts).ShouldBe((IdentityCheckStatus.Cancelled, (string?)null, 1));
        stored.Results.ShouldBeEmpty();
    }

    [Test]
    public async Task OneFailure_DoesNotStopTheNextCheck_AndTheOldestIsSentFirst()
    {
        var (world, _, _, ned) = await WaitingWorldAsync();
        var olga = await OlgaWaitsAsync(world, "Ormsby");
        Provider.Script(DueDiligenceHttp.FamilyName, IdentityCheckCallResult.Failed(IdentityCheckFailure.BadResponse));

        (await SendAsync()).ShouldBe(new IdentityCheckSendOutcome(1, 1, false));

        Provider.Requests.Select(request => request.Check.CheckId).ShouldBe([ned, olga]);
        (await StoredAsync(world.OtherCustomer.PublicId, olga)).Status.ShouldBe(IdentityCheckStatus.Answered);
    }

    [Test]
    public async Task ThreeOutagesInARow_StopTheRun_AndLeaveTheRestForTheNext()
    {
        var (world, party, _, _) = await WaitingWorldAsync();
        await IdentityCheckHttp.AskAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);
        await OlgaWaitsAsync(world, "Ormsby");
        await OlgaWaitsAsync(world, "Ormsby-Rivers");
        Provider.Failure = IdentityCheckFailure.Unavailable;

        (await SendAsync()).ShouldBe(new IdentityCheckSendOutcome(0, 3, true));

        Provider.Requests.Count.ShouldBe(3);
        (await IdentityCheckHttp.StoredChecksAsync(world.OtherCustomer.PublicId)).Count(row => row.Attempts == 0).ShouldBe(1);
    }

    [Test]
    public async Task ACheckOfAnotherConnection_IsNotSent()
    {
        await WaitingWorldAsync();

        (await SendAsync("other-provider")).ShouldBe(new IdentityCheckSendOutcome(0, 0, false));

        Provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task TheStateOfTheConnection_KeepsTheLastSuccessAndTheLastFailure()
    {
        (await StateAsync()).ShouldBeNull();
        var (world, _, _, check) = await WaitingWorldAsync();
        Provider.Failure = IdentityCheckFailure.Unauthorized;
        await SendAsync();

        var failed = (await StateAsync()).ShouldNotBeNull();
        (failed.LastFailure, failed.LastSucceededAt).ShouldBe(((IdentityCheckFailure?)IdentityCheckFailure.Unauthorized, (DateTimeOffset?)null));
        failed.LastFailedAt.ShouldNotBeNull();

        Provider.Failure = null;
        await SendAsync();

        var succeeded = (await StateAsync()).ShouldNotBeNull();
        succeeded.LastSucceededAt.ShouldNotBeNull();
        succeeded.LastSucceededAt!.Value.ShouldBeGreaterThan(succeeded.LastFailedAt!.Value);
        succeeded.LastFailure.ShouldBe(IdentityCheckFailure.Unauthorized);
        (await StoredAsync(world.Customer.PublicId, check)).Status.ShouldBe(IdentityCheckStatus.Answered);
    }
}
