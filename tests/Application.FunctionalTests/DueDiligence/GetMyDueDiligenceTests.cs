using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-records R24, due-diligence-evidence R35: the Customer reads their own particulars, what is
/// missing and what is unverified, and the type and the time of each identity document.</summary>
[Parallelizable]
public class GetMyDueDiligenceTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        (await Send(HttpMethod.Get, MePath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ACustomerWithNoRecord_ReadsTheEmptyForm_WithoutTheStaffFields()
    {
        var world = await NominatedWorld.CreateAsync();

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        mine.GetProperty("holderKind").ValueKind.ShouldBe(JsonValueKind.Null);
        mine.GetProperty("parties").GetArrayLength().ShouldBe(0);
        Missing(mine).ShouldBe(AllMissing);
        mine.GetProperty("updatedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        ShouldHaveNoStaffFields(mine);
    }

    [Test]
    public async Task ACustomer_ReadsTheirOwnParticulars_AndWhatIsMissing_AndNothingTheFirmWroteAboutThem()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        PersonOf(body)["address"] = null;
        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body);
        var staff = await GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        mine.GetProperty("holderKind").GetString().ShouldBe("Individual");
        var party = mine.GetProperty("parties").EnumerateArray().ShouldHaveSingleItem();
        party.TryGetProperty("id", out _).ShouldBeFalse();
        party.GetProperty("kind").GetString().ShouldBe("Person");
        party.GetProperty("role").GetString().ShouldBe("Customer");
        var person = party.GetProperty("person");
        person.GetProperty("firstName").GetString().ShouldBe("Jordan");
        person.GetProperty("middleNames").GetString().ShouldBe("Mere");
        person.GetProperty("familyName").GetString().ShouldBe(FamilyName);
        person.GetProperty("dateOfBirth").GetString().ShouldBe(DateOfBirth);
        person.GetProperty("address").ValueKind.ShouldBe(JsonValueKind.Null);
        Missing(mine).ShouldBe(["Address"]);
        mine.GetProperty("updatedAt").GetDateTimeOffset().ShouldBe(staff.GetProperty("updatedAt").GetDateTimeOffset());
        ShouldHaveNoStaffFields(mine);
        var text = mine.GetRawText();
        foreach (var value in new[] { Purpose, SourceOfFunds, ExpectedActivity, "60000", "Ann" })
        {
            text.ShouldNotContain(value);
        }
    }

    [Test]
    public async Task TheAddress_CarriesTheCountryName()
    {
        var world = await NominatedWorld.CreateAsync();
        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var address = (await GetMineAsync(world.CustomerToken.AccessToken))
            .GetProperty("parties")[0].GetProperty("person").GetProperty("address");

        address.GetProperty("lines")[0].GetString().ShouldBe(AddressLine);
        address.GetProperty("country").GetString().ShouldBe("NZ");
        address.GetProperty("countryName").GetString().ShouldBe("New Zealand");
    }

    [Test]
    public async Task ATenantAdmin_AnAdviser_AndASystemAdmin_Get404()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, system.AccessToken })
        {
            (await Send(HttpMethod.Get, MePath, token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task ACustomer_CannotReachAnotherCustomersRecord_ByAnyRoute()
    {
        var world = await NominatedWorld.CreateAsync();
        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var other = world.OtherCustomerToken.AccessToken;

        var mine = await GetMineAsync(other);

        mine.GetProperty("parties").GetArrayLength().ShouldBe(0);
        Missing(mine).ShouldBe(AllMissing);
        (await Send(HttpMethod.Get, Path(world.Customer.PublicId), other)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await PutAsync(other, world.Customer.PublicId, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ACustomer_ReadsWhatIsUnverified_AndTheTypeAndTimeOfEachDocument_AndNothingElseOfTheEvidence()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var party = await EvidenceHttp.RecordAsync(token, world.Customer.PublicId);
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var copy = await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, passport);
        var licence = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, EvidenceHttp.CertifiedLicence());
        var removed = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, EvidenceHttp.Passport("ZZ998877"));
        (await Send(HttpMethod.Delete, EvidenceHttp.DocumentPath(world.Customer.PublicId, removed), token))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var name = EvidenceHttp.InPerson(passport);
        name["verifies"] = new[] { "Name" };
        name["note"] = "Seen at the Kelburn office.";
        var verification = await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, name);
        var staff = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId));

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        var entry = mine.GetProperty("parties").EnumerateArray().ShouldHaveSingleItem();
        entry.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["kind", "role", "person", "unverified", "documents"]);
        EvidenceHttp.Unverified(entry).ShouldBe(["DateOfBirth"]);
        var documents = entry.GetProperty("documents").EnumerateArray().ToArray();
        documents.Select(document => document.GetProperty("type").GetString()).ShouldBe(["Passport", "DriverLicence"]);
        documents.Select(document => document.GetProperty("recordedAt").GetDateTimeOffset())
            .ShouldBe(staff.Select(document => document.GetProperty("recordedAt").GetDateTimeOffset()));
        documents.ShouldAllBe(document => document.EnumerateObject().Select(property => property.Name)
            .SequenceEqual(new[] { "type", "recordedAt" }));
        var text = mine.GetRawText();
        foreach (var value in new[]
                 {
                     EvidenceHttp.Number, "4321", "DX123456", "3456", passport.ToString(), licence.ToString(), copy.ToString(),
                     verification.ToString(), "Alex Referee", "Kelburn office", "InPerson", world.Adviser.Name, "verifications"
                 })
        {
            text.ShouldNotContain(value);
        }
    }

    [Test]
    public async Task EveryRouteOfTheEvidence_Returns403ForACustomer_EvenTheirOwn()
    {
        var world = await NominatedWorld.CreateAsync();
        var staffToken = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var party = await EvidenceHttp.RecordAsync(staffToken, customer);
        var document = await EvidenceHttp.AddDocumentAsync(staffToken, customer, party);
        var file = await EvidenceHttp.AddCopyAsync(staffToken, customer, document);
        var verification = await EvidenceHttp.AddVerificationAsync(staffToken, customer, party, EvidenceHttp.ElectronicCheck());
        var token = world.CustomerToken.AccessToken;
        var withRowVersion = EvidenceHttp.ElectronicCheck();
        withRowVersion["rowVersion"] = StaleRowVersion;

        var responses = new[]
        {
            await Send(HttpMethod.Get, EvidenceHttp.EvidencePath(customer), token),
            await Send(HttpMethod.Post, EvidenceHttp.DocumentsPath(customer, party), token, EvidenceHttp.Passport()),
            await Send(HttpMethod.Get, EvidenceHttp.DocumentPath(customer, document), token),
            await Send(HttpMethod.Delete, EvidenceHttp.DocumentPath(customer, document), token),
            await Send(HttpMethod.Get, EvidenceHttp.ReadsPath(customer, document), token),
            await EvidenceHttp.UploadAsync(token, customer, document, EvidenceHttp.Jpeg),
            await Send(HttpMethod.Get, EvidenceHttp.ContentPath(customer, document, file), token),
            await Send(HttpMethod.Delete, EvidenceHttp.FilePath(customer, document, file), token),
            await Send(HttpMethod.Post, EvidenceHttp.VerificationsPath(customer, party), token, withRowVersion),
            await EvidenceHttp.WithdrawAsync(token, customer, verification)
        };

        responses.Select(response => response.StatusCode).ShouldAllBe(status => status == HttpStatusCode.Forbidden);
        (await EvidenceHttp.StoredDocumentAsync(document)).Files.ShouldHaveSingleItem().IsRemoved.ShouldBeFalse();
    }

    [Test]
    public async Task TheStatus_IsInProgress_UntilAnApproval_ThroughEveryStatusOfTheRecord()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var customer = world.CustomerToken.AccessToken;
        var noRecord = await GetMineAsync(world.OtherCustomerToken.AccessToken);
        noRecord.GetProperty("status").GetString().ShouldBe("InProgress");
        (await GetMineAsync(customer)).GetProperty("status").GetString().ShouldBe("InProgress");

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        (await GetMineAsync(customer)).GetProperty("status").GetString().ShouldBe("InProgress");

        await DecisionHttp.DeclineAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        (await GetMineAsync(customer)).GetProperty("status").GetString().ShouldBe("InProgress");

        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, note: "Seen in person.");
        (await GetMineAsync(customer)).GetProperty("status").GetString().ShouldBe("Approved");

        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var changing = await GetMineAsync(customer);
        changing.GetProperty("status").GetString().ShouldBe("Approved");
        ShouldHaveNoStaffFields(changing);
        var text = changing.GetRawText();
        foreach (var value in new[] { "Low", DecisionHttp.RatingReason, "Seen in person.", "Standard", "Tess", "Ann", "InPreparation" })
        {
            text.ShouldNotContain(value);
        }
    }

    [Test]
    public async Task EveryRouteOfTheDecision_Returns403ForACustomer_EvenTheirOwn()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var token = world.CustomerToken.AccessToken;
        var customer = world.Customer.PublicId;
        var body = new { rowVersion = StaleRowVersion };

        var responses = new[]
        {
            await Send(HttpMethod.Post, DecisionHttp.ActionPath(customer, "submit"), token, body),
            await Send(HttpMethod.Post, DecisionHttp.ActionPath(customer, "return"), token, body),
            await Send(HttpMethod.Post, DecisionHttp.ActionPath(customer, "approve"), token, body),
            await Send(HttpMethod.Post, DecisionHttp.ActionPath(customer, "decline"), token, body),
            await Send(HttpMethod.Post, DecisionHttp.ActionPath(customer, "discard"), token, body),
            await Send(HttpMethod.Post, DecisionHttp.SubmissionsPath(customer), token, body),
            await Send(HttpMethod.Get, DecisionHttp.SubmissionsPath(customer), token),
            await Send(HttpMethod.Get, $"{DecisionHttp.SubmissionsPath(customer)}/1", token),
            await Send(HttpMethod.Get, Path(customer), token)
        };

        responses.Select(response => response.StatusCode).ShouldAllBe(status => status == HttpStatusCode.Forbidden);
    }

    private static void ShouldHaveNoStaffFields(JsonElement mine)
    {
        foreach (var field in new[]
                 {
                     "relationship", "updatedBy", "rowVersion", "change", "since", "ready", "submission", "approved",
                     "restricted"
                 })
        {
            mine.TryGetProperty(field, out _).ShouldBeFalse(field);
        }
    }

    [Test]
    public async Task ARecordAtTheEnhancedLevel_ReadsAsBefore_WithNoLevelNoSourceAndNoSupportingDocument()
    {
        var enhanced = await EnhancedHttp.PreparedWorldAsync();
        var world = enhanced.World;
        var withoutWealth = EnhancedHttp.Body();
        RelationshipOf(withoutWealth)["sourceOfWealth"] = null;
        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, withoutWealth);
        var staff = await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        Missing(staff).ShouldBe(["SourceOfWealth"]);
        EvidenceHttp.Unverified(staff.GetProperty("parties")[0]).ShouldBe(["Address", "SourceOfWealth", "SourceOfFunds"]);

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        Missing(mine).ShouldBeEmpty();
        var party = mine.GetProperty("parties")[0];
        EvidenceHttp.Unverified(party).ShouldBeEmpty();
        party.GetProperty("documents").EnumerateArray().Select(document => document.GetProperty("type").GetString())
            .ShouldBe(["Passport", "BankDocument"]);
        mine.GetProperty("status").GetString().ShouldBe("InProgress");
        var json = mine.GetRawText();
        foreach (var field in new[]
                 {
                     "level", "enhanced", "indicators", "sourceOfWealth", "relationship", "AssessedRisk", "SaleAgreement",
                     "UtilityDocument", "group"
                 })
        {
            json.ShouldNotContain(field, Case.Insensitive);
        }
    }

    [Test]
    public async Task ACustomerApprovedAtTheEnhancedLevel_ReadsApproved_AndNothingMore()
    {
        var enhanced = await EnhancedHttp.SubmittedWorldAsync();
        var world = enhanced.World;
        await DecisionHttp.ShouldBeNoContent(
            await DecisionHttp.PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", EnhancedHttp.ApproveBody()));

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        mine.GetProperty("status").GetString().ShouldBe("Approved");
        Missing(mine).ShouldBeEmpty();
        EvidenceHttp.Unverified(mine.GetProperty("parties")[0]).ShouldBeEmpty();
        mine.GetProperty("parties")[0].GetProperty("documents").EnumerateArray()
            .Select(document => document.GetProperty("type").GetString()).ShouldBe(["Passport", "BankDocument"]);
        mine.GetRawText().ShouldNotContain("Enhanced", Case.Insensitive);
    }

    [Test]
    public async Task ACustomerWithAHitAndAMatch_ReadsNothingOfTheScreening_AndTheCustomerItemCarriesNone()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await ScreeningHttp.OwnSearchAsync(admin, customer, party,
            [ScreeningHttp.Entry("Sanctions", "Sample Listed Person", "Sample consolidated list", "Sample entry: designated."),
             ScreeningHttp.Entry(name: "Sample Exposed Person")]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(admin, customer))
            .Single(item => item.GetProperty("kind").GetString() == "Sanctions");
        await DecisionHttp.ShouldBeNoContent(await Send(HttpMethod.Post,
            ScreeningHttp.HitPath(customer, hit.GetProperty("id").GetGuid(), "match"), admin,
            new { note = "Sample note of the match.", rowVersion = hit.GetProperty("rowVersion").GetString() }));

        var mine = (await GetMineAsync(world.CustomerToken.AccessToken)).GetRawText();
        var item = (await EvidenceHttp.ReadAsync(await Send(HttpMethod.Get, $"/users/customers/{customer}", admin))).GetRawText();
        var list = (await EvidenceHttp.ReadAsync(await Send(HttpMethod.Get, "/users/customers", admin))).GetRawText();

        foreach (var text in new[] { mine, item, list })
        {
            foreach (var value in new[]
                     {
                         "screening", "screened", "hit", "Match", "Sanctions", "PoliticallyExposedPerson", "Sample Listed Person",
                         "Sample consolidated list", "Sample note of the match", "indicators"
                     })
            {
                text.ShouldNotContain(value, Case.Insensitive);
            }
        }
    }

    [Test]
    public async Task ACustomerWithACheckAResultAndALink_ReadsNothingOfThem_AndTheCustomerItemCarriesNone()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(customer, party, new MyWealthV2.Domain.DueDiligence.IdentityCheckFinding(
            "Sample passport register", IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, IdentityCheckOutcome.NotChecked,
            "Sample entry of a register."));
        await IdentityCheckHttp.AskAsync(admin, customer, party);
        await EvidenceHttp.AddVerificationAsync(admin, customer, party, new Dictionary<string, object?>
        {
            ["verifies"] = new[] { "Name", "DateOfBirth" },
            ["method"] = "Electronic",
            ["documents"] = Array.Empty<Guid>(),
            ["identityChecks"] = new[] { check },
            ["link"] = new Dictionary<string, object?> { ["mechanism"] = "FirstPayment", ["note"] = "Sample link note.", ["completedOn"] = null },
            ["verifiedOn"] = "2026-12-16"
        });

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);
        var item = (await EvidenceHttp.ReadAsync(await Send(HttpMethod.Get, $"/users/customers/{customer}", admin))).GetRawText();
        var list = (await EvidenceHttp.ReadAsync(await Send(HttpMethod.Get, "/users/customers", admin))).GetRawText();

        mine.GetProperty("parties")[0].GetProperty("unverified").GetArrayLength().ShouldBe(0);
        foreach (var text in new[] { mine.GetRawText(), item, list })
        {
            foreach (var value in new[]
                     {
                         "identityCheck", "linkOpen", "\"link\"", "FirstPayment", "Matched", "Sample passport register",
                         "Sample entry of a register", "Sample link note", IdentityCheckHttp.ConsentHow, "consent"
                     })
            {
                text.ShouldNotContain(value, Case.Insensitive);
            }
        }
    }

    [Test]
    public async Task TheCustomerOfATrust_ReadsTheTrust_TheLoginHoldersParticularsInFull_AndOfTheOthersTheNamesAndPositions()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var robin = EntityHttp.Robin();
        robin["note"] = "A note the Customer never reads.";
        var body = EntityHttp.TrustBody(robin, EntityHttp.Jamie(), EntityHttp.TrusteeCompany());
        body["enhanced"] = EntityHttp.TrustEnhanced("A statement the Customer never reads.");
        await SaveAsync(token, world.Customer.PublicId, body);
        var ids = EntityHttp.PartyIds(await GetAsync(token, world.Customer.PublicId));
        await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids[EntityHttp.TrustName], new Dictionary<string, object?>
        {
            ["type"] = "TrustDeed", ["description"] = "Deed of 2 June 2015", ["issuingCountry"] = null
        });
        await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids[EntityHttp.TrustName], EnhancedHttp.Supporting());

        var response = await Send(HttpMethod.Get, MePath, world.CustomerToken.AccessToken);
        var raw = await response.Content.ReadAsStringAsync();
        var item = await GetMineAsync(world.CustomerToken.AccessToken);

        item.GetProperty("holderKind").GetString().ShouldBe("Trust");
        Missing(item).ShouldBe(["RelatedParty"]);
        var parties = item.GetProperty("parties").EnumerateArray().ToList();
        parties.Count.ShouldBe(4);
        var trust = parties[0];
        trust.GetProperty("kind").GetString().ShouldBe("Entity");
        trust.GetProperty("entity").GetProperty("legalName").GetString().ShouldBe(EntityHttp.TrustName);
        trust.GetProperty("entity").GetProperty("beneficiaryClasses").GetString().ShouldBe(EntityHttp.Classes);
        trust.GetProperty("entity").TryGetProperty("structure", out _).ShouldBeFalse();
        trust.GetProperty("unverified").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Name", "Structure"]);
        trust.GetProperty("documents").EnumerateArray().Select(document => document.GetProperty("type").GetString())
            .ShouldBe(["TrustDeed"]);
        var login = parties[1];
        login.GetProperty("person").GetProperty("dateOfBirth").GetString().ShouldBe("1971-09-04");
        login.GetProperty("person").GetProperty("address").GetProperty("lines").GetArrayLength().ShouldBe(3);
        login.GetProperty("positions").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Trustee", "Settlor"]);
        login.GetProperty("holdsLogin").GetBoolean().ShouldBeTrue();
        login.GetProperty("actsOnBehalf").GetBoolean().ShouldBeTrue();
        login.GetProperty("beneficialOwner").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Control"]);
        login.GetProperty("unverified").EnumerateArray().Select(name => name.GetString())
            .ShouldBe(["Name", "DateOfBirth", "Authority"]);
        var jamie = parties[2].GetProperty("person");
        jamie.EnumerateObject().Select(property => property.Name).ShouldBe(["firstName", "middleNames", "familyName"]);
        parties[2].GetProperty("missing").EnumerateArray().Select(name => name.GetString()).ShouldBe(["DateOfBirth", "Address"]);
        parties[3].GetProperty("entity").EnumerateObject().Select(property => property.Name).ShouldBe(["legalName"]);
        foreach (var hidden in new[]
                 {
                     "\"note\"", "\"authority\"", "\"structure\"", "riskMitigated", "A note the Customer never reads",
                     "A statement the Customer never reads", "Trustee under the deed", "SaleAgreement", "\"id\"", "underDueDiligence"
                 })
        {
            raw.Contains(hidden, StringComparison.Ordinal).ShouldBeFalse(hidden);
        }
    }

    [Test]
    public async Task AnIndividualsItem_HasTheShapeItHadBefore()
    {
        var world = await NominatedWorld.CreateAsync();
        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var item = await GetMineAsync(world.CustomerToken.AccessToken);

        item.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["status", "holderKind", "parties", "missing", "updatedAt"]);
        var party = item.GetProperty("parties").EnumerateArray().ShouldHaveSingleItem();
        party.EnumerateObject().Select(property => property.Name).ShouldBe(["kind", "role", "person", "unverified", "documents"]);
        party.GetProperty("person").EnumerateObject().Select(property => property.Name)
            .ShouldBe(["firstName", "middleNames", "familyName", "dateOfBirth", "address"]);
    }
}
