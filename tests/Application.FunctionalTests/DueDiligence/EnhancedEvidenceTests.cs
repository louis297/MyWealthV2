using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-enhanced R20 to R26, R36: supporting documents, and the verification of an address and of a
/// source.</summary>
[Parallelizable]
public class EnhancedEvidenceTests : TestBase
{
    private static readonly string[] SupportingTypes =
    [
        "InvestmentStatement", "IncomeDocument", "FinancialAccounts", "SaleAgreement", "EstateDocument",
        "ProfessionalLetter", "UtilityDocument"
    ];

    [Test]
    public async Task EachSupportingDocument_IsRecorded_TakesACopy_AndIsReadInTheGroupSupporting()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var passport = await AddDocumentAsync(token, customer, party);

        var ids = new Dictionary<string, Guid>();
        foreach (var type in SupportingTypes)
        {
            ids[type] = await AddDocumentAsync(token, customer, party, EnhancedHttp.Supporting(type));
        }

        await AddCopyAsync(token, customer, ids["SaleAgreement"]);

        var documents = Documents(await GetEvidenceAsync(token, customer)).ToDictionary(document => document.GetProperty("id").GetGuid());
        documents[passport].GetProperty("group").GetString().ShouldBe("Identity");
        foreach (var (type, id) in ids)
        {
            var document = documents[id];
            document.GetProperty("type").GetString().ShouldBe(type);
            document.GetProperty("group").GetString().ShouldBe("Supporting");
            document.GetProperty("number").ValueKind.ShouldBe(JsonValueKind.Null);
            document.GetProperty("issuingCountry").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        documents[ids["SaleAgreement"]].GetProperty("copies").GetArrayLength().ShouldBe(1);
        var single = await ReadAsync(await Send(HttpMethod.Get, DocumentPath(customer, ids["SaleAgreement"]), world.TenantAdmin.AccessToken));
        single.GetProperty("group").GetString().ShouldBe("Supporting");
    }

    [Test]
    public async Task ASupportingDocumentWithANumber_OrWithoutADescription_Returns400_AndStoresNothing()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var withNumber = EnhancedHttp.Supporting("IncomeDocument");
        withNumber["number"] = "ACC-123456";
        var withoutDescription = EnhancedHttp.Supporting("UtilityDocument");
        withoutDescription["description"] = null;

        (await ErrorKeysAsync(await PostDocumentAsync(token, world.Customer.PublicId, party, withNumber))).ShouldBe(["Number"]);
        (await ErrorKeysAsync(await PostDocumentAsync(token, world.Customer.PublicId, party, withoutDescription)))
            .ShouldBe(["Description"]);

