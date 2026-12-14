using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R1, R11, R12, R14: a screening asked for on submit and by a person.</summary>
[Parallelizable]
public class ScreeningRequestTests : TestBase
{
    private const string NoProviderMessage = "The firm has no screening provider.";
    private const string WaitingMessage = "A screening of this party is already waiting for its answer.";

    private static async Task<HttpResponseMessage> RequestAsync(string accessToken, Guid customerId, Guid partyId, string? rowVersion = null)
    {
        rowVersion ??= DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(accessToken, customerId));
        return await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.RequestPath(customerId, partyId), accessToken,
            new Dictionary<string, object?> { ["rowVersion"] = rowVersion });
    }

    [Test]
    public async Task ASubmit_WritesOnePendingScreeningOfTheParty_OnTheTenantsConnection()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var screening = (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
        (screening.Kind, screening.Status, screening.Trigger, screening.Connection)
            .ShouldBe((ScreeningKind.Provider, ScreeningStatus.Pending, (ScreeningTrigger?)ScreeningTrigger.Submission, "simulator"));
        screening.Particulars.ShouldBe(new ScreenedParticulars("Jordan", "Mere", DueDiligenceHttp.FamilyName, new DateOnly(1984, 3, 17)));
        screening.RequestedByUserId.ShouldBeNull();
        var pending = ScreeningHttp.Party(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .GetProperty("pending");
        pending.GetProperty("submission").GetInt32().ShouldBe(1);
        pending.GetProperty("party").GetGuid().ShouldBe(party);
    }

    [Test]
    public async Task ASubmit_WritesNone_WhenAScreeningCoversTheParty()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldAllBe(row => row.Kind == ScreeningKind.OwnSearch);
    }

    [Test]
    public async Task ASubmit_WritesNone_WhenOneWaitsForTheSameParticulars()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        await ScreeningHttp.AddPendingAsync(world.Customer.PublicId, ScreeningTrigger.Request);

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldHaveSingleItem().Trigger.ShouldBe(ScreeningTrigger.Request);
    }

    [Test]
    public async Task ASubmit_WritesNone_ForATenantWithNoConnection_OrOneThisHostDoesNotHave()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var (south, _, _) = await DecisionHttp.ReadyWorldAsync("South Advisory", "south-advisory");
        await ScreeningHttp.SetTenantAsync(south.Tenant.Id, "gone-provider");

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.SubmitAsync(south.AdviserToken.AccessToken, south.Customer.PublicId);

        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
        (await ScreeningHttp.StoredScreeningsAsync(south.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AReturn_LeavesAPendingScreeningAsItIs()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await DecisionHttp.ReturnAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldHaveSingleItem().Status.ShouldBe(ScreeningStatus.Pending);
    }

    [Test]
    public async Task ARequest_WritesAPendingScreening_WithWhoAsked_AlsoWhenOneCoversTheParty()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);

        var id = await EvidenceHttp.CreatedIdAsync(await RequestAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party));

        var screening = (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Single(row => row.PublicId == id);
        (screening.Status, screening.Trigger, screening.RequestedByName, screening.Connection)
            .ShouldBe((ScreeningStatus.Pending, (ScreeningTrigger?)ScreeningTrigger.Request, "Tess Admin", "simulator"));
        var read = ScreeningHttp.Party(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
        read.GetProperty("pending").GetProperty("id").GetGuid().ShouldBe(id);
        read.GetProperty("pending").GetProperty("requestedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
    }

    [Test]
    public async Task ARequest_IsRefused_WithNoProvider_AndWhileOneWaits()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;

        (await DecisionHttp.ErrorsAtAsync(await RequestAsync(token, world.Customer.PublicId, party), "Screening"))
            .ShouldBe([NoProviderMessage]);
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id, "gone-provider");
        (await DecisionHttp.ErrorsAtAsync(await RequestAsync(token, world.Customer.PublicId, party), "Screening"))
            .ShouldBe([NoProviderMessage]);

        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        await EvidenceHttp.CreatedIdAsync(await RequestAsync(token, world.Customer.PublicId, party));
        (await DecisionHttp.ErrorsAtAsync(await RequestAsync(token, world.Customer.PublicId, party), "Screening"))
            .ShouldBe([WaitingMessage]);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task ARequest_WithAStaleRowVersion_Returns409_AndWithoutOne_Is400()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.TenantAdmin.AccessToken;

        var stale = await RequestAsync(token, world.Customer.PublicId, party, DueDiligenceHttp.StaleRowVersion);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var missing = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.RequestPath(world.Customer.PublicId, party), token, new Dictionary<string, object?>());
        (await EvidenceHttp.ErrorKeysAsync(missing)).ShouldBe(["RowVersion"]);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ARequestForAPartyWithoutADateOfBirth_IsRefusedAtParty()
    {
        var world = await NominatedBankAccounts.NominatedWorld.CreateAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.TenantAdmin.AccessToken;
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["dateOfBirth"] = null;
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, body);
        var party = EvidenceHttp.PartyIdOf(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId));

        (await DecisionHttp.ErrorsAtAsync(await RequestAsync(token, world.Customer.PublicId, party), "Party"))
            .ShouldBe(["The party has no name and date of birth to screen."]);
    }

    [Test]
    public async Task AnAdviserASystemAdminAndACustomer_Get403_AndNoBearerIs401()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.AdviserToken.AccessToken, system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await RequestAsync(token, world.Customer.PublicId, party, "AAAAAAAAB9E=")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var anonymous = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.RequestPath(world.Customer.PublicId, party), null, new { rowVersion = "AAAAAAAAB9E=" });
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ATenantAdminOfAnotherTenant_Gets404_AndNothingIsWritten()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var south = await NominatedBankAccounts.NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        await ScreeningHttp.SetTenantAsync(south.Tenant.Id);
        var rowVersion = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        (await RequestAsync(south.TenantAdmin.AccessToken, world.Customer.PublicId, party, rowVersion))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, Guid.NewGuid(), rowVersion))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }
}
