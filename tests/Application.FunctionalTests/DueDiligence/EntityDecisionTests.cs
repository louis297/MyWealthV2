using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EntityHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-entities R23, R25 to R27, R30, R34: what a trust and a company with a nominee require of the
/// level, the statement of R27, and a record of an entity submitted, approved and kept.</summary>
[Parallelizable]
public class EntityDecisionTests : TestBase
{
    [Test]
    public async Task ATrust_LacksCircumstance_UntilItsEnhancedPartNamesPersonalAssetVehicle()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var body = TrustBody(Robin(), JamieWhole(), TrusteeCompany());

        await SaveAsync(token, world.Customer.PublicId, body);
        Missing(await GetAsync(token, world.Customer.PublicId)).ShouldBe(["Circumstance"]);

        body["enhanced"] = TrustEnhanced(riskMitigated: null);
        await SaveAsync(token, world.Customer.PublicId, Kept(body, await GetAsync(token, world.Customer.PublicId)));

        var item = await GetAsync(token, world.Customer.PublicId);
        Missing(item).ShouldBeEmpty();
        item.GetProperty("level").GetString().ShouldBe("Enhanced");
        item.GetProperty("enhanced").GetProperty("circumstances").EnumerateArray().Select(name => name.GetString())
            .ShouldBe(["PersonalAssetVehicle"]);
        item.GetProperty("enhanced").GetProperty("riskMitigated").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ATrustNotReady_IsNotSubmitted()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        await SaveAsync(token, world.Customer.PublicId, TrustBody(Robin(), JamieWhole()));

        var response = await DecisionHttp.PostAsync(token, world.Customer.PublicId, "submit");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await EvidenceHttp.CodeAsync(response)).ShouldBe("due_diligence_not_ready");
    }

    [Test]
    public async Task TheStatementOfR27_IsReadBack_AndTheLevelAsksForNoAddressAndNoSource()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var body = TrustBody(Robin(), JamieWhole(), TrusteeCompany());
        body["enhanced"] = TrustEnhanced(riskMitigated: "A family trust of two New Zealand residents.");

        await SaveAsync(token, world.Customer.PublicId, body);

        var item = await GetAsync(token, world.Customer.PublicId);
        item.GetProperty("enhanced").GetProperty("riskMitigated").GetString().ShouldBe("A family trust of two New Zealand residents.");
        Missing(item).ShouldBeEmpty();
        EvidenceHttp.Unverified(CustomerPartyOf(item)).ShouldBe(["Name", "Structure"]);
    }

    [Test]
    public async Task ACompanyWithANomineeShareholder_LacksCircumstance_UntilItNamesNomineeArrangement()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var body = CompanyBody(Lee(), Morgan());

        await SaveAsync(token, world.Customer.PublicId, body);
        Missing(await GetAsync(token, world.Customer.PublicId)).ShouldBe(["Circumstance"]);

        body["enhanced"] = new Dictionary<string, object?>
        {
            ["circumstances"] = new List<object?> { "NomineeArrangement" },
            ["reason"] = "A nominee holds 40 % of the shares.",
            ["examines"] = new List<object?> { "SourceOfWealth" }
        };
        await SaveAsync(token, world.Customer.PublicId, Kept(body, await GetAsync(token, world.Customer.PublicId)));

        Missing(await GetAsync(token, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task RiskMitigatedForACompany_Is400_AtRiskMitigated()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = CompanyBody(Lee());
        body["enhanced"] = new Dictionary<string, object?>
        {
            ["circumstances"] = new List<object?> { "PersonalAssetVehicle" },
            ["reason"] = "A vehicle for the family's assets.",
            ["examines"] = new List<object?> { "SourceOfWealth" },
            ["riskMitigated"] = "Low risk."
        };

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        (await DecisionHttp.ErrorsAtAsync(response, "RiskMitigated")).ShouldBe(
            ["RiskMitigated is taken for a trust whose only circumstance is PersonalAssetVehicle."]);
    }

    [Test]
    public async Task ACircumstanceTheKindCannotHave_Is400_AtCircumstances()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        body["enhanced"] = new Dictionary<string, object?>
        {
            ["circumstances"] = new List<object?> { "PersonalAssetVehicle" },
            ["reason"] = "Reason.",
            ["examines"] = new List<object?> { "SourceOfWealth" }
        };

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        (await DecisionHttp.ErrorsAtAsync(response, "Circumstances")).ShouldBe(
            ["Circumstances names a circumstance this kind of holder cannot have."]);
    }

    /// <summary>The enhanced part of §1.1 for the trust.</summary>
    private static Dictionary<string, object?> TrustEnhanced(string? riskMitigated) => new()
    {
        ["circumstances"] = new List<object?> { "PersonalAssetVehicle" },
        ["reason"] = "The customer is a trust.",
        ["examines"] = new List<object?> { "SourceOfWealth" },
        ["riskMitigated"] = riskMitigated
    };

    /// <summary>Jamie of §1.1 once the date of birth and the address are added.</summary>
    private static Dictionary<string, object?> JamieWhole(Guid? id = null)
    {
        var jamie = Jamie(id);
        var person = (Dictionary<string, object?>)jamie["person"]!;
        person["dateOfBirth"] = "1973-01-20";
        person["address"] = Address("18 Example Road", "Karori", "Wellington 6012");
        return jamie;
    }

    /// <summary>Lee Carter of §1.1: director and shareholder, a beneficial owner, who acts and holds the login.</summary>
    private static Dictionary<string, object?> Lee() => new()
    {
        ["role"] = "Related",
        ["person"] = new Dictionary<string, object?>
        {
            ["firstName"] = "Lee",
            ["familyName"] = "Carter",
            ["dateOfBirth"] = "1980-02-03",
            ["address"] = Address("4 Example Lane", "Petone", "Lower Hutt 5012")
        },
        ["positions"] = new List<object?> { "Director", "Shareholder" },
        ["beneficialOwner"] = new List<object?> { "Ownership", "Control" },
        ["actsOnBehalf"] = true,
        ["authority"] = "Sole director.",
        ["holdsLogin"] = true
    };

    /// <summary>Morgan Reid of §1.1, a nominee shareholder, who gives a name.</summary>
    private static Dictionary<string, object?> Morgan() => new()
    {
        ["role"] = "Related",
        ["person"] = new Dictionary<string, object?> { ["firstName"] = "Morgan", ["familyName"] = "Reid" },
        ["positions"] = new List<object?> { "NomineeShareholder" }
    };

    /// <summary><paramref name="body"/> with the ids the read gives each party, in the order of the body.</summary>
    private static Dictionary<string, object?> Kept(Dictionary<string, object?> body, JsonElement item)
    {
        var ids = item.GetProperty("parties").EnumerateArray().Select(party => party.GetProperty("id").GetGuid()).ToList();
        var parties = PartiesOf(body);
        for (var index = 0; index < parties.Count; index++)
        {
            ((Dictionary<string, object?>)parties[index]!)["id"] = ids[index];
        }

        return body;
    }
}
