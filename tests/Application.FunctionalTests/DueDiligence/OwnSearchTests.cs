using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R1, R10, R15, R16: <c>POST …/due-diligence/parties/{partyId}/screenings</c>, the own
/// search.</summary>
[Parallelizable]
public class OwnSearchTests : TestBase
{
    [Test]
    public async Task AnOwnSearchWithNoHit_ScreensTheParty_AndKeepsWhatWasSearchedAndWho()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var customer = world.Customer.PublicId;

        var id = await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, customer, party);

        var read = await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, customer);
        read.GetProperty("screened").GetBoolean().ShouldBeTrue();
        var entry = ScreeningHttp.Party(read);
        entry.GetProperty("id").GetGuid().ShouldBe(party);
        entry.GetProperty("screened").GetBoolean().ShouldBeTrue();
        entry.GetProperty("pending").ValueKind.ShouldBe(JsonValueKind.Null);
        entry.GetProperty("hits").GetArrayLength().ShouldBe(0);
        var covering = entry.GetProperty("covering");
        covering.GetProperty("id").GetGuid().ShouldBe(id);
        covering.GetProperty("party").GetGuid().ShouldBe(party);
        covering.GetProperty("kind").GetString().ShouldBe("OwnSearch");
        covering.GetProperty("status").GetString().ShouldBe("Answered");
        covering.GetProperty("trigger").ValueKind.ShouldBe(JsonValueKind.Null);
        covering.GetProperty("connection").ValueKind.ShouldBe(JsonValueKind.Null);
        covering.GetProperty("submission").GetInt32().ShouldBe(1);
        covering.GetProperty("coversParticulars").GetBoolean().ShouldBeTrue();
        covering.GetProperty("searched").GetString().ShouldBe(ScreeningHttp.Searched);
        covering.GetProperty("searchedOn").GetString().ShouldBe(ScreeningHttp.Today);
        covering.GetProperty("searchedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        covering.GetProperty("requestedBy").ValueKind.ShouldBe(JsonValueKind.Null);
        covering.GetProperty("attempts").GetInt32().ShouldBe(0);
        covering.GetProperty("reference").ValueKind.ShouldBe(JsonValueKind.Null);
        covering.GetProperty("hits").GetArrayLength().ShouldBe(0);
        var screened = covering.GetProperty("screened");
        screened.GetProperty("firstName").GetString().ShouldBe("Jordan");
        screened.GetProperty("middleNames").GetString().ShouldBe("Mere");
        screened.GetProperty("familyName").GetString().ShouldBe(DueDiligenceHttp.FamilyName);
        screened.GetProperty("dateOfBirth").GetString().ShouldBe(DueDiligenceHttp.DateOfBirth);
    }

    [Test]
    public async Task AnOwnSearchWithTwoEntries_GivesTwoOpenHits_AndThePartyIsNotScreened()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var customer = world.Customer.PublicId;
        var sanctions = ScreeningHttp.Entry("Sanctions", "Jordan Leeworthy", "Sample consolidated list", "Sample entry: designated.");
        sanctions["dateOfBirth"] = "1950-01-01";
        sanctions["country"] = "AU";

        var id = await ScreeningHttp.OwnSearchAsync(
            world.TenantAdmin.AccessToken, customer, party, [ScreeningHttp.Entry(name: "  Jordan Leeworthy  "), sanctions]);

        var read = await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, customer);
        read.GetProperty("screened").GetBoolean().ShouldBeFalse();
        ScreeningHttp.Party(read).GetProperty("screened").GetBoolean().ShouldBeFalse();
        var hits = ScreeningHttp.Hits(read);
        hits.Length.ShouldBe(2);
        hits.Select(hit => hit.GetProperty("status").GetString()).ShouldAllBe(status => status == "Open");
        hits.Select(hit => hit.GetProperty("source").GetString()).ShouldAllBe(source => source == "OwnSearch");
        hits.Select(hit => hit.GetProperty("kind").GetString()).ShouldBe(["PoliticallyExposedPerson", "Sanctions"], ignoreOrder: true);
        var listed = hits.Single(hit => hit.GetProperty("kind").GetString() == "Sanctions");
        listed.GetProperty("name").GetString().ShouldBe("Jordan Leeworthy");
        listed.GetProperty("listName").GetString().ShouldBe("Sample consolidated list");
        listed.GetProperty("detail").GetString().ShouldBe("Sample entry: designated.");
        listed.GetProperty("dateOfBirth").GetString().ShouldBe("1950-01-01");
        listed.GetProperty("country").GetString().ShouldBe("AU");
        listed.GetProperty("countryName").GetString().ShouldBe("Australia");
        listed.GetProperty("score").ValueKind.ShouldBe(JsonValueKind.Null);
        listed.GetProperty("inLatestAnswer").ValueKind.ShouldBe(JsonValueKind.Null);
        listed.GetProperty("restriction").ValueKind.ShouldBe(JsonValueKind.Null);
        listed.GetProperty("actions").GetArrayLength().ShouldBe(0);
        listed.GetProperty("rowVersion").GetString().ShouldNotBeNullOrEmpty();
        hits.Single(hit => hit.GetProperty("kind").GetString() == "PoliticallyExposedPerson")
            .GetProperty("name").GetString().ShouldBe("Jordan Leeworthy");
        var covering = ScreeningHttp.Party(read).GetProperty("covering");
        covering.GetProperty("id").GetGuid().ShouldBe(id);
        covering.GetProperty("hits").EnumerateArray().Select(hit => hit.GetGuid())
            .ShouldBe(hits.Select(hit => hit.GetProperty("id").GetGuid()), ignoreOrder: true);
    }

    [Test]
    public async Task AStaleRowVersion_Returns409_AndWritesNothing()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();

        var response = await ScreeningHttp.PostOwnSearchAsync(
            world.TenantAdmin.AccessToken, world.Customer.PublicId, party, rowVersion: DueDiligenceHttp.StaleRowVersion);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync());
        (await EvidenceHttp.CodeAsync(response)).ShouldBe("stale_row_version");
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AfterAChangeOfTheFamilyName_ThePartyIsNotScreened()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(token, customer, party);
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["familyName"] = "Leeworthy-Tan";

        await DueDiligenceHttp.SaveAsync(token, customer, body);

        var read = await ScreeningHttp.GetScreeningAsync(token, customer);
        read.GetProperty("screened").GetBoolean().ShouldBeFalse();
        ScreeningHttp.Party(read).GetProperty("covering").ValueKind.ShouldBe(JsonValueKind.Null);
        var listed = (await ScreeningHttp.GetScreeningsAsync(token, customer)).GetProperty("items").EnumerateArray().Single();
        listed.GetProperty("coversParticulars").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AChangeOfTheAddress_KeepsTheCover()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(token, customer, party);
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.AddressOf(body)["country"] = "AU";

        await DueDiligenceHttp.SaveAsync(token, customer, body);

        (await ScreeningHttp.GetScreeningAsync(token, customer)).GetProperty("screened").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task APartyWithoutADateOfBirth_IsRefusedAtParty_AndNothingIsWritten()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["dateOfBirth"] = null;
        await DueDiligenceHttp.SaveAsync(token, customer, body);
        var party = EvidenceHttp.PartyIdOf(await DueDiligenceHttp.GetAsync(token, customer));

        var response = await ScreeningHttp.PostOwnSearchAsync(token, customer, party);

        (await DecisionHttp.ErrorsAtAsync(response, "Party")).ShouldBe(["The party has no name and date of birth to screen."]);
        (await ScreeningHttp.StoredScreeningsAsync(customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task AWrongBody_IsRefusedAtItsField()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var path = ScreeningHttp.OwnSearchPath(world.Customer.PublicId, party);
        var rowVersion = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId));

        var response = await DueDiligenceHttp.Send(HttpMethod.Post, path, token, new Dictionary<string, object?>
        {
            ["searched"] = " ",
            ["searchedOn"] = "2026-13-01",
            ["hits"] = new[] { ScreeningHttp.Entry(kind: "AdverseMedia") },
            ["rowVersion"] = rowVersion
        });

        (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe(["Searched", "SearchedOn", "Hits"], ignoreOrder: true);
        var unknownField = await DueDiligenceHttp.Send(HttpMethod.Post, path, token, new Dictionary<string, object?>
        {
            ["searched"] = ScreeningHttp.Searched,
            ["searchedOn"] = ScreeningHttp.Today,
            ["hits"] = Array.Empty<object>(),
            ["rowVersion"] = rowVersion,
            ["connection"] = "simulator"
        });
        unknownField.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var noRowVersion = await DueDiligenceHttp.Send(HttpMethod.Post, path, token, new Dictionary<string, object?>
        {
            ["searched"] = ScreeningHttp.Searched,
            ["searchedOn"] = ScreeningHttp.Today,
            ["hits"] = Array.Empty<object>()
        });
        (await EvidenceHttp.ErrorKeysAsync(noRowVersion)).ShouldBe(["RowVersion"]);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnAdviserASystemAdminAndACustomer_Get403_AndNoBearerIs401()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var customer = world.Customer.PublicId;
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.AdviserToken.AccessToken, system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await ScreeningHttp.PostOwnSearchAsync(token, customer, party, rowVersion: "AAAAAAAAB9E="))
                .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var anonymous = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.OwnSearchPath(customer, party), accessToken: null, new { });
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await ScreeningHttp.StoredScreeningsAsync(customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task ATenantAdminOfAnotherTenant_OrAPartyOfAnotherCustomer_Gets404_AndNothingIsWritten()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var (south, southParty) = await EvidenceHttp.RecordedWorldAsync("South Advisory", "south-advisory");
        var rowVersion = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        var otherTenant = await ScreeningHttp.PostOwnSearchAsync(
            south.TenantAdmin.AccessToken, world.Customer.PublicId, party, rowVersion: rowVersion);
        var otherParty = await ScreeningHttp.PostOwnSearchAsync(
            world.TenantAdmin.AccessToken, world.Customer.PublicId, southParty, rowVersion: rowVersion);
        var notACustomer = await ScreeningHttp.PostOwnSearchAsync(
            world.TenantAdmin.AccessToken, world.Adviser.PublicId, party, rowVersion: rowVersion);

        otherTenant.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        otherParty.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        notACustomer.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).ShouldBeEmpty();
        (await ScreeningHttp.StoredScreeningsAsync(south.Customer.PublicId)).ShouldBeEmpty();
    }
}
