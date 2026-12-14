using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-evidence R14, R19, R22 to R29, R36: a verification, what it keeps, its withdrawal, and what is
/// unverified.</summary>
[Parallelizable]
public class IdentityVerificationTests : TestBase
{
    [Test]
    public async Task AVerificationInPerson_KeepsWhatItVerified_AndTheEvidenceRead_ReturnsIt()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var passport = await AddDocumentAsync(token, world.Customer.PublicId, party);

        var id = await AddVerificationAsync(token, world.Customer.PublicId, party, InPerson(passport));

        var evidence = await GetEvidenceAsync(token, world.Customer.PublicId);
        Unverified(evidence.GetProperty("parties")[0]).ShouldBeEmpty();
        Documents(evidence).Single().GetProperty("inEvidence").GetBoolean().ShouldBeTrue();
        var verification = Verifications(evidence).ShouldHaveSingleItem();
        verification.GetProperty("id").GetGuid().ShouldBe(id);
        verification.GetProperty("method").GetString().ShouldBe("InPerson");
        verification.GetProperty("verifies").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Name", "DateOfBirth"]);
        var verified = verification.GetProperty("verified");
        verified.GetProperty("firstName").GetString().ShouldBe("Jordan");
        verified.GetProperty("middleNames").GetString().ShouldBe("Mere");
        verified.GetProperty("familyName").GetString().ShouldBe(DueDiligenceHttp.FamilyName);
        verified.GetProperty("dateOfBirth").GetString().ShouldBe(DueDiligenceHttp.DateOfBirth);
        verification.GetProperty("matchesParticulars").GetBoolean().ShouldBeTrue();
        verification.GetProperty("documents").EnumerateArray().Select(document => document.GetGuid()).ShouldBe([passport]);
        verification.GetProperty("verifiedOn").GetString().ShouldBe("2026-12-01");
        verification.GetProperty("source").ValueKind.ShouldBe(JsonValueKind.Null);
        verification.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        verification.GetProperty("verifiedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        verification.GetProperty("verifiedBy").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        verification.GetProperty("recordedAt").GetString()!.ShouldEndWith("Z");
        verification.GetProperty("withdrawn").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task EachMethod_IsRecorded_WithWhatItNeeds()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var certified = await AddDocumentAsync(token, world.Customer.PublicId, party, CertifiedLicence());
        var certifiedCopy = InPerson(certified);
        certifiedCopy["method"] = "CertifiedCopy";
        var other = new Dictionary<string, object?>
        {
            ["verifies"] = new[] { "DateOfBirth" },
            ["method"] = "Other",
            ["verifiedOn"] = "2026-12-01",
            ["note"] = "An exception the programme allows."
        };

        await AddVerificationAsync(token, world.Customer.PublicId, party, certifiedCopy);
        await AddVerificationAsync(token, world.Customer.PublicId, party, ElectronicCheck());
        await AddVerificationAsync(token, world.Customer.PublicId, party, other);

        var verifications = Verifications(await GetEvidenceAsync(token, world.Customer.PublicId));
        verifications.Select(row => row.GetProperty("method").GetString()).ShouldBe(["CertifiedCopy", "Electronic", "Other"]);
        verifications[1].GetProperty("source").GetString().ShouldBe("Example Identity Service");
        verifications[1].GetProperty("sourceReference").GetString().ShouldBe("CHK-0000123");
        verifications[1].GetProperty("documents").GetArrayLength().ShouldBe(0);
        var verified = verifications[2].GetProperty("verified");
        verified.GetProperty("familyName").ValueKind.ShouldBe(JsonValueKind.Null);
        verified.GetProperty("dateOfBirth").GetString().ShouldBe(DueDiligenceHttp.DateOfBirth);
    }

    [Test]
    public async Task CertifiedCopy_WithoutACertifiedDocument_Returns400AtDocuments()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var passport = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var body = InPerson(passport);
        body["method"] = "CertifiedCopy";

