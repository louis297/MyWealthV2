using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R18 to R21, R23: the send step of <c>screening-sync:{connection}</c>, with the port
/// replaced by a fake (ADR 0021 rule 19).</summary>
[Parallelizable]
public class ScreeningSendTests : TestBase
{
    private static InMemoryScreeningChecks Provider => FunctionalTestSetup.WebApiServices.GetRequiredService<InMemoryScreeningChecks>();

    private static async Task<ScreeningSendOutcome> SendAsync(string connection = FakeScreeningConnections.Simulator)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<SendScreenings>().RunAsync(connection);
    }

    /// <summary>The world of the evidence tests on the connection <c>simulator</c>, with a screening of Ned that waits.</summary>
    private static async Task<(NominatedWorld World, Guid Party, Guid Screening)> WaitingWorldAsync()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        return (world, party, await ScreeningHttp.AddPendingAsync(world.Customer.PublicId));
    }

    /// <summary>A whole record for Olga with <paramref name="familyName"/>, and a screening of it that waits.</summary>
    private static async Task<Guid> OlgaWaitsAsync(NominatedWorld world, string familyName, DateTimeOffset? at = null)
    {
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["firstName"] = "Olga";
        DueDiligenceHttp.PersonOf(body)["middleNames"] = null;
        DueDiligenceHttp.PersonOf(body)["familyName"] = familyName;
        await DueDiligenceHttp.SaveAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, body);
        return await ScreeningHttp.AddPendingAsync(world.OtherCustomer.PublicId, at: at);
    }

    private static ScreeningAnswerHit Hit(string id, string kind = "PoliticallyExposedPerson", int? score = 40) =>
        new(id, kind, "Jordan Leeworthy", "1961-05-02", null, "Sample list of prominent public functions",
            "Sample entry: a former deputy minister.", score);

    private static async Task<Domain.Entities.ScreeningConnectionState?> StateAsync(string connection = FakeScreeningConnections.Simulator)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ScreeningConnectionStates.AsNoTracking().SingleOrDefaultAsync(row => row.Connection == connection);
    }

    [Test]
    public async Task ACheck_SendsTheIdTheNameAndTheDateOfBirth_AndNothingElse()
    {
        var (world, _, screening) = await WaitingWorldAsync();

        var outcome = await SendAsync();

        outcome.ShouldBe(new ScreeningSendOutcome(1, 0, false));
        var (connection, check) = Provider.Requests.ShouldHaveSingleItem();
        connection.ShouldBe("simulator");
        check.ShouldBe(new ScreeningCheck(screening, "Jordan", "Mere", DueDiligenceHttp.FamilyName, new DateOnly(1984, 3, 17)));
        JsonSerializer.Serialize(check).ShouldNotContain(world.Customer.PublicId.ToString());
    }

    [Test]
    public async Task AnAnswerWithNoHit_AnswersTheScreening_AndScreensTheParty()
    {
        var (world, _, screening) = await WaitingWorldAsync();

        await SendAsync();

        var stored = (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Single();
        (stored.Status, stored.Attempts).ShouldBe((ScreeningStatus.Answered, 1));
        stored.Reference.ShouldStartWith("fake-SC");
        stored.AnsweredAt.ShouldNotBeNull();
        stored.LastAttemptAt.ShouldNotBeNull();
        var read = await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        read.GetProperty("screened").GetBoolean().ShouldBeTrue();
        ScreeningHttp.Party(read).GetProperty("covering").GetProperty("id").GetGuid().ShouldBe(screening);
        ScreeningHttp.Party(read).GetProperty("pending").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AnAnswerWithTwoHits_GivesTheParty_TwoOpenHitsOfTheProvider()
    {
        var (world, _, screening) = await WaitingWorldAsync();
        Provider.Script(DueDiligenceHttp.FamilyName, ScreeningCheckResult.Answered(new ScreeningAnswer(
            "w-SC14", [Hit("w-SE3"), Hit("w-SE4", "Sanctions", score: 100)], More: true)));

        await SendAsync();

        var read = await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        read.GetProperty("screened").GetBoolean().ShouldBeFalse();
        var hits = ScreeningHttp.Hits(read);
        hits.Length.ShouldBe(2);
        hits.ShouldAllBe(hit => hit.GetProperty("source").GetString() == "Provider"
                                && hit.GetProperty("status").GetString() == "Open"
                                && hit.GetProperty("inLatestAnswer").GetBoolean());
        hits.Select(hit => hit.GetProperty("score").GetInt32()).ShouldBe([40, 100], ignoreOrder: true);
        var covering = ScreeningHttp.Party(read).GetProperty("covering");
        covering.GetProperty("id").GetGuid().ShouldBe(screening);
        covering.GetProperty("reference").GetString().ShouldBe("w-SC14");
        covering.GetProperty("moreHits").GetBoolean().ShouldBeTrue();
        covering.GetProperty("hits").GetArrayLength().ShouldBe(2);
        var stored = await ScreeningHttp.StoredHitsAsync(world.Customer.PublicId);
        stored.Select(hit => (hit.Connection, hit.OutsideId)).ShouldBe([("simulator", "w-SE3"), ("simulator", "w-SE4")], ignoreOrder: true);
    }

    [TestCase(ScreeningFailure.Unreachable)]
    [TestCase(ScreeningFailure.Timeout)]
    [TestCase(ScreeningFailure.Unauthorized)]
    [TestCase(ScreeningFailure.Unavailable)]
    [TestCase(ScreeningFailure.BadResponse)]
    public async Task AFailure_LeavesTheScreeningWaiting_WithItsKind_AndTheNextRunSendsTheSameCheckId(ScreeningFailure failure)
    {
        var (world, _, screening) = await WaitingWorldAsync();
        Provider.Failure = failure;

        (await SendAsync()).ShouldBe(new ScreeningSendOutcome(0, 1, false));

        var stored = (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Single();
        (stored.Status, stored.LastFailure, stored.Attempts).ShouldBe((ScreeningStatus.Pending, (ScreeningFailure?)failure, 1));
        var pending = ScreeningHttp.Party(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .GetProperty("pending");
        pending.GetProperty("lastFailure").GetString().ShouldBe(failure.ToString());
        pending.GetProperty("attempts").GetInt32().ShouldBe(1);

        Provider.Failure = null;
        await SendAsync();

        Provider.Requests.Select(request => request.Check.CheckId).ShouldBe([screening, screening]);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Single().Status.ShouldBe(ScreeningStatus.Answered);
    }

    [Test]
    public async Task AnAnswerThatCannotBeStored_IsStoredInNoPart_AndFailsAsInvalidAnswer()
    {
        var (world, _, _) = await WaitingWorldAsync();
        Provider.Script(DueDiligenceHttp.FamilyName, ScreeningCheckResult.Answered(new ScreeningAnswer(
            "w-SC14", [Hit("w-SE3"), Hit("w-SE4", "AdverseMedia")], More: false)));

        (await SendAsync()).ShouldBe(new ScreeningSendOutcome(0, 1, false));

        var stored = (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Single();
        (stored.Status, stored.LastFailure, stored.Reference).ShouldBe((ScreeningStatus.Pending, (ScreeningFailure?)ScreeningFailure.InvalidAnswer, (string?)null));
        (await ScreeningHttp.StoredHitsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ADisabledTenant_GetsNoFirstSend_ButAScreeningAlreadyTriedIsSentAgain()
    {
        var (world, _, first) = await WaitingWorldAsync();
        Provider.Failure = ScreeningFailure.Timeout;
        await SendAsync();
        Provider.Failure = null;
        var second = await OlgaWaitsAsync(world, "Other");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var tenant = await db.Tenants.SingleAsync(row => row.Id == world.Tenant.Id);
            tenant.Disable();
            await db.SaveChangesAsync();
        }

        await SendAsync();

        Provider.Requests.Select(request => request.Check.CheckId).ShouldBe([first, first]);
        (await ScreeningHttp.StoredScreeningsAsync(world.OtherCustomer.PublicId)).Single(row => row.PublicId == second)
            .Attempts.ShouldBe(0);
    }

    [Test]
    public async Task OneFailure_DoesNotStopTheNextScreening_AndTheOldestIsSentFirst()
    {
        var (world, _, ned) = await WaitingWorldAsync();
        var olga = await OlgaWaitsAsync(world, "Ormsby", DateTimeOffset.UtcNow.AddMinutes(-5));
        Provider.Script("Ormsby", ScreeningCheckResult.Failed(ScreeningFailure.BadResponse));

        (await SendAsync()).ShouldBe(new ScreeningSendOutcome(1, 1, false));

        Provider.Requests.Select(request => request.Check.CheckId).ShouldBe([olga, ned]);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Single().Status.ShouldBe(ScreeningStatus.Answered);
    }

    [Test]
    public async Task ThreeOutagesInARow_StopTheRun_AndLeaveTheRestForTheNext()
    {
        var (world, _, _) = await WaitingWorldAsync();
        for (var index = 0; index < 3; index++)
        {
            await ScreeningHttp.AddPendingAsync(world.Customer.PublicId, at: DateTimeOffset.UtcNow.AddMinutes(index + 1));
        }

        Provider.Failure = ScreeningFailure.Unavailable;

        (await SendAsync()).ShouldBe(new ScreeningSendOutcome(0, 3, true));

        Provider.Requests.Count.ShouldBe(3);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Count(row => row.Attempts == 0).ShouldBe(1);
    }

    [Test]
    public async Task AScreeningOfAnotherConnection_IsNotSent()
    {
        var (world, _) = await EvidenceHttp.RecordedWorldAsync();
        await ScreeningHttp.AddPendingAsync(world.Customer.PublicId, connection: "other-provider");

        (await SendAsync()).ShouldBe(new ScreeningSendOutcome(0, 0, false));

        Provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task TheStateOfTheConnection_KeepsTheLastSuccessAndTheLastFailure()
    {
        (await StateAsync()).ShouldBeNull();
        var (world, _, _) = await WaitingWorldAsync();
        Provider.Failure = ScreeningFailure.Unauthorized;
        await SendAsync();

        var failed = (await StateAsync()).ShouldNotBeNull();
        (failed.LastFailure, failed.LastSucceededAt).ShouldBe(((ScreeningFailure?)ScreeningFailure.Unauthorized, (DateTimeOffset?)null));
        failed.LastFailedAt.ShouldNotBeNull();

        Provider.Failure = null;
        await SendAsync();

        var succeeded = (await StateAsync()).ShouldNotBeNull();
        succeeded.LastSucceededAt.ShouldNotBeNull();
        succeeded.LastSucceededAt!.Value.ShouldBeGreaterThan(succeeded.LastFailedAt!.Value);
        succeeded.LastFailure.ShouldBe(ScreeningFailure.Unauthorized);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Single().Status.ShouldBe(ScreeningStatus.Answered);
    }
}
