using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R13, R14, R22, R31: the repeat of an approved record, and a hit an answer returns
/// again.</summary>
[Parallelizable]
public class ScreeningRepeatTests : TestBase
{
    private static InMemoryScreeningChecks Provider => FunctionalTestSetup.WebApiServices.GetRequiredService<InMemoryScreeningChecks>();

    private static async Task<ScreeningRepeatOutcome> RepeatAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RequestRepeatScreenings>().RunAsync();
    }

    /// <summary>The world of withdrawals §10 with Ned's record approved by the fixture, on the connection simulator.</summary>
    private static async Task<NominatedWorld> ApprovedWorldAsync(int? repeatDays = 30, string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id, repeatDays: repeatDays);
        return world;
    }

    [Test]
    public async Task AnApprovedPartyNeverScreenedByAProvider_IsDueAtOnce_WithTheApprovedParticulars()
    {
        var world = await ApprovedWorldAsync();

        (await RepeatAsync()).ShouldBe(new ScreeningRepeatOutcome(1, 0));

        var screening = (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
        (screening.Kind, screening.Status, screening.Trigger, screening.Connection, screening.RequestedByUserId)
            .ShouldBe((ScreeningKind.Provider, ScreeningStatus.Pending, (ScreeningTrigger?)ScreeningTrigger.Repeat, "simulator", (int?)null));
        screening.Particulars.ShouldBe(new ScreenedParticulars("Jordan", null, "Fixture", new DateOnly(1984, 3, 17)));
        (await DecisionHttp.StoredRecordAsync(world.Customer.PublicId))!.ApprovedSubmission!.Id.ShouldBe(screening.SubmissionId);
    }

    [Test]
    public async Task APartyScreenedWithinTheDays_IsNotDue_AndOneScreenedBeforeIs()
    {
        var recent = await ApprovedWorldAsync();
        var old = await ApprovedWorldAsync(name: "South Advisory", code: "south-advisory");
        await ScreeningHttp.AddAnsweredAsync(recent.Customer.PublicId, DateTimeOffset.UtcNow.AddDays(-30).AddHours(1));
        await ScreeningHttp.AddAnsweredAsync(old.Customer.PublicId, DateTimeOffset.UtcNow.AddDays(-30).AddHours(-1));

        (await RepeatAsync()).ShouldBe(new ScreeningRepeatOutcome(1, 0));

        (await ScreeningHttp.StoredScreeningsAsync(recent.Customer.PublicId)).Count.ShouldBe(1);
        (await ScreeningHttp.StoredScreeningsAsync(old.Customer.PublicId))
            .Count(row => row.Status == ScreeningStatus.Pending && row.Trigger == ScreeningTrigger.Repeat).ShouldBe(1);
    }

    [Test]
    public async Task AnOwnSearch_DoesNotStandForAProviderScreening()
    {
        var world = await ApprovedWorldAsync();
        var party = EvidenceHttp.PartyIdOf(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);

        (await RepeatAsync()).Written.ShouldBe(1);
    }

    [Test]
    public async Task ASecondRunOnTheSameDay_WritesNothing()
    {
        var world = await ApprovedWorldAsync(repeatDays: 1);
        await RepeatAsync();

        (await RepeatAsync()).ShouldBe(new ScreeningRepeatOutcome(0, 0));

        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task ATenantThatDoesNotRepeat_HasNoConnection_OrOneThisHostDoesNotHave_OrIsDisabled_IsLeftOut()
    {
        var noRepeat = await ApprovedWorldAsync(repeatDays: null);
        var noConnection = await ApprovedWorldAsync(name: "East Advisory", code: "east-advisory");
        await ScreeningHttp.SetTenantAsync(noConnection.Tenant.Id, connection: null);
        var gone = await ApprovedWorldAsync(name: "West Advisory", code: "west-advisory");
        await ScreeningHttp.SetTenantAsync(gone.Tenant.Id, connection: "gone-provider");
        var disabled = await ApprovedWorldAsync(name: "South Advisory", code: "south-advisory");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.Tenants.SingleAsync(row => row.Id == disabled.Tenant.Id)).Disable();
            await db.SaveChangesAsync();
        }

        (await RepeatAsync()).ShouldBe(new ScreeningRepeatOutcome(0, 0));

        foreach (var world in new[] { noRepeat, noConnection, gone, disabled })
        {
            (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
        }
    }

    [Test]
    public async Task ADisabledCustomer_AndARecordWithNoApproval_AreLeftOut()
    {
        var world = await ApprovedWorldAsync();
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.DomainUsers.IgnoreQueryFilters().SingleAsync(row => row.Id == world.Customer.Id)).Disable();
            await db.SaveChangesAsync();
        }

        var (submitted, _, _) = await DecisionHttp.ReadyWorldAsync("South Advisory", "south-advisory");
        await ScreeningHttp.SetTenantAsync(submitted.Tenant.Id);
        await DecisionHttp.SubmitAsync(submitted.AdviserToken.AccessToken, submitted.Customer.PublicId);
        var afterSubmit = (await ScreeningHttp.StoredScreeningsAsync(submitted.Customer.PublicId)).Count;

        (await RepeatAsync()).ShouldBe(new ScreeningRepeatOutcome(0, 0));

        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
        (await ScreeningHttp.StoredScreeningsAsync(submitted.Customer.PublicId)).Count.ShouldBe(afterSubmit);
    }

    [Test]
    public async Task TheApprovedParticulars_AreScreened_WhileAChangeWaits()
    {
        var world = await ApprovedWorldAsync();
        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["familyName"] = "Changed";
        await DueDiligenceHttp.SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body);

        await RepeatAsync();

        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldHaveSingleItem()
            .Particulars.FamilyName.ShouldBe("Fixture");
    }

    [Test]
    public async Task ARepeatAnswerWithTheSameEntry_KeepsNotAMatch_AndOneWithAnotherDetail_ReopensTheHit()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var entry = new ScreeningAnswerHit("w-SE3", "PoliticallyExposedPerson", "Jordan Fixture", "1961-05-02", null,
            "Sample list of prominent public functions", "Sample entry: a former deputy minister.", 40);
        Provider.Script("Fixture", Provider.Answer(entry));
        Provider.Script("Fixture", Provider.Answer(entry with { Score = 45 }));
        Provider.Script("Fixture", Provider.Answer(entry with { Detail = "Sample entry: a former minister." }));
        await RepeatAsync();
        await ScreeningHttp.SendAsync();
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, customer)).Single();
        var hitId = hit.GetProperty("id").GetGuid();
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hitId, "dismiss"),
            world.TenantAdmin.AccessToken, new { note = "Born 1961.", rowVersion = hit.GetProperty("rowVersion").GetString() }));
        hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, customer)).Single();
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hitId, "confirm"),
            world.SecondTenantAdmin.AccessToken, new { rowVersion = hit.GetProperty("rowVersion").GetString() }));

        await ScreeningHttp.AddPendingAsync(customer, ScreeningTrigger.Repeat);
        await ScreeningHttp.SendAsync();

        var kept = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, customer)).Single();
        kept.GetProperty("status").GetString().ShouldBe("NotAMatch");
        kept.GetProperty("score").GetInt32().ShouldBe(45);
        (await ScreeningHttp.StoredHitsAsync(customer)).Single().Results.Count.ShouldBe(2);

        await ScreeningHttp.AddPendingAsync(customer, ScreeningTrigger.Repeat);
        await ScreeningHttp.SendAsync();

        var reopened = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, customer)).Single();
        reopened.GetProperty("status").GetString().ShouldBe("Open");
        reopened.GetProperty("detail").GetString().ShouldBe("Sample entry: a former minister.");
        var action = reopened.GetProperty("actions").EnumerateArray().Last();
        action.GetProperty("action").GetString().ShouldBe("Reopened");
        action.GetProperty("by").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        action.GetProperty("note").GetString().ShouldBe("The list entry changed.");
        (await ScreeningHttp.StoredHitsAsync(customer)).Count.ShouldBe(1);
    }

    [Test]
    public async Task AHitTheLatestAnswerNoLongerReturns_StaysAsItIs_AndIsNotInTheLatestAnswer()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        Provider.Script("Fixture", Provider.Answer(new ScreeningAnswerHit(
            "w-SE3", "Sanctions", "Jordan Fixture", null, null, "Sample consolidated list", null, 70)));
        await RepeatAsync();
        await ScreeningHttp.SendAsync();
        var seen = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, customer)).Single();

        await ScreeningHttp.AddPendingAsync(customer, ScreeningTrigger.Repeat);
        await ScreeningHttp.SendAsync();

        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, customer)).Single();
        hit.GetProperty("status").GetString().ShouldBe("Open");
        hit.GetProperty("inLatestAnswer").GetBoolean().ShouldBeFalse();
        hit.GetProperty("lastSeenAt").GetDateTimeOffset().ShouldBe(seen.GetProperty("lastSeenAt").GetDateTimeOffset());
    }
}
