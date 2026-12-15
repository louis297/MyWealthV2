using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EntityHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-entities R3, R4, R6, R8, R13, R14, R40, R41: a record of a company or a trust, written and read
/// over HTTP.</summary>
[Parallelizable]
public class SaveEntityDueDiligenceTests : TestBase
{
    private const string KindFixedMessage =
        "HolderKind cannot change once the record has a decision, or its customer party has evidence or a screening. A different holder is a different customer.";

    [Test]
    public async Task ATrust_IsWritten_AndTheReadReturnsItsCustomerPartyAsAnEntity()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;

        await SaveAsync(token, world.Customer.PublicId, TrustBody());

        var item = await GetAsync(token, world.Customer.PublicId);
        item.GetProperty("holderKind").GetString().ShouldBe("Trust");
        var party = item.GetProperty("parties").EnumerateArray().ShouldHaveSingleItem();
        party.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        party.GetProperty("kind").GetString().ShouldBe("Entity");
        party.GetProperty("role").GetString().ShouldBe("Customer");
        party.TryGetProperty("person", out _).ShouldBeFalse();
        var entity = party.GetProperty("entity");
        entity.GetProperty("legalName").GetString().ShouldBe(TrustName);
        entity.GetProperty("legalForm").GetString().ShouldBe("Discretionary family trust");
        entity.GetProperty("country").GetString().ShouldBe("NZ");
        entity.GetProperty("countryName").GetString().ShouldBe("New Zealand");
        entity.GetProperty("registrationNumber").ValueKind.ShouldBe(JsonValueKind.Null);
        entity.GetProperty("formedOn").GetString().ShouldBe("2015-06-02");
        entity.GetProperty("address").GetProperty("lines").EnumerateArray().Select(line => line.GetString())
            .ShouldBe(["18 Example Road", "Karori", "Wellington 6012"]);
        entity.GetProperty("address").GetProperty("countryName").GetString().ShouldBe("New Zealand");
        entity.GetProperty("structure").GetString().ShouldBe(TrustStructure);
        entity.GetProperty("beneficiaryClasses").GetString().ShouldBe(Classes);
        entity.GetProperty("charitableObjects").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("relationship").GetProperty("sourceOfWealth").GetString().ShouldNotBeNull();
    }

    [Test]
    public async Task ACompany_IsWritten_AndItsEntityHasNoClassesAndNoObjects()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;

        await SaveAsync(token, world.Customer.PublicId, CompanyBody());

        var item = await GetAsync(token, world.Customer.PublicId);
        item.GetProperty("holderKind").GetString().ShouldBe("Company");
        var entity = CustomerPartyOf(item).GetProperty("entity");
        entity.GetProperty("legalName").GetString().ShouldBe(CompanyName);
        entity.GetProperty("registrationNumber").GetString().ShouldBe("1234567");
        entity.TryGetProperty("beneficiaryClasses", out _).ShouldBeFalse();
        entity.TryGetProperty("charitableObjects", out _).ShouldBeFalse();
    }

    [Test]
    public async Task AnIndividualsRecord_StillReadsWithAPersonAndNoEntity()
    {
        var world = await NominatedWorld.CreateAsync();

        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var party = CustomerPartyOf(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
        party.GetProperty("person").GetProperty("familyName").GetString().ShouldBe(FamilyName);
        party.TryGetProperty("entity", out _).ShouldBeFalse();
    }

    [Test]
    public async Task TheKind_ChangesBeforeADecision_AndTheCustomerPartyKeepsItsId()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId);
        var id = CustomerPartyOf(await GetAsync(token, world.Customer.PublicId)).GetProperty("id").GetGuid();
        var trust = TrustBody();
        CustomerEntryOf(trust)["id"] = id;

        await SaveAsync(token, world.Customer.PublicId, trust);

        var party = CustomerPartyOf(await GetAsync(token, world.Customer.PublicId));
        party.GetProperty("id").GetGuid().ShouldBe(id);
        party.GetProperty("kind").GetString().ShouldBe("Entity");

        await SaveAsync(token, world.Customer.PublicId);

        party = CustomerPartyOf(await GetAsync(token, world.Customer.PublicId));
        party.GetProperty("id").GetGuid().ShouldBe(id);
        party.GetProperty("kind").GetString().ShouldBe("Person");
    }

    [Test]
    public async Task TheKind_IsFixed_OnceTheCustomerPartyHasADocument()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var trust = TrustBody();
        trust["rowVersion"] = RowVersionOf(await GetAsync(token, world.Customer.PublicId));

        var response = await PutAsync(token, world.Customer.PublicId, trust);

        (await DecisionHttp.ErrorsAtAsync(response, "HolderKind")).ShouldBe([KindFixedMessage]);
        (await GetAsync(token, world.Customer.PublicId)).GetProperty("holderKind").GetString().ShouldBe("Individual");
    }

    [Test]
    public async Task TheKind_IsFixed_AfterADecision()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        await DecisionHttp.StartAsync(token, world.Customer.PublicId);
        var company = CompanyBody();
        company["rowVersion"] = RowVersionOf(await GetAsync(token, world.Customer.PublicId));

        var response = await PutAsync(token, world.Customer.PublicId, company);

        (await DecisionHttp.ErrorsAtAsync(response, "HolderKind")).ShouldBe([KindFixedMessage]);
    }

    [Test]
    public async Task AKindOfHolderThatIsNoneOfTheThree_Is400_AtHolderKind()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = TrustBody();
        body["holderKind"] = "Partnership";

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        (await DecisionHttp.ErrorsAtAsync(response, "HolderKind")).ShouldBe(["HolderKind must be Individual, Company or Trust."]);
    }

    [Test]
    public async Task ACompanyWithAPerson_Is400_AtParties()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        body["holderKind"] = "Company";

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        (await DecisionHttp.ErrorsAtAsync(response, "Parties")).ShouldBe(
            ["Parties must hold the customer once, and each party as a person or an entity."]);
    }

    [Test]
    public async Task AWrongEntityParticular_Is400_AtItsField_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = CompanyBody();
        EntityOf(body)["formedOn"] = "1599-12-31";
        EntityOf(body)["beneficiaryClasses"] = "The staff.";

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        (await DecisionHttp.ErrorsAtAsync(response, "FormedOn")).ShouldHaveSingleItem();
        (await DecisionHttp.ErrorsAtAsync(response, "BeneficiaryClasses")).ShouldBe(
            ["BeneficiaryClasses is taken on the customer party of a trust."]);
        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task AnUnknownEntityField_Is400()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = CompanyBody();
        EntityOf(body)["taxNumber"] = "123-456-789";

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
