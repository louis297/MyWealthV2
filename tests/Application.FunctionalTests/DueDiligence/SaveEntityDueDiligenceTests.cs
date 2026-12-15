using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EntityHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-entities R3, R4, R6, R8 to R20, R40, R41: a record of a company or a trust and its related
/// parties, written and read over HTTP.</summary>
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

    [Test]
    public async Task ATrustWithItsPeople_IsWritten_AndEachRelatedPartyIsReadBackWithAnId_InTheOrderOfTheBody()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;

        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(), Jamie(), TrusteeCompany()));

        var parties = (await GetAsync(token, world.Customer.PublicId)).GetProperty("parties").EnumerateArray().ToList();
        parties.Select(party => party.GetProperty("role").GetString()).ShouldBe(["Customer", "Related", "Related", "Related"]);
        parties.Select(party => party.GetProperty("id").GetGuid()).Distinct().Count().ShouldBe(4);
        var robin = parties[1];
        robin.GetProperty("kind").GetString().ShouldBe("Person");
        robin.GetProperty("person").GetProperty("familyName").GetString().ShouldBe("Harper");
        robin.GetProperty("positions").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Trustee", "Settlor"]);
        robin.GetProperty("beneficialOwner").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Control"]);
        robin.GetProperty("actsOnBehalf").GetBoolean().ShouldBeTrue();
        robin.GetProperty("authority").GetString().ShouldStartWith("Trustee under the deed.");
        robin.GetProperty("holdsLogin").GetBoolean().ShouldBeTrue();
        robin.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        parties[2].GetProperty("person").GetProperty("firstName").GetString().ShouldBe("Jamie");
        var company = parties[3];
        company.GetProperty("kind").GetString().ShouldBe("Entity");
        company.GetProperty("entity").GetProperty("legalName").GetString().ShouldBe("Example Trustees (2015) Limited");
        company.GetProperty("entity").TryGetProperty("beneficiaryClasses", out _).ShouldBeFalse();
        company.GetProperty("beneficialOwner").ValueKind.ShouldBe(JsonValueKind.Null);
        company.GetProperty("note").GetString().ShouldStartWith("Independent trustee");
        CustomerPartyOf(await GetAsync(token, world.Customer.PublicId)).TryGetProperty("positions", out _).ShouldBeFalse();
    }

    [Test]
    public async Task ASecondWrite_KeepsTheRelatedPartiesByTheirIds()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(), Jamie()));
        var ids = PartyIds(await GetAsync(token, world.Customer.PublicId));
        var jamie = Jamie(ids["Jamie Harper"]);
        ((Dictionary<string, object?>)jamie["person"]!)["dateOfBirth"] = "1973-01-20";

        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(ids["Robin Harper"]), jamie));

        var after = PartyIds(await GetAsync(token, world.Customer.PublicId));
        after.ShouldBe(ids, ignoreOrder: true);
        (await GetAsync(token, world.Customer.PublicId)).GetProperty("parties")[2].GetProperty("person")
            .GetProperty("dateOfBirth").GetString().ShouldBe("1973-01-20");
    }

    [Test]
    public async Task APartyLeftOut_IsGone_AndOneWithADocument_IsKeptAsAFormerParty()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(), Jamie(), TrusteeCompany()));
        var ids = PartyIds(await GetAsync(token, world.Customer.PublicId));
        await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids["Jamie Harper"]);

        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(ids["Robin Harper"])));

        PartyIds(await GetAsync(token, world.Customer.PublicId)).Keys.ShouldBe([TrustName, "Robin Harper"], ignoreOrder: true);
        var stored = await DecisionHttp.StoredRecordAsync(world.Customer.PublicId);
        stored!.Parties.Select(party => party.PublicId).ShouldBe(
            [ids[TrustName], ids["Robin Harper"], ids["Jamie Harper"]], ignoreOrder: true);

        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(ids["Robin Harper"]), Jamie(ids["Jamie Harper"])));

        PartyIds(await GetAsync(token, world.Customer.PublicId))["Jamie Harper"].ShouldBe(ids["Jamie Harper"]);
    }

    [Test]
    public async Task AnIndividual_MayNameTheDaughterWhoActsForThem()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        ((List<object?>)body["parties"]!).Add(new Dictionary<string, object?>
        {
            ["role"] = "Related",
            ["person"] = new Dictionary<string, object?> { ["firstName"] = "Sam", ["familyName"] = "Lee" },
            ["actsOnBehalf"] = true,
            ["authority"] = "Enduring power of attorney of 3 March 2028, in effect."
        });

        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        var item = await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        item.GetProperty("holderKind").GetString().ShouldBe("Individual");
        var related = item.GetProperty("parties")[1];
        related.GetProperty("actsOnBehalf").GetBoolean().ShouldBeTrue();
        related.GetProperty("positions").GetArrayLength().ShouldBe(0);
        related.GetProperty("holdsLogin").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AnIdOfTheCustomerParty_OrOfAnotherKind_OnARelatedEntry_Is400_AtParties()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin()));
        var ids = PartyIds(await GetAsync(token, world.Customer.PublicId));

        foreach (var related in new[] { Robin(ids[TrustName]), TrusteeCompany(ids["Robin Harper"]) })
        {
            var body = TrustBody(related);
            body["rowVersion"] = RowVersionOf(await GetAsync(token, world.Customer.PublicId));

            var response = await PutAsync(token, world.Customer.PublicId, body);

            (await DecisionHttp.ErrorsAtAsync(response, "Parties")).ShouldHaveSingleItem();
        }
    }

    [Test]
    public async Task EachRefusalOfARelatedParty_Is400_AtItsField()
    {
        var world = await NominatedWorld.CreateAsync();
        var cases = new (string Field, Action<Dictionary<string, object?>> Change)[]
        {
            ("Positions", robin => robin["positions"] = new List<object?> { "Director" }),
            ("BeneficialOwner", robin => robin["beneficialOwner"] = new List<object?> { "Influence" }),
            ("Authority", robin => robin["authority"] = new string('a', 501)),
            ("HoldsLogin", robin => robin["actsOnBehalf"] = false),
            ("Note", robin => robin["note"] = new string('n', 1001)),
            ("Parties", robin =>
            {
                robin["positions"] = null;
                robin["beneficialOwner"] = null;
                robin["actsOnBehalf"] = false;
                robin["authority"] = null;
                robin["holdsLogin"] = false;
            })
        };

        foreach (var (field, change) in cases)
        {
            var robin = Robin();
            change(robin);
            if (field == "HoldsLogin")
            {
                robin["authority"] = null;
            }

            var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, TrustBody(robin));

            (await DecisionHttp.ErrorsAtAsync(response, field)).ShouldHaveSingleItem(field);
        }

        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task AnotherAdvisersCustomer_Returns404()
    {
        var world = await NominatedWorld.CreateAsync();

        (await PutAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, TrustBody(Robin()))).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TwoTenants_APartyIdOfTheOtherTenantsRecord_Is400_AndNothingIsStored_AndThatCustomerIs404()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        await SaveAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, TrustBody(Robin()));
        var southRobin = PartyIds(await GetAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId))["Robin Harper"];
        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, TrustBody());
        var body = TrustBody(Robin(southRobin));
        body["rowVersion"] = RowVersionOf(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        (await DecisionHttp.ErrorsAtAsync(response, "Parties")).ShouldHaveSingleItem();
        (await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).GetProperty("parties").GetArrayLength()
            .ShouldBe(1);
        (await PutAsync(world.TenantAdmin.AccessToken, south.Customer.PublicId, TrustBody(Robin(southRobin)))).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TheRead_SaysWhoIsUnderDueDiligence_AndWhatEachRelatedPartyLacks()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;

        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(), Jamie(), TrusteeCompany()));

        var item = await GetAsync(token, world.Customer.PublicId);
        Missing(item).ShouldContain("RelatedParty");
        Missing(item).ShouldNotContain("LoginHolder");
        var parties = item.GetProperty("parties").EnumerateArray().ToList();
        parties.Select(party => party.GetProperty("underDueDiligence").GetBoolean()).ShouldBe([true, true, true, false]);
        parties[0].TryGetProperty("missing", out _).ShouldBeFalse();
        Missing(parties[1]).ShouldBeEmpty();
        Missing(parties[2]).ShouldBe(["DateOfBirth", "Address"]);
        Missing(parties[3]).ShouldBeEmpty();
    }

    [Test]
    public async Task ACompanyWithoutItsPeople_LacksABeneficialOwnerAndALoginHolder()
    {
        var world = await NominatedWorld.CreateAsync();

        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, CompanyBody());

        Missing(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).ShouldBe(["BeneficialOwner", "LoginHolder"]);
    }
}