        Documents(await GetEvidenceAsync(token, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ASupportingDocument_OfTheOtherTenantsCustomer_Returns404()
    {
        var (world, _) = await RecordedWorldAsync();
        var (south, southParty) = await RecordedWorldAsync("South Advisory", "south-advisory");

        (await PostDocumentAsync(world.TenantAdmin.AccessToken, south.Customer.PublicId, southParty, EnhancedHttp.Supporting("SaleAgreement")))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        Documents(await GetEvidenceAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AVerificationOfTheAddress_KeepsTheAddress_AndMatchesUntilALineChanges()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var bill = await AddDocumentAsync(token, customer, party, EnhancedHttp.Supporting("UtilityDocument"));

        var id = await AddVerificationAsync(token, customer, party, EnhancedHttp.AddressVerification(bill));

        var verification = VerificationOf(await GetEvidenceAsync(token, customer), id);
        EnhancedHttp.Names(verification.GetProperty("verifies")).ShouldBe(["Address"]);
        var verified = verification.GetProperty("verified");
        var address = verified.GetProperty("address");
        EnhancedHttp.Names(address.GetProperty("lines")).ShouldBe([DueDiligenceHttp.AddressLine, "Kelburn", "Wellington 6012"]);
        address.GetProperty("country").GetString().ShouldBe("NZ");
        address.GetProperty("countryName").GetString().ShouldBe("New Zealand");
        verified.GetProperty("familyName").ValueKind.ShouldBe(JsonValueKind.Null);
        verified.GetProperty("sourceOfWealth").ValueKind.ShouldBe(JsonValueKind.Null);
        verified.GetProperty("sourceOfFunds").ValueKind.ShouldBe(JsonValueKind.Null);
        verification.GetProperty("matchesParticulars").GetBoolean().ShouldBeTrue();

        var moved = DueDiligenceHttp.Body();
        DueDiligenceHttp.AddressOf(moved)["lines"] = new List<object?> { "14 Kowhai Example Street", "Kelburn", "Wellington 6012" };
        await DueDiligenceHttp.SaveAsync(token, customer, moved);

        VerificationOf(await GetEvidenceAsync(token, customer), id).GetProperty("matchesParticulars").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AVerificationOfBothSources_KeepsTheTextsAndTheNote_AndMatchesUntilOneCharacterChanges()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await DueDiligenceHttp.SaveAsync(token, customer, EnhancedHttp.Body());
        var agreement = await AddDocumentAsync(token, customer, party, EnhancedHttp.Supporting("SaleAgreement"));
        var statement = await AddDocumentAsync(token, customer, party, new Dictionary<string, object?>
        {
            ["type"] = "BankDocument", ["description"] = "Statement of April 2026", ["issuingCountry"] = "AU"
        });

        var id = await AddVerificationAsync(token, customer, party, EnhancedHttp.SourcesVerification(agreement, statement));

        var verification = VerificationOf(await GetEvidenceAsync(world.TenantAdmin.AccessToken, customer), id);
        EnhancedHttp.Names(verification.GetProperty("verifies")).ShouldBe(["SourceOfWealth", "SourceOfFunds"]);
        verification.GetProperty("verified").GetProperty("sourceOfWealth").GetString().ShouldBe(EnhancedHttp.SourceOfWealth);
        verification.GetProperty("verified").GetProperty("sourceOfFunds").GetString().ShouldBe(DueDiligenceHttp.SourceOfFunds);
        verification.GetProperty("verified").GetProperty("address").ValueKind.ShouldBe(JsonValueKind.Null);
        verification.GetProperty("note").GetString().ShouldBe(EnhancedHttp.SourcesNote);
        verification.GetProperty("documents").GetArrayLength().ShouldBe(2);
        verification.GetProperty("matchesParticulars").GetBoolean().ShouldBeTrue();

        var comma = EnhancedHttp.Body();
        DueDiligenceHttp.RelationshipOf(comma)["sourceOfWealth"] = EnhancedHttp.SourceOfWealth + ",";
        await DueDiligenceHttp.SaveAsync(token, customer, comma);

        VerificationOf(await GetEvidenceAsync(token, customer), id).GetProperty("matchesParticulars").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ASourceWithoutANote_Returns400AtNote_AndASourceTheRecordDoesNotHold_Returns400AtVerifies()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var agreement = await AddDocumentAsync(token, customer, party, EnhancedHttp.Supporting("SaleAgreement"));
        var noNote = EnhancedHttp.Verification(["SourceOfFunds"], agreement);
        noNote["method"] = "InPerson";
        noNote["note"] = null;

        (await ErrorKeysAsync(await PostVerificationAsync(token, customer, party, noNote))).ShouldBe(["Note"]);
        (await ErrorKeysAsync(await PostVerificationAsync(token, customer, party, EnhancedHttp.Verification(["SourceOfWealth"], agreement))))
            .ShouldBe(["Verifies"]);

        Verifications(await GetEvidenceAsync(token, customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task AVerificationOfTheAddress_IsRefusedWhileTheRecordIsSubmitted()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var bill = await AddDocumentAsync(token, world.Customer.PublicId, party, EnhancedHttp.Supporting("UtilityDocument"));
        await DecisionHttp.SubmitAsync(token, world.Customer.PublicId);

        (await ErrorKeysAsync(await PostVerificationAsync(token, world.Customer.PublicId, party, EnhancedHttp.AddressVerification(bill))))
            .ShouldBe(["Status"]);
    }

    [Test]
    public async Task AVerificationOfTheAddress_OfTheOtherTenantsCustomer_Returns404()
    {
        var (world, _) = await RecordedWorldAsync();
        var (south, southParty) = await RecordedWorldAsync("South Advisory", "south-advisory");
        var bill = await AddDocumentAsync(south.AdviserToken.AccessToken, south.Customer.PublicId, southParty, EnhancedHttp.Supporting("UtilityDocument"));
        var body = EnhancedHttp.AddressVerification(bill);
        body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId));

        (await PostVerificationAsync(world.TenantAdmin.AccessToken, south.Customer.PublicId, southParty, body)).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);

        Verifications(await GetEvidenceAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId)).ShouldBeEmpty();
    }

    private static JsonElement VerificationOf(JsonElement evidence, Guid id) =>
        Verifications(evidence).Single(verification => verification.GetProperty("id").GetGuid() == id);

    [Test]
    public async Task TheAddress_IsUnverifiedAgain_AfterALineChanges_OrTheVerificationIsWithdrawn()
    {
        var enhanced = await EnhancedHttp.PreparedWorldAsync();
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;
        var (address, _) = await EnhancedHttp.VerifyAddressAndSourcesAsync(enhanced);
        (await EnhancedHttp.UnverifiedAsync(token, customer)).ShouldBeEmpty();

        var moved = EnhancedHttp.Body();
        DueDiligenceHttp.AddressOf(moved)["lines"] = new List<object?> { DueDiligenceHttp.AddressLine, "Kelburn", "Wellington 6013" };
        await DueDiligenceHttp.SaveAsync(token, customer, moved);
        (await EnhancedHttp.UnverifiedAsync(token, customer)).ShouldBe(["Address"]);

        await DueDiligenceHttp.SaveAsync(token, customer, EnhancedHttp.Body());
        (await EnhancedHttp.UnverifiedAsync(token, customer)).ShouldBeEmpty();
        (await WithdrawAsync(token, customer, address, "The bill was of another address.")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await EnhancedHttp.UnverifiedAsync(token, customer)).ShouldBe(["Address"]);
    }

    [Test]
    public async Task AVerificationOfTheAddress_AtTheStandardLevel_LeavesUnverifiedAsItWas()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var bill = await AddDocumentAsync(token, world.Customer.PublicId, party, EnhancedHttp.Supporting("UtilityDocument"));
        (await EnhancedHttp.UnverifiedAsync(token, world.Customer.PublicId)).ShouldBeEmpty();

        await AddVerificationAsync(token, world.Customer.PublicId, party, EnhancedHttp.AddressVerification(bill));

        (await EnhancedHttp.UnverifiedAsync(token, world.Customer.PublicId)).ShouldBeEmpty();
        (await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId)).GetProperty("ready").GetBoolean().ShouldBeTrue();
    }
}
