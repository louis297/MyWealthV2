using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-evidence R1, R4, R7 to R14, R31: record an identity document, read it masked, remove it.</summary>
[Parallelizable]
public class IdentityDocumentTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        var customer = Guid.NewGuid();
        var document = Guid.NewGuid();

        (await Send(HttpMethod.Get, EvidencePath(customer), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Post, DocumentsPath(customer, Guid.NewGuid()), null, Passport()))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Delete, DocumentPath(customer, document), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task SystemAdmin_AndCustomer_Return403()
    {
        var (world, party) = await RecordedWorldAsync();
        var document = await AddDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await Send(HttpMethod.Get, EvidencePath(world.Customer.PublicId), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await PostDocumentAsync(token, world.Customer.PublicId, party, Passport())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, document), token))
                .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task DisabledTenant_Returns403()
    {
        var (world, party) = await RecordedWorldAsync();
        await TenantDisabler.DisableAsync(world.Tenant.Id);

        (await Send(HttpMethod.Get, EvidencePath(world.Customer.PublicId), world.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await PostDocumentAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party, Passport()))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task TheAssignedAdviser_RecordsAPassport_AndTheEvidenceRead_ReturnsItWithTheNumberMasked()
    {
        var (world, party) = await RecordedWorldAsync();

        var id = await AddDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);

        var evidence = await GetEvidenceAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var entry = evidence.GetProperty("parties").EnumerateArray().ShouldHaveSingleItem();
        entry.GetProperty("id").GetGuid().ShouldBe(party);
        entry.GetProperty("kind").GetString().ShouldBe("Person");
        entry.GetProperty("role").GetString().ShouldBe("Customer");
        var document = Documents(evidence).ShouldHaveSingleItem();
        document.GetProperty("id").GetGuid().ShouldBe(id);
        document.GetProperty("type").GetString().ShouldBe("Passport");
        document.GetProperty("description").ValueKind.ShouldBe(JsonValueKind.Null);
        document.GetProperty("issuingCountry").GetString().ShouldBe("NZ");
        document.GetProperty("issuingCountryName").GetString().ShouldBe("New Zealand");
        document.GetProperty("number").GetString().ShouldBe("****4321");
        document.GetProperty("issueDate").GetString().ShouldBe("2022-05-04");
        document.GetProperty("expiryDate").GetString().ShouldBe("2032-05-04");
        document.GetProperty("expired").GetBoolean().ShouldBeFalse();
        document.GetProperty("certification").ValueKind.ShouldBe(JsonValueKind.Null);
        document.GetProperty("inEvidence").GetBoolean().ShouldBeFalse();
        document.GetProperty("sameNumber").GetProperty("customers").GetArrayLength().ShouldBe(0);
        document.GetProperty("sameNumber").GetProperty("elsewhere").GetBoolean().ShouldBeFalse();
        document.GetProperty("copies").GetArrayLength().ShouldBe(0);
        document.GetProperty("recordedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        document.GetProperty("recordedBy").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        document.GetProperty("recordedAt").GetString()!.ShouldEndWith("Z");
        evidence.ToString().ShouldNotContain(Number);
        var upload = evidence.GetProperty("upload");
        upload.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        upload.GetProperty("maxFileBytes").GetInt32().ShouldBe(10_485_760);
        upload.GetProperty("contentTypes").EnumerateArray().Select(type => type.GetString())
            .ShouldBe(["image/jpeg", "image/png", "application/pdf"]);
    }

    [Test]
    public async Task TheTenantAdmin_RecordsACertifiedCopy_AndTheDocumentsAreOldestFirst()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;

        var first = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var second = await AddDocumentAsync(token, world.Customer.PublicId, party, CertifiedLicence());

        var documents = Documents(await GetEvidenceAsync(token, world.Customer.PublicId));
        documents.Select(document => document.GetProperty("id").GetGuid()).ShouldBe([first, second]);
        var certification = documents[1].GetProperty("certification");
        certification.GetProperty("certifierName").GetString().ShouldBe("Alex Referee");
        certification.GetProperty("capacity").GetString().ShouldBe("Justice of the peace");
        certification.GetProperty("certifiedOn").GetString().ShouldBe("2026-11-28");
        documents[1].GetProperty("number").GetString().ShouldBe("****3456");
    }

    [Test]
    public async Task ADocumentThatExpired_ReadsAsExpired_AndABirthCertificate_AsNeither()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var passport = Passport();
        passport["issueDate"] = "2010-01-01";
        passport["expiryDate"] = "2020-01-01";
        await AddDocumentAsync(token, world.Customer.PublicId, party, passport);
        await AddDocumentAsync(token, world.Customer.PublicId, party, new Dictionary<string, object?>
        {
            ["type"] = "BirthCertificate", ["issuingCountry"] = "nz"
        });

        var documents = Documents(await GetEvidenceAsync(token, world.Customer.PublicId));

        documents[0].GetProperty("expired").GetBoolean().ShouldBeTrue();
        documents[1].GetProperty("expired").ValueKind.ShouldBe(JsonValueKind.Null);
        documents[1].GetProperty("number").ValueKind.ShouldBe(JsonValueKind.Null);
        documents[1].GetProperty("issuingCountry").GetString().ShouldBe("NZ");
    }

    [Test]
    public async Task AnInvalidBody_Returns400_AtItsField_AndStoresNothing()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var noNumber = Passport();
        noNumber.Remove("number");
        var bank = Passport();
        bank["type"] = "BankDocument";
        var unknownField = Passport();
        unknownField["nameOnDocument"] = "Jordan Lee";

        (await ErrorKeysAsync(await PostDocumentAsync(token, world.Customer.PublicId, party, noNumber))).ShouldBe(["Number"]);
        (await ErrorKeysAsync(await PostDocumentAsync(token, world.Customer.PublicId, party, bank))).ShouldContain("Number");
        (await PostDocumentAsync(token, world.Customer.PublicId, party, unknownField)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        Documents(await GetEvidenceAsync(token, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheTwentyFirstDocument_Returns400_AtDocuments()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        for (var i = 0; i < 20; i++)
        {
            await AddDocumentAsync(token, world.Customer.PublicId, party, Passport($"LM{i:D6}"));
        }

        (await ErrorKeysAsync(await PostDocumentAsync(token, world.Customer.PublicId, party, Passport())))
            .ShouldBe(["Documents"]);
    }

    [Test]
    public async Task ARemovedDocument_DoesNotCountTowardsTheTwenty()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var first = await AddDocumentAsync(token, world.Customer.PublicId, party);
        for (var i = 1; i < 20; i++)
        {
            await AddDocumentAsync(token, world.Customer.PublicId, party, Passport($"LM{i:D6}"));
        }

        (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, first), token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await AddDocumentAsync(token, world.Customer.PublicId, party);
    }

    [Test]
    public async Task ACustomerWithNoRecord_ReadsNoParty_AndCanAddNothing()
    {
        var world = await NominatedWorld.CreateAsync();

        var evidence = await GetEvidenceAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        evidence.GetProperty("parties").GetArrayLength().ShouldBe(0);
        evidence.GetProperty("upload").GetProperty("enabled").GetBoolean().ShouldBeTrue();
        (await PostDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, Guid.NewGuid(), Passport()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AnIdThatIsNotACustomer_AndAnUnknownId_Return404()
    {
        var (world, _) = await RecordedWorldAsync();
        var otherParty = await RecordAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var otherDocument = await AddDocumentAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, otherParty);
        var token = world.AdviserToken.AccessToken;

        foreach (var id in new[] { world.OtherCustomer.PublicId, world.Adviser.PublicId, Guid.NewGuid() })
        {
            (await Send(HttpMethod.Get, EvidencePath(id), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await PostDocumentAsync(token, id, otherParty, Passport())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Delete, DocumentPath(id, otherDocument), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await StoredDocumentAsync(otherDocument)).IsRemoved.ShouldBeFalse();
    }

    [Test]
    public async Task APartyOrADocumentOfAnotherCustomer_UnderTheCustomerInThePath_Returns404()
    {
        var (world, _) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var otherParty = await RecordAsync(token, world.OtherCustomer.PublicId);
        var otherDocument = await AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty);

        (await PostDocumentAsync(token, world.Customer.PublicId, otherParty, Passport())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, otherDocument), token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        Documents(await GetEvidenceAsync(token, world.OtherCustomer.PublicId)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Removal_ClearsTheRow_AndTheReadNoLongerReturnsIt_AndASecondRemovalIs404()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var id = await AddDocumentAsync(token, world.Customer.PublicId, party, CertifiedLicence());

        (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, id), token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Documents(await GetEvidenceAsync(token, world.Customer.PublicId)).ShouldBeEmpty();
        var stored = await StoredDocumentAsync(id);
        stored.IsRemoved.ShouldBeTrue();
        stored.RemovedByUserId.ShouldBe(world.Adviser.Id);
        stored.Type.ShouldBe(Domain.Enums.IdentityDocumentType.DriverLicence);
        stored.Number.ShouldBeNull();
        stored.NumberNormalized.ShouldBeNull();
        stored.IssueDate.ShouldBeNull();
        stored.ExpiryDate.ShouldBeNull();
        stored.Certification.ShouldBeNull();
        (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, id), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsCustomerPartyAndDocument_Return404_AndNothingIsStored()
    {
        var (world, party) = await RecordedWorldAsync();
        var (south, southParty) = await RecordedWorldAsync("South Advisory", "south-advisory");
        var southDocument = await AddDocumentAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, southParty);
        var token = world.TenantAdmin.AccessToken;
        var before = await CountAsync<IdentityDocument>();

        (await Send(HttpMethod.Get, EvidencePath(south.Customer.PublicId), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PostDocumentAsync(token, south.Customer.PublicId, southParty, Passport())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PostDocumentAsync(token, world.Customer.PublicId, southParty, Passport())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, DocumentPath(south.Customer.PublicId, southDocument), token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, southDocument), token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await CountAsync<IdentityDocument>()).ShouldBe(before);
        (await StoredDocumentAsync(southDocument)).IsRemoved.ShouldBeFalse();
        Documents(await GetEvidenceAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).ShouldBeEmpty();
        _ = party;
    }
}