        (await ErrorKeysAsync(await PostVerificationAsync(token, world.Customer.PublicId, party, body))).ShouldBe(["Documents"]);
    }

    [Test]
    public async Task ADocumentOfAnotherParty_RemovedOrUnknown_Returns400AtDocuments_AndStoresNothing()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var otherParty = await RecordAsync(token, world.OtherCustomer.PublicId);
        var others = await AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty);
        var removed = await AddDocumentAsync(token, world.Customer.PublicId, party);
        (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, removed), token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var document in new[] { others, removed, Guid.NewGuid() })
        {
            (await ErrorKeysAsync(await PostVerificationAsync(token, world.Customer.PublicId, party, InPerson(document))))
                .ShouldBe(["Documents"]);
        }

        (await CountAsync<IdentityVerification>()).ShouldBe(0);
    }

    [Test]
    public async Task AParticularTheRecordDoesNotHold_Returns400AtVerifies()
    {
        var world = await NominatedBankAccounts.NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["dateOfBirth"] = null;
        DueDiligenceHttp.PersonOf(body)["address"] = null;
        var party = await RecordAsync(token, world.Customer.PublicId, body);
        var birth = ElectronicCheck();
        birth["verifies"] = new[] { "DateOfBirth" };
        var address = ElectronicCheck();
        address["verifies"] = new[] { "Name", "Address" };

        (await ErrorKeysAsync(await PostVerificationAsync(token, world.Customer.PublicId, party, birth))).ShouldBe(["Verifies"]);
        (await ErrorKeysAsync(await PostVerificationAsync(token, world.Customer.PublicId, party, address))).ShouldBe(["Verifies"]);
    }

    [Test]
    public async Task AStaleRowVersion_Returns409_AndNone_Returns400()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var stale = ElectronicCheck();
        stale["rowVersion"] = DueDiligenceHttp.StaleRowVersion;
        var none = ElectronicCheck();
        none["rowVersion"] = null;

        var response = await PostVerificationAsync(token, world.Customer.PublicId, party, stale);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("stale_row_version");
        (await ErrorKeysAsync(await PostVerificationAsync(token, world.Customer.PublicId, party, none))).ShouldBe(["RowVersion"]);
    }

    [Test]
    public async Task NoWriteOfTheEvidence_ChangesTheRowVersionOfTheRecord_OrWhatIsMissing()
    {
        var world = await NominatedBankAccounts.NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["address"] = null;
        var party = await RecordAsync(token, world.Customer.PublicId, body);
        var before = await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId);

        var passport = await AddDocumentAsync(token, world.Customer.PublicId, party);
        await AddCopyAsync(token, world.Customer.PublicId, passport);
        var verification = await AddVerificationAsync(token, world.Customer.PublicId, party, InPerson(passport));
        (await WithdrawAsync(token, world.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId);
        DueDiligenceHttp.RowVersionOf(after).ShouldBe(DueDiligenceHttp.RowVersionOf(before));
        DueDiligenceHttp.Missing(after).ShouldBe(["Address"]);
        after.GetProperty("updatedAt").GetString().ShouldBe(before.GetProperty("updatedAt").GetString());
    }

    [Test]
    public async Task Unverified_OnBothReads_BeforeAfterAChangeOfTheFamilyName_AndAfterAWithdrawal()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await ShouldBeUnverified(token, customer, "Name", "DateOfBirth");
        var passport = await AddDocumentAsync(token, customer, party);
        var first = await AddVerificationAsync(token, customer, party, InPerson(passport));
        await ShouldBeUnverified(token, customer);

        var married = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(married)["familyName"] = "Lee-Tane";
        await DueDiligenceHttp.SaveAsync(token, customer, married);

        await ShouldBeUnverified(token, customer, "Name");
        var kept = Verifications(await GetEvidenceAsync(token, customer)).Single();
        kept.GetProperty("matchesParticulars").GetBoolean().ShouldBeFalse();
        kept.GetProperty("verified").GetProperty("familyName").GetString().ShouldBe(DueDiligenceHttp.FamilyName);

        var newPassport = await AddDocumentAsync(token, customer, party, Passport("LM777888"));
        var name = InPerson(newPassport);
        name["verifies"] = new[] { "Name" };
        await AddVerificationAsync(token, customer, party, name);
        await ShouldBeUnverified(token, customer);
        Verifications(await GetEvidenceAsync(token, customer)).Length.ShouldBe(2);

        (await WithdrawAsync(world.TenantAdmin.AccessToken, customer, first)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShouldBeUnverified(token, customer, "DateOfBirth");
    }

    [Test]
    public async Task AWithdrawal_KeepsWhoWhenAndWhy_AndASecondIsRefused()
    {
        var (world, party) = await RecordedWorldAsync();
        var verification = await AddVerificationAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, party, ElectronicCheck());

        (await WithdrawAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, verification))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var withdrawn = Verifications(await GetEvidenceAsync(world.AdviserToken.AccessToken, world.Customer.PublicId))
            .Single().GetProperty("withdrawn");
        withdrawn.GetProperty("by").GetProperty("id").GetGuid().ShouldNotBe(world.Adviser.PublicId);
        withdrawn.GetProperty("at").GetString()!.ShouldEndWith("Z");
        withdrawn.GetProperty("reason").GetString().ShouldBe("The passport was recorded for the wrong Customer.");
        (await ErrorKeysAsync(await WithdrawAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, verification)))
            .ShouldBe(["Verification"]);
    }

    [Test]
    public async Task AWithdrawalWithoutAReason_Returns400AtReason()
    {
        var (world, party) = await RecordedWorldAsync();
        var verification = await AddVerificationAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, party, ElectronicCheck());

        (await ErrorKeysAsync(await WithdrawAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, verification, " ")))
            .ShouldBe(["Reason"]);
    }

    [Test]
    public async Task ADocumentOnWhichAVerificationRests_EvenWithdrawn_AndItsCopies_AreNotRemoved_ButACopyCanBeAdded()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var passport = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var copy = await AddCopyAsync(token, world.Customer.PublicId, passport);
        var verification = await AddVerificationAsync(token, world.Customer.PublicId, party, InPerson(passport));
        (await WithdrawAsync(token, world.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var document = await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, passport), token);
        var file = await Send(HttpMethod.Delete, FilePath(world.Customer.PublicId, passport, copy), token);

        document.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(document)).ShouldBe("document_in_evidence");
        file.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(file)).ShouldBe("document_in_evidence");
        await AddCopyAsync(token, world.Customer.PublicId, passport);
        var stored = await StoredDocumentAsync(passport);
        stored.IsRemoved.ShouldBeFalse();
        stored.Files.Count(row => !row.IsRemoved).ShouldBe(2);
    }

    [Test]
    public async Task ACustodialAccount_StillOpens_ForACustomerWithNothingVerified()
    {
        var (world, _) = await RecordedWorldAsync();

        (await Custody.CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task SystemAdmin_AndCustomer_Return403_AndNoBearer_401()
    {
        var (world, party) = await RecordedWorldAsync();
        var verification = await AddVerificationAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party, ElectronicCheck());
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            var body = ElectronicCheck();
            body["rowVersion"] = DueDiligenceHttp.StaleRowVersion;
            (await PostVerificationAsync(token, world.Customer.PublicId, party, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await WithdrawAsync(token, world.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await WithdrawAsync(null!, world.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task AnotherAdvisersCustomer_Returns404()
    {
        var (world, _) = await RecordedWorldAsync();
        var otherParty = await RecordAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var otherVerification = await AddVerificationAsync(
            world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, otherParty, ElectronicCheck());
        var body = ElectronicCheck();
        body["rowVersion"] = DueDiligenceHttp.RowVersionOf(
            await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId));

        (await PostVerificationAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, otherParty, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await WithdrawAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, otherVerification))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await WithdrawAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, otherVerification))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CountAsync<IdentityVerification>()).ShouldBe(1);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsPartyAndVerification_Return404_AndNothingIsStored()
    {
        var (world, party) = await RecordedWorldAsync();
        var (south, southParty) = await RecordedWorldAsync("South Advisory", "south-advisory");
        var southVerification = await AddVerificationAsync(
            south.TenantAdmin.AccessToken, south.Customer.PublicId, southParty, ElectronicCheck());
        var token = world.TenantAdmin.AccessToken;
        var body = ElectronicCheck();
        body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId));

        (await PostVerificationAsync(token, south.Customer.PublicId, southParty, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PostVerificationAsync(token, world.Customer.PublicId, southParty, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await WithdrawAsync(token, south.Customer.PublicId, southVerification)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await WithdrawAsync(token, world.Customer.PublicId, southVerification)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await CountAsync<IdentityVerification>()).ShouldBe(1);
        Verifications(await GetEvidenceAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId)).Single()
            .GetProperty("withdrawn").ValueKind.ShouldBe(JsonValueKind.Null);
        _ = party;
    }

    /// <summary><c>unverified</c> of the first party, on the evidence read and on the staff read of KY1.</summary>
    private static async Task ShouldBeUnverified(string accessToken, Guid customerId, params string[] expected)
    {
        Unverified((await GetEvidenceAsync(accessToken, customerId)).GetProperty("parties")[0]).ShouldBe(expected);
        Unverified((await DueDiligenceHttp.GetAsync(accessToken, customerId)).GetProperty("parties")[0]).ShouldBe(expected);
    }
}
