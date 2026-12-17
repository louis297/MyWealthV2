using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EntityHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-entities R28 to R30, R43: entity documents, a verification of an entity, of a structure and of
/// an authority, what a level asks of each party, and the evidence read with the former parties.</summary>
[Parallelizable]
public class EntityEvidenceTests : TestBase
{
    [Test]
    public async Task AnEntityDocument_IsRecordedOnTheTrustAndOnARelatedPerson_InTheGroupEntity()
    {
        var (world, ids) = await TrustWorldAsync();
        var token = world.AdviserToken.AccessToken;

        await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids[TrustName], TrustDeed());
        await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids["Robin Harper"], Document("AuthorityDocument"));

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);
        var trust = PartyOf(evidence, ids[TrustName]);
        var deed = trust.GetProperty("documents").EnumerateArray().ShouldHaveSingleItem();
        deed.GetProperty("type").GetString().ShouldBe("TrustDeed");
        deed.GetProperty("group").GetString().ShouldBe("Entity");
        deed.GetProperty("number").ValueKind.ShouldBe(JsonValueKind.Null);
        PartyOf(evidence, ids["Robin Harper"]).GetProperty("documents")[0].GetProperty("group").GetString().ShouldBe("Entity");
    }

    [Test]
    public async Task AnEntityDocumentWithANumber_OrWithoutADescription_Is400()
    {
        var (world, ids) = await TrustWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var numbered = TrustDeed();
        numbered["number"] = "123";
        var undescribed = TrustDeed();
        undescribed["description"] = null;

        (await EvidenceHttp.ErrorKeysAsync(
                await EvidenceHttp.PostDocumentAsync(token, world.Customer.PublicId, ids[TrustName], numbered)))
            .ShouldBe(["Number"]);
        (await EvidenceHttp.ErrorKeysAsync(
                await EvidenceHttp.PostDocumentAsync(token, world.Customer.PublicId, ids[TrustName], undescribed)))
            .ShouldBe(["Description"]);
    }

    [Test]
    public async Task TheNameAndTheStructureOfTheTrust_AndRobinsAuthority_AreVerified_AndTheVerificationsKeepWhatTheySaw()
    {
        var (world, ids) = await TrustWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var deed = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids[TrustName], TrustDeed());
        var robinsDeed = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids["Robin Harper"], Document("TrustDeed"));

        await EvidenceHttp.AddVerificationAsync(
            token, world.Customer.PublicId, ids[TrustName], EnhancedHttp.Verification(["Name", "Structure"], deed));
        await EvidenceHttp.AddVerificationAsync(
            token, world.Customer.PublicId, ids["Robin Harper"], EnhancedHttp.Verification(["Authority"], robinsDeed));

        var item = await GetAsync(token, world.Customer.PublicId);
        EvidenceHttp.Unverified(CustomerPartyOf(item)).ShouldBeEmpty();
        EvidenceHttp.Unverified(item.GetProperty("parties")[1]).ShouldBe(["Name", "DateOfBirth"]);
        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);
        var trustVerified = PartyOf(evidence, ids[TrustName]).GetProperty("verifications")[0].GetProperty("verified");
        trustVerified.GetProperty("legalName").GetString().ShouldBe(TrustName);
        trustVerified.GetProperty("registrationNumber").ValueKind.ShouldBe(JsonValueKind.Null);
        trustVerified.GetProperty("legalForm").GetString().ShouldBe("Discretionary family trust");
        trustVerified.GetProperty("country").GetString().ShouldBe("NZ");
        trustVerified.GetProperty("countryName").GetString().ShouldBe("New Zealand");
        trustVerified.GetProperty("formedOn").GetString().ShouldBe("2015-06-02");
        trustVerified.GetProperty("structure").GetString().ShouldBe(TrustStructure);
        trustVerified.GetProperty("familyName").ValueKind.ShouldBe(JsonValueKind.Null);
        trustVerified.GetProperty("authority").ValueKind.ShouldBe(JsonValueKind.Null);
        var robinVerified = PartyOf(evidence, ids["Robin Harper"]).GetProperty("verifications")[0].GetProperty("verified");
        robinVerified.GetProperty("authority").GetString().ShouldStartWith("Trustee under the deed.");
        robinVerified.GetProperty("structure").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AChangeOfTheStructure_EndsTheCoverOfItsVerification()
    {
        var (world, ids) = await TrustWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var deed = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids[TrustName], TrustDeed());
        await EvidenceHttp.AddVerificationAsync(
            token, world.Customer.PublicId, ids[TrustName], EnhancedHttp.Verification(["Name", "Structure"], deed));
        var body = TrustBody(Robin(ids["Robin Harper"]));
        CustomerEntryOf(body)["id"] = ids[TrustName];
        EntityOf(body)["structure"] = TrustStructure + " Kai Harper was appointed.";

        await SaveAsync(token, world.Customer.PublicId, body);

        EvidenceHttp.Unverified(CustomerPartyOf(await GetAsync(token, world.Customer.PublicId))).ShouldBe(["Structure"]);
    }

    [Test]
    public async Task WhatIsNotFilled_OrDoesNotFitTheParty_Is400_AtVerifies_AndAStructureNeedsANote()
    {
        var (world, ids) = await TrustWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var deed = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, ids[TrustName], TrustDeed());
        var withoutNote = EnhancedHttp.Verification(["Structure"], deed);
        withoutNote["note"] = null;

        foreach (var (party, verifies) in new[]
                 {
                     (ids[TrustName], "DateOfBirth"), (ids["Robin Harper"], "Structure"), (ids["Example Trustees (2015) Limited"], "Authority")
                 })
        {
            var response = await EvidenceHttp.PostVerificationAsync(
                token, world.Customer.PublicId, party, EnhancedHttp.Verification([verifies]));

            (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe(["Verifies"]);
        }

        (await EvidenceHttp.ErrorKeysAsync(
                await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, ids[TrustName], withoutNote)))
            .ShouldBe(["Note"]);
    }

    [Test]
    public async Task AFormerParty_IsListedWithItsDocuments_AndNoVerificationIsRecordedOnIt()
    {
        var (world, ids) = await TrustWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var deed = await EvidenceHttp.AddDocumentAsync(
            token, world.Customer.PublicId, ids["Example Trustees (2015) Limited"], Document("RegisterExtract"));
        var body = TrustBody(Robin(ids["Robin Harper"]));
        CustomerEntryOf(body)["id"] = ids[TrustName];
        await SaveAsync(token, world.Customer.PublicId, body);

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);

        var former = PartyOf(evidence, ids["Example Trustees (2015) Limited"]);
        former.GetProperty("former").GetBoolean().ShouldBeTrue();
        former.TryGetProperty("underDueDiligence", out _).ShouldBeFalse();
        EvidenceHttp.Unverified(former).ShouldBeEmpty();
        former.GetProperty("documents").GetArrayLength().ShouldBe(1);
        var robin = PartyOf(evidence, ids["Robin Harper"]);
        robin.GetProperty("former").GetBoolean().ShouldBeFalse();
        robin.GetProperty("underDueDiligence").GetBoolean().ShouldBeTrue();
        var response = await EvidenceHttp.PostVerificationAsync(
            token, world.Customer.PublicId, ids["Example Trustees (2015) Limited"], EnhancedHttp.Verification(["Name"], deed));
        (await DecisionHttp.ErrorsAtAsync(response, "Party")).ShouldBe(["The party is not in the current submission."]);
    }

    [Test]
    public async Task AFormerPartyOfAnApprovedSubmission_ReadsWithTheNameItHadThere()
    {
        var (world, ids) = await ApprovedTrustAsync();
        var token = world.AdviserToken.AccessToken;
        await DecisionHttp.StartAsync(token, world.Customer.PublicId);
        var body = TrustBody(Robin(ids["Robin Harper"]), TrusteeCompany(ids["Example Trustees (2015) Limited"]));
        CustomerEntryOf(body)["id"] = ids[TrustName];
        await SaveAsync(token, world.Customer.PublicId, body);

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);

        var jamie = PartyOf(evidence, ids["Jamie Harper"]);
        jamie.GetProperty("former").GetBoolean().ShouldBeTrue();
        jamie.TryGetProperty("name", out var name).ShouldBeTrue();
        name.GetString().ShouldBe("Jamie Harper");
        var trustee = PartyOf(evidence, ids["Example Trustees (2015) Limited"]);
        trustee.GetProperty("former").GetBoolean().ShouldBeFalse();
        trustee.TryGetProperty("name", out _).ShouldBeFalse();
        PartyOf(evidence, ids[TrustName]).TryGetProperty("name", out _).ShouldBeFalse();
    }

    [Test]
    public async Task APartyAddedAndTakenOutInOnePreparation_ReadsWithNoName()
    {
        var (world, ids) = await TrustWorldAsync();
        var token = world.AdviserToken.AccessToken;
        await EvidenceHttp.AddDocumentAsync(
            token, world.Customer.PublicId, ids["Example Trustees (2015) Limited"], Document("RegisterExtract"));
        var body = TrustBody(Robin(ids["Robin Harper"]));
        CustomerEntryOf(body)["id"] = ids[TrustName];
        await SaveAsync(token, world.Customer.PublicId, body);

        var evidence = await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId);

        var former = PartyOf(evidence, ids["Example Trustees (2015) Limited"]);
        former.GetProperty("former").GetBoolean().ShouldBeTrue();
        former.TryGetProperty("name", out _).ShouldBeFalse();
        PartyOf(evidence, ids["Robin Harper"]).TryGetProperty("name", out _).ShouldBeFalse();
    }

    [Test]
    public async Task TheEvidenceOfAnotherTenantsCustomer_Is404()
    {
        var (world, _) = await TrustWorldAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        (await DueDiligenceHttp.Send(HttpMethod.Get, EvidenceHttp.EvidencePath(world.Customer.PublicId),
            south.TenantAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task APartyOfAnotherCustomer_Is404()
    {
        var (world, ids) = await TrustWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.OtherCustomer.PublicId);

        (await EvidenceHttp.PostDocumentAsync(token, world.OtherCustomer.PublicId, ids["Robin Harper"], TrustDeed())).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<(NominatedWorld World, Dictionary<string, Guid> Ids)> TrustWorldAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, TrustBody(Robin(), TrusteeCompany()));
        return (world, PartyIds(await GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)));
    }

    private static Dictionary<string, object?> TrustDeed() => Document("TrustDeed");

    private static Dictionary<string, object?> Document(string type) => new()
    {
        ["type"] = type,
        ["description"] = $"A {type} of the Harper Family Trust, 2 June 2015",
        ["issuingCountry"] = null,
        ["issueDate"] = "2015-06-02"
    };

    private static JsonElement PartyOf(JsonElement evidence, Guid id) =>
        evidence.GetProperty("parties").EnumerateArray().Single(party => party.GetProperty("id").GetGuid() == id);
}
