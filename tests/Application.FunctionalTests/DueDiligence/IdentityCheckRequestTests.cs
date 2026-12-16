using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EntityHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R1 to R3, R9 to R16, R32: asking for a check, its refusals, a cancel, and the
/// checks on the evidence read.</summary>
[Parallelizable]
public class IdentityCheckRequestTests : TestBase
{
    private const string NoProviderMessage = "The firm has no identity check provider.";
    private const string WaitingMessage = "An identity check of this party with these details is already waiting for its answer.";
    private const string TwentyMessage = "A party holds at most 20 identity checks.";
    private const string DocumentMessage = "Document must be an identity document of this party that holds a number.";
    private const string NoParticularsMessage = "The party has no name and date of birth to check.";

    private static async Task<(NominatedWorld World, Guid Party)> CheckedWorldAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync(name, code);
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        return (world, party);
    }

    [Test]
    public async Task ACheckWithADocument_WritesOnePendingCheck_OfTheParticularsOfTheCurrentSubmission()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var body = IdentityCheckHttp.Body(passport);
        ((Dictionary<string, object?>)body["consent"]!)["how"] = "  Signed application form, section 4.  ";

        var id = await EvidenceHttp.CreatedIdAsync(await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party, body));

        var check = (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
        check.PublicId.ShouldBe(id);
        check.Status.ShouldBe(IdentityCheckStatus.Pending);
        check.Particulars.ShouldBe(new ScreenedParticulars("Jordan", "Mere", DueDiligenceHttp.FamilyName, new DateOnly(1984, 3, 17)));
        check.DocumentId.ShouldBe(await IdentityCheckHttp.DocumentIdAsync(passport));
        check.Consent.ShouldBe(new IdentityCheckConsent(new DateOnly(2026, 12, 16), IdentityCheckHttp.ConsentHow));
        (check.Connection, check.ProviderCountry).ShouldBe(("simulator", "NZ"));
        (check.RequestedByUserId, check.RequestedByName).ShouldBe((world.Adviser.Id, world.Adviser.Name));
        check.Attempts.ShouldBe(0);
    }

    [Test]
    public async Task ACheck_IsOnTheEvidenceRead_WithWhatItKept_AndTheProviderOfTheTenant()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var id = await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party, passport);

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);

        var provider = evidence.GetProperty("identityCheckProvider");
        (provider.GetProperty("connection").GetString(), provider.GetProperty("country").GetString(),
            provider.GetProperty("countryName").GetString()).ShouldBe(("simulator", "NZ", "New Zealand"));
        var item = IdentityCheckHttp.Checks(evidence, party).ShouldHaveSingleItem();
        item.EnumerateObject().Select(property => property.Name).ShouldBe([
            "id", "status", "checked", "submission", "matchesParticulars", "document", "consent", "connection", "country",
            "countryName", "requestedBy", "requestedAt", "attempts", "lastAttemptAt", "lastFailure", "answeredAt",
            "reference", "results", "cancelled", "inEvidence"
        ], ignoreOrder: true);
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("status").GetString().ShouldBe("Pending");
        var kept = item.GetProperty("checked");
        (kept.GetProperty("firstName").GetString(), kept.GetProperty("middleNames").GetString(),
            kept.GetProperty("familyName").GetString(), kept.GetProperty("dateOfBirth").GetString())
            .ShouldBe(("Jordan", "Mere", DueDiligenceHttp.FamilyName, "1984-03-17"));
        item.GetProperty("submission").GetInt32().ShouldBe(1);
        item.GetProperty("matchesParticulars").GetBoolean().ShouldBeTrue();
        var document = item.GetProperty("document");
        document.EnumerateObject().Select(property => property.Name).ShouldBe(["id", "type", "issuingCountry", "removed"], ignoreOrder: true);
        (document.GetProperty("id").GetGuid(), document.GetProperty("type").GetString(),
            document.GetProperty("issuingCountry").GetString(), document.GetProperty("removed").GetBoolean())
            .ShouldBe((passport, "Passport", "NZ", false));
        (item.GetProperty("consent").GetProperty("givenOn").GetString(), item.GetProperty("consent").GetProperty("how").GetString())
            .ShouldBe(("2026-12-16", IdentityCheckHttp.ConsentHow));
        (item.GetProperty("connection").GetString(), item.GetProperty("country").GetString(), item.GetProperty("countryName").GetString())
            .ShouldBe(("simulator", "NZ", "New Zealand"));
        item.GetProperty("requestedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        item.GetProperty("attempts").GetInt32().ShouldBe(0);
        item.GetProperty("lastFailure").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("answeredAt").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("reference").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("results").GetArrayLength().ShouldBe(0);
        item.GetProperty("cancelled").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("inEvidence").GetBoolean().ShouldBeFalse();
        item.ToString().ShouldNotContain(EvidenceHttp.Number);
    }

    [Test]
    public async Task ACheckWithNoDocument_ReadsDocumentNull_AndATenantWithNoProvider_ReadsNoProvider()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party);

        IdentityCheckHttp.Checks(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId), party)
            .ShouldHaveSingleItem().GetProperty("document").ValueKind.ShouldBe(JsonValueKind.Null);
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id, null);
        (await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId)).GetProperty("identityCheckProvider")
            .ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ACheck_IsNoLongerOfTheParticulars_AfterTheFamilyNameChanges()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party);
        var body = DueDiligenceHttp.Body(DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId)));
        DueDiligenceHttp.PersonOf(body)["familyName"] = "Leeworthy-Ngata";
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, body);

        var item = IdentityCheckHttp.Checks(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId), party).ShouldHaveSingleItem();
        item.GetProperty("matchesParticulars").GetBoolean().ShouldBeFalse();
        item.GetProperty("checked").GetProperty("familyName").GetString().ShouldBe(DueDiligenceHttp.FamilyName);
    }

    [Test]
    public async Task ACheck_MayBeAskedForWhileTheRecordIsSubmitted()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var response = await IdentityCheckHttp.PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task ASaveAndASubmit_WriteNoCheck()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ACheck_IsRefused_WithNoProvider_OrOneThisHostDoesNotHave()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;

        (await DecisionHttp.ErrorsAtAsync(await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party), "IdentityCheck"))
            .ShouldBe([NoProviderMessage]);
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id, "gone-provider");
        (await DecisionHttp.ErrorsAtAsync(await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party), "IdentityCheck"))
            .ShouldBe([NoProviderMessage]);
        (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ASecondCheckOfTheSameDetails_IsRefusedWhileTheFirstWaits_AndAnotherDocumentIsNot()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var first = await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party, passport);

        (await DecisionHttp.ErrorsAtAsync(
                await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party, IdentityCheckHttp.Body(passport)), "IdentityCheck"))
            .ShouldBe([WaitingMessage]);
        await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party);
        (await DecisionHttp.ErrorsAtAsync(await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party), "IdentityCheck"))
            .ShouldBe([WaitingMessage]);
        await DecisionHttp.ShouldBeNoContent(await IdentityCheckHttp.CancelAsync(token, world.Customer.PublicId, first));
        await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party, passport);

        (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).Count.ShouldBe(3);
    }

    [Test]
    public async Task TheTwentyFirstCheckOfAParty_IsRefused_AndACancelledOneDoesNotCount()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        for (var index = 0; index < 19; index++)
        {
            await IdentityCheckHttp.AddStoredCheckAsync(world.Customer.PublicId, party, world.Adviser.Id, results: []);
        }

        await IdentityCheckHttp.AddStoredCheckAsync(world.Customer.PublicId, party, world.Adviser.Id, cancelled: true);
        var twentieth = await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party);
        await DecisionHttp.ShouldBeNoContent(await IdentityCheckHttp.CancelAsync(token, world.Customer.PublicId, twentieth));
        await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party);

        (await DecisionHttp.ErrorsAtAsync(
                await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party, IdentityCheckHttp.Body(passport)), "IdentityCheck"))
            .ShouldBe([TwentyMessage]);
    }

    [Test]
    public async Task ADocumentOfAnotherParty_ARemovedOne_ASupportingOne_OneWithNoNumber_OrAnUnknownId_IsRefusedAtDocument()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var otherParty = await EvidenceHttp.RecordAsync(token, world.OtherCustomer.PublicId);
        var otherPassport = await EvidenceHttp.AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty);
        var removed = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, EvidenceHttp.Passport("LM111111"));
        await DecisionHttp.ShouldBeNoContent(
            await EvidenceHttp.Send(HttpMethod.Delete, EvidenceHttp.DocumentPath(world.Customer.PublicId, removed), token));
        var utility = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, new Dictionary<string, object?>
        {
            ["type"] = "UtilityDocument",
            ["description"] = "Power bill, November 2026",
            ["issuingCountry"] = "NZ",
            ["issueDate"] = "2026-11-20"
        });
        var birth = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, new Dictionary<string, object?>
        {
            ["type"] = "BirthCertificate",
            ["issuingCountry"] = "NZ",
            ["issueDate"] = "1984-04-02"
        });

        foreach (var document in new[] { otherPassport, removed, utility, birth, Guid.NewGuid() })
        {
            (await DecisionHttp.ErrorsAtAsync(
                    await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party, IdentityCheckHttp.Body(document)), "Document"))
                .ShouldBe([DocumentMessage]);
        }

        (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task APartyWithoutADateOfBirth_IsRefusedAtParty()
    {
        var world = await NominatedWorld.CreateAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.TenantAdmin.AccessToken;
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["dateOfBirth"] = null;
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, body);
        var party = EvidenceHttp.PartyIdOf(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId));

        (await DecisionHttp.ErrorsAtAsync(await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party), "Party"))
            .ShouldBe([NoParticularsMessage]);
    }

    [Test]
    public async Task AnEntity_AndAFormerParty_AreRefusedAtParty_AndAPersonWhoIsNotUnderDueDiligenceIsChecked()
    {
        var world = await NominatedWorld.CreateAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.AdviserToken.AccessToken;
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(), JamieWhole(), TrusteeCompany()));
        var ids = PartyIds(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId));

        (await DecisionHttp.ErrorsAtAsync(await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, ids[TrustName]), "Party"))
            .ShouldBe(["Only a person has an identity check."]);
        (await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, ids["Jamie Harper"])).StatusCode.ShouldBe(HttpStatusCode.Created);

        var body = TrustBody(Robin(ids["Robin Harper"]), TrusteeCompany(ids["Example Trustees (2015) Limited"]));
        CustomerEntryOf(body)["id"] = ids[TrustName];
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, body);
        (await DecisionHttp.ErrorsAtAsync(await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, ids["Jamie Harper"]), "Party"))
            .ShouldBe(["The party is not in the current submission."]);
    }

    [Test]
    public async Task AStaleRowVersion_Returns409_AndAMissingOne_Is400_AndAnUnknownField_Is400()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var stale = IdentityCheckHttp.Body(null);
        stale["rowVersion"] = DueDiligenceHttp.StaleRowVersion;
        var missing = IdentityCheckHttp.Body(null);
        missing["rowVersion"] = null;
        var unknown = IdentityCheckHttp.Body(null);
        unknown["number"] = "LN112233";

        var conflict = await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party, stale);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await EvidenceHttp.CodeAsync(conflict)).ShouldBe("stale_row_version");
        (await EvidenceHttp.ErrorKeysAsync(await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party, missing)))
            .ShouldBe(["RowVersion"]);
        (await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party, unknown)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ACancel_KeepsWhoAndWhen_AndASecondCancel_OrOneOfAnAnsweredCheck_Is400AtStatus()
    {
        var (world, party) = await CheckedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var id = await IdentityCheckHttp.AskAsync(token, world.Customer.PublicId, party);
        var answered = await IdentityCheckHttp.AddStoredCheckAsync(world.Customer.PublicId, party, world.Adviser.Id, results: []);

        await DecisionHttp.ShouldBeNoContent(await IdentityCheckHttp.CancelAsync(token, world.Customer.PublicId, id));

        var check = (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).Single(row => row.PublicId == id);
        (check.Status, check.CancelledByUserId, check.CancelledByName)
            .ShouldBe((IdentityCheckStatus.Cancelled, (int?)world.Adviser.Id, world.Adviser.Name));
        (await DecisionHttp.ErrorsAtAsync(await IdentityCheckHttp.CancelAsync(token, world.Customer.PublicId, id), "Status"))
            .ShouldBe(["The identity check is Cancelled and cannot be cancelled."]);
        (await DecisionHttp.ErrorsAtAsync(await IdentityCheckHttp.CancelAsync(token, world.Customer.PublicId, answered), "Status"))
            .ShouldBe(["The identity check is Answered and cannot be cancelled."]);
        var item = IdentityCheckHttp.Checks(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId), party)
            .Single(row => row.GetProperty("id").GetGuid() == id);
        item.GetProperty("status").GetString().ShouldBe("Cancelled");
        item.GetProperty("cancelled").GetProperty("by").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
    }

    [Test]
    public async Task TheAssignedAdviser_AndATenantAdmin_Ask_AndAnotherAdvisersCustomer_IsNotFound()
    {
        var (world, party) = await CheckedWorldAsync();
        var otherParty = await EvidenceHttp.RecordAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var otherCheck = await IdentityCheckHttp.AskAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, otherParty);

        (await IdentityCheckHttp.PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party)).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        var rowVersion = DueDiligenceHttp.RowVersionOf(
            await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId));
        var body = IdentityCheckHttp.Body(null);
        body["rowVersion"] = rowVersion;
        (await IdentityCheckHttp.PostAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, otherParty, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await IdentityCheckHttp.CancelAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, otherCheck))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await IdentityCheckHttp.CancelAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, otherCheck))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await IdentityCheckHttp.StoredChecksAsync(world.OtherCustomer.PublicId)).ShouldHaveSingleItem().Status
            .ShouldBe(IdentityCheckStatus.Pending);
    }

    [Test]
    public async Task ASystemAdminAndACustomer_Get403_AndNoBearerIs401()
    {
        var (world, party) = await CheckedWorldAsync();
        var check = await IdentityCheckHttp.AskAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);
        var system = await AccountHttp.SignInSystemAdmin();
        var body = IdentityCheckHttp.Body(null);
        body["rowVersion"] = "AAAAAAAAB9E=";

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await IdentityCheckHttp.PostAsync(token, world.Customer.PublicId, party, new Dictionary<string, object?>(body)))
                .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await IdentityCheckHttp.CancelAsync(token, world.Customer.PublicId, check)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var anonymous = await DueDiligenceHttp.Send(
            HttpMethod.Post, IdentityCheckHttp.AskPath(world.Customer.PublicId, party), null, body);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await IdentityCheckHttp.CancelAsync(null!, world.Customer.PublicId, check)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task ATenantAdminOfAnotherTenant_Gets404_AndNothingIsWrittenOrCancelled()
    {
        var (world, party) = await CheckedWorldAsync();
        var (south, _) = await CheckedWorldAsync("South Advisory", "south-advisory");
        var check = await IdentityCheckHttp.AskAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);
        var body = IdentityCheckHttp.Body(null);
        body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        (await IdentityCheckHttp.PostAsync(south.TenantAdmin.AccessToken, world.Customer.PublicId, party, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await IdentityCheckHttp.CancelAsync(south.TenantAdmin.AccessToken, world.Customer.PublicId, check))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await IdentityCheckHttp.CancelAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, check))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await IdentityCheckHttp.PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, Guid.NewGuid(), body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await IdentityCheckHttp.StoredChecksAsync(world.Customer.PublicId)).ShouldHaveSingleItem().Status
            .ShouldBe(IdentityCheckStatus.Pending);
    }
}
