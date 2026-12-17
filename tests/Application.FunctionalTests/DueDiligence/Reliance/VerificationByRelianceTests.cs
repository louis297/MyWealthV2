using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance.RelianceFixture;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R13 to R16, R22, R32, R33: a verification by reliance, what it keeps, the reads that
/// return it, and a record that rests on it, submitted, decided and rated as any other.</summary>
[Parallelizable]
public class VerificationByRelianceTests : TestBase
{
    /// <summary>§1.1: the name and the date of birth, on the identity information that the other firm sent.</summary>
    public static Dictionary<string, object?> ByReliance(Guid arrangement, params string[] verifies) => new()
    {
        ["verifies"] = verifies.Length == 0 ? new[] { "Name", "DateOfBirth" } : verifies,
        ["method"] = "Reliance",
        ["relianceArrangement"] = arrangement,
        ["documents"] = Array.Empty<Guid>(),
        ["verifiedOn"] = "2026-12-01",
        ["sourceReference"] = "KW-004417"
    };

    private static JsonElement Party(JsonElement item) => item.GetProperty("parties")[0];

    [Test]
    public async Task AnAdviser_RecordsOne_ForAnAssignedCustomer_AndTheReadsReturnIt()
    {
        var (world, party) = await RecordedWorldAsync();
        var adviser = world.AdviserToken.AccessToken;
        var arrangement = await ArrangementAsync(world.TenantAdmin.AccessToken);

        var id = await AddVerificationAsync(adviser, world.Customer.PublicId, party, ByReliance(arrangement));

        var evidence = await GetEvidenceAsync(adviser, world.Customer.PublicId);
        Unverified(Party(evidence)).ShouldBeEmpty();
        Party(evidence).GetProperty("reliedOn").GetBoolean().ShouldBeTrue();
        var verification = Verifications(evidence).ShouldHaveSingleItem();
        verification.GetProperty("id").GetGuid().ShouldBe(id);
        verification.GetProperty("method").GetString().ShouldBe("Reliance");
        verification.GetProperty("sourceReference").GetString().ShouldBe("KW-004417");
        verification.GetProperty("documents").GetArrayLength().ShouldBe(0);
        verification.GetProperty("verifiedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        var reliance = verification.GetProperty("reliance").GetProperty("arrangement");
        reliance.GetProperty("id").GetGuid().ShouldBe(arrangement);
        reliance.GetProperty("firmName").GetString().ShouldBe(Kauri);
        reliance.GetProperty("basis").GetString().ShouldBe("ReportingEntity");
        reliance.GetProperty("ended").ValueKind.ShouldBe(JsonValueKind.Null);
        Party(await DueDiligenceHttp.GetAsync(adviser, world.Customer.PublicId)).GetProperty("reliedOn").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task AVerificationOfAnotherMethod_HasNoReliance_AndThePartyIsNotReliedOn()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var token = world.AdviserToken.AccessToken;

        var evidence = await GetEvidenceAsync(token, world.Customer.PublicId);

        Verifications(evidence).Single().GetProperty("reliance").ValueKind.ShouldBe(JsonValueKind.Null);
        Party(evidence).GetProperty("reliedOn").GetBoolean().ShouldBeFalse();
        Party(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId)).GetProperty("reliedOn").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ARecordThatRestsOnReliance_IsSubmitted_ApprovedAndRatedByAnotherPerson_AndACustodialAccountOpens()
    {
        var (world, party) = await RecordedWorldAsync();
        var adviser = world.AdviserToken.AccessToken;
        var arrangement = await ArrangementAsync(world.TenantAdmin.AccessToken);
        await AddVerificationAsync(adviser, world.Customer.PublicId, party, ByReliance(arrangement));

        (await DueDiligenceHttp.GetAsync(adviser, world.Customer.PublicId)).GetProperty("ready").GetBoolean().ShouldBeTrue();
        await DecisionHttp.SubmitAsync(adviser, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Low");

        var item = await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        item.GetProperty("status").GetString().ShouldBe("Approved");
        item.GetProperty("approved").GetProperty("decision").GetProperty("riskRating").GetProperty("name").GetString().ShouldBe("Low");
        await ClientMoneyHttp.EnsureActiveForCustomerAsync(world.Customer.PublicId, "NZD");
        var account = await AccountHttp.Send(HttpMethod.Post, "/accounts", adviser, new
        {
            customerId = world.Customer.PublicId, name = "Managed", type = "Brokerage", custodyMode = "Custodial", currency = "NZD"
        });
        account.StatusCode.ShouldBe(HttpStatusCode.Created, await account.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AnAddressAndTheSourcesThatRestOnReliance_MakeARecordAtTheEnhancedLevelReady()
    {
        var enhanced = await EnhancedHttp.PreparedWorldAsync();
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;
        var arrangement = await ArrangementAsync(enhanced.World.TenantAdmin.AccessToken);
        var sources = ByReliance(arrangement, "Address", "SourceOfWealth", "SourceOfFunds");
        sources["note"] = EnhancedHttp.SourcesNote;

        await AddVerificationAsync(token, customer, enhanced.Party, sources);

        (await EnhancedHttp.UnverifiedAsync(token, customer)).ShouldBeEmpty();
        (await DueDiligenceHttp.GetAsync(token, customer)).GetProperty("ready").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task AnArrangementOfAnotherTenant_AnOutwardOne_AndAnEndedOne_Answer400_AndNothingIsStored()
    {
        var (world, party) = await RecordedWorldAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var admin = world.TenantAdmin.AccessToken;
        var outward = await ArrangementAsync(admin, RelianceDirection.Outward);
        var ended = await ArrangementAsync(admin);
        await DueDiligenceHttp.Send(HttpMethod.Post, EndPath(ended), admin, new
        {
            endedOn = "2026-09-30", note = "Gone.", rowVersion = (await GetAsync(admin, ended)).GetProperty("rowVersion").GetString()
        });

        foreach (var arrangement in new[] { await ArrangementAsync(south.TenantAdmin.AccessToken), outward, ended, Guid.NewGuid() })
        {
            var response = await PostVerificationAsync(admin, world.Customer.PublicId, party, ByReliance(arrangement));
            (await ErrorKeysAsync(response)).ShouldBe(["RelianceArrangement"]);
        }

        (await CountAsync<IdentityVerification>()).ShouldBe(0);
    }

    [Test]
    public async Task TheMethodWithoutAnArrangement_AndAnotherMethodWithOne_Answer400AtTheArrangement()
    {
        var (world, party) = await RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var arrangement = await ArrangementAsync(admin);
        var none = ByReliance(arrangement);
        none.Remove("relianceArrangement");
        var other = ByReliance(arrangement);
        other["method"] = "Other";
        other["note"] = "An exception.";
        other.Remove("sourceReference");

        (await ErrorKeysAsync(await PostVerificationAsync(admin, world.Customer.PublicId, party, none))).ShouldBe(["RelianceArrangement"]);
        (await ErrorKeysAsync(await PostVerificationAsync(admin, world.Customer.PublicId, party, other))).ShouldBe(["RelianceArrangement"]);
    }

    [TestCase("source", "Kauri Wealth Limited", "Source")]
    [TestCase("link", "link", "Link")]
    public async Task ASourceOrALink_OnAVerificationByReliance_Answers400(string field, string value, string key)
    {
        var (world, party) = await RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var body = ByReliance(await ArrangementAsync(admin));
        body[field] = field == "link" ? new { mechanism = "Other", note = "A link." } : value;

        (await ErrorKeysAsync(await PostVerificationAsync(admin, world.Customer.PublicId, party, body))).ShouldContain(key);
    }

    [Test]
    public async Task TheVerification_KeepsTheFirmNameOfTheWrite_AfterTheArrangementIsRenamed_AndReadsWhetherItEnded()
    {
        var (world, party) = await RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var arrangement = await ArrangementAsync(admin);
        await AddVerificationAsync(admin, world.Customer.PublicId, party, ByReliance(arrangement));
        await DueDiligenceHttp.Send(HttpMethod.Put, ItemPath(arrangement), admin, new
        {
            firmName = "Kauri Wealth (in liquidation)", country = "NZ", registration = (string?)null, agreedOn = "2026-03-01",
            note = "Renamed.", rowVersion = (await GetAsync(admin, arrangement)).GetProperty("rowVersion").GetString()
        });
        await DueDiligenceHttp.Send(HttpMethod.Post, EndPath(arrangement), admin, new
        {
            endedOn = "2026-09-30", note = "Gone.", rowVersion = (await GetAsync(admin, arrangement)).GetProperty("rowVersion").GetString()
        });

        var evidence = await GetEvidenceAsync(admin, world.Customer.PublicId);
        var reliance = Verifications(evidence).Single().GetProperty("reliance").GetProperty("arrangement");
        reliance.GetProperty("firmName").GetString().ShouldBe(Kauri);
        reliance.GetProperty("ended").GetString().ShouldBe("2026-09-30");
        Unverified(Party(evidence)).ShouldBeEmpty();
        Party(evidence).GetProperty("reliedOn").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task AWithdrawnVerificationByReliance_LeavesThePartyNotReliedOn()
    {
        var (world, party) = await RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = await AddVerificationAsync(admin, world.Customer.PublicId, party, ByReliance(await ArrangementAsync(admin)));

        await WithdrawAsync(admin, world.Customer.PublicId, id);

        Party(await GetEvidenceAsync(admin, world.Customer.PublicId)).GetProperty("reliedOn").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AnotherAdviser_Gets404_AndAnotherTenant_Gets404()
    {
        var (world, party) = await RecordedWorldAsync();
        var (south, _) = await RecordedWorldAsync("South Advisory", "south-advisory");
        var arrangement = await ArrangementAsync(world.TenantAdmin.AccessToken);
        var bob = await TestApp.CreatePersonAsync(UserRole.Adviser, "Bob Two", "bob2@north-advisory.example", "Password1!", world.Tenant.Id);
        var bobToken = (await TestApp.IssueAccessTokenAsync(bob)).AccessToken;
        var rowVersion = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
        var body = ByReliance(arrangement);
        body["rowVersion"] = rowVersion;

        (await DueDiligenceHttp.Send(HttpMethod.Post, VerificationsPath(world.Customer.PublicId, party), bobToken, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.Send(HttpMethod.Post, VerificationsPath(world.Customer.PublicId, party), south.TenantAdmin.AccessToken, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
