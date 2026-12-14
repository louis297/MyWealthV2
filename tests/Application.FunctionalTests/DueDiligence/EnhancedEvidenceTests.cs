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
}
