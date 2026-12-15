using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The bodies of a record of a company or a trust (docs/features/due-diligence-entities.md §1.1, §8).</summary>
internal static class EntityHttp
{
    public const string TrustName = "Harper Family Trust";
    public const string TrustStructure =
        "Three trustees, who decide together. Robin and Jamie Harper may appoint and remove trustees. No protector.";
    public const string Classes = "The children and grandchildren of Robin and Jamie Harper.";
    public const string CompanyName = "Example Joinery Limited";
    public const string CompanyStructure = "One director, Lee Carter, who holds 60 % of the shares.";

    /// <summary>The Harper Family Trust of §1.1, its Customer party alone.</summary>
    public static Dictionary<string, object?> TrustEntity() => new()
    {
        ["legalName"] = TrustName,
        ["legalForm"] = "Discretionary family trust",
        ["country"] = "NZ",
        ["registrationNumber"] = null,
        ["formedOn"] = "2015-06-02",
        ["address"] = Address("18 Example Road", "Karori", "Wellington 6012"),
        ["structure"] = TrustStructure,
        ["beneficiaryClasses"] = Classes,
        ["charitableObjects"] = null
    };

    /// <summary>Example Joinery Limited of §1.1, its Customer party alone.</summary>
    public static Dictionary<string, object?> CompanyEntity() => new()
    {
        ["legalName"] = CompanyName,
        ["legalForm"] = "New Zealand limited company",
        ["country"] = "NZ",
        ["registrationNumber"] = "1234567",
        ["formedOn"] = "2004-05-01",
        ["address"] = Address("4 Example Lane", "Petone", "Lower Hutt 5012"),
        ["structure"] = CompanyStructure
    };

    public static Dictionary<string, object?> Address(params string[] lines) => new()
    {
        ["lines"] = lines.Cast<object?>().ToList(),
        ["country"] = "NZ"
    };

    /// <summary>A whole document of a <paramref name="holderKind"/> whose Customer party is <paramref name="entity"/>,
    /// followed by <paramref name="related"/>.</summary>
    public static Dictionary<string, object?> Body(
        string holderKind,
        Dictionary<string, object?> entity,
        params Dictionary<string, object?>[] related)
    {
        var parties = new List<object?> { new Dictionary<string, object?> { ["role"] = "Customer", ["entity"] = entity } };
        parties.AddRange(related);
        return new Dictionary<string, object?>
        {
            ["holderKind"] = holderKind,
            ["parties"] = parties,
            ["relationship"] = new Dictionary<string, object?>
            {
                ["purpose"] = "Long-term investment of the trust fund in a managed portfolio.",
                ["sourceOfFunds"] = "Sale of a rental property the trust owned.",
                ["sourceOfWealth"] = "Settled by Robin and Jamie Harper from the sale of their business in 2014.",
                ["expectedDeposits"] = new Dictionary<string, object?> { ["amount"] = 400000m, ["currency"] = "NZD" },
                ["expectedActivity"] = "One deposit, then little."
            },
            ["enhanced"] = null,
            ["rowVersion"] = null
        };
    }

    public static Dictionary<string, object?> TrustBody(params Dictionary<string, object?>[] related) =>
        Body("Trust", TrustEntity(), related);

    public static Dictionary<string, object?> CompanyBody(params Dictionary<string, object?>[] related) =>
        Body("Company", CompanyEntity(), related);

    /// <summary>Robin Harper of §1.1: trustee and settlor, a beneficial owner by control, who acts for the trust and
    /// holds the login.</summary>
    public static Dictionary<string, object?> Robin(Guid? id = null) => new()
    {
        ["id"] = id,
        ["role"] = "Related",
        ["person"] = new Dictionary<string, object?>
        {
            ["firstName"] = "Robin",
            ["middleNames"] = null,
            ["familyName"] = "Harper",
            ["dateOfBirth"] = "1971-09-04",
            ["address"] = Address("18 Example Road", "Karori", "Wellington 6012")
        },
        ["positions"] = new List<object?> { "Trustee", "Settlor" },
        ["beneficialOwner"] = new List<object?> { "Control" },
        ["actsOnBehalf"] = true,
        ["authority"] = "Trustee under the deed. Gives instructions for the trust with one other trustee.",
        ["holdsLogin"] = true,
        ["note"] = null
    };

    /// <summary>Jamie Harper of §1.1, before the date of birth and the address are added.</summary>
    public static Dictionary<string, object?> Jamie(Guid? id = null) => new()
    {
        ["id"] = id,
        ["role"] = "Related",
        ["person"] = new Dictionary<string, object?>
        {
            ["firstName"] = "Jamie",
            ["middleNames"] = null,
            ["familyName"] = "Harper",
            ["dateOfBirth"] = null,
            ["address"] = null
        },
        ["positions"] = new List<object?> { "Trustee", "Settlor" },
        ["beneficialOwner"] = new List<object?> { "Control" },
        ["actsOnBehalf"] = false,
        ["authority"] = null,
        ["holdsLogin"] = false,
        ["note"] = null
    };

    /// <summary>The trustee company of §1.1, which is not under due diligence.</summary>
    public static Dictionary<string, object?> TrusteeCompany(Guid? id = null) => new()
    {
        ["id"] = id,
        ["role"] = "Related",
        ["entity"] = new Dictionary<string, object?> { ["legalName"] = "Example Trustees (2015) Limited" },
        ["positions"] = new List<object?> { "Trustee" },
        ["beneficialOwner"] = null,
        ["actsOnBehalf"] = false,
        ["authority"] = null,
        ["holdsLogin"] = false,
        ["note"] = "Independent trustee, a company of the trust's lawyers. Acts on the direction of the other two."
    };

    /// <summary>The enhanced part of §1.1 for the trust.</summary>
    public static Dictionary<string, object?> TrustEnhanced(string? riskMitigated) => new()
    {
        ["circumstances"] = new List<object?> { "PersonalAssetVehicle" },
        ["reason"] = "The customer is a trust.",
        ["examines"] = new List<object?> { "SourceOfWealth" },
        ["riskMitigated"] = riskMitigated
    };

    /// <summary>Jamie of §1.1 once the date of birth and the address are added.</summary>
    public static Dictionary<string, object?> JamieWhole(Guid? id = null)
    {
        var jamie = Jamie(id);
        var person = (Dictionary<string, object?>)jamie["person"]!;
        person["dateOfBirth"] = "1973-01-20";
        person["address"] = Address("18 Example Road", "Karori", "Wellington 6012");
        return jamie;
    }

    /// <summary>The trust of §1.1, prepared at the enhanced level with the statement of R27, with a verification of the
    /// trust's name and structure, of Robin's and Jamie's name and date of birth and of Robin's authority: ready to
    /// submit.</summary>
    public static async Task<(NominatedWorld World, Dictionary<string, Guid> Ids, List<Guid> Verifications)> VerifiedTrustAsync(
        params Dictionary<string, object?>[] others)
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var body = TrustBody([Robin(), JamieWhole(), TrusteeCompany(), .. others]);
        body["enhanced"] = TrustEnhanced(riskMitigated: "A family trust of two New Zealand residents.");
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, body);
        var ids = PartyIds(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId));
        var customerId = world.Customer.PublicId;
        var deed = await EvidenceHttp.AddDocumentAsync(token, customerId, ids[TrustName], new Dictionary<string, object?>
        {
            ["type"] = "TrustDeed",
            ["description"] = "Deed of the Harper Family Trust, 2 June 2015",
            ["issuingCountry"] = null
        });
        var robinsPassport = await EvidenceHttp.AddDocumentAsync(token, customerId, ids["Robin Harper"], EvidenceHttp.Passport("RH100200"));
        var jamiesPassport = await EvidenceHttp.AddDocumentAsync(token, customerId, ids["Jamie Harper"], EvidenceHttp.Passport("JH300400"));
        var verifications = new List<Guid>
        {
            await EvidenceHttp.AddVerificationAsync(
                token, customerId, ids[TrustName], EnhancedHttp.Verification(["Name", "Structure"], deed)),
            await EvidenceHttp.AddVerificationAsync(token, customerId, ids["Robin Harper"], EvidenceHttp.InPerson(robinsPassport)),
            await EvidenceHttp.AddVerificationAsync(
                token, customerId, ids["Robin Harper"], EnhancedHttp.Verification(["Authority"])),
            await EvidenceHttp.AddVerificationAsync(token, customerId, ids["Jamie Harper"], EvidenceHttp.InPerson(jamiesPassport))
        };
        return (world, ids, verifications);
    }

    /// <summary>Due-diligence-entities §9.1: a Customer with an approved record of the trust of §1.1, at the enhanced
    /// level, submitted by its Adviser and approved by the TenantAdmin with the rating Medium.</summary>
    public static async Task<(NominatedWorld World, Dictionary<string, Guid> Ids)> ApprovedTrustAsync()
    {
        var (world, ids, _) = await VerifiedTrustAsync();
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(
            world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", EnhancedHttp.ApproveBody(rating: "Medium")));
        return (world, ids);
    }

    /// <summary>A Customer with an approved record of Example Joinery Limited of §1.1, at the standard level, with Lee
    /// Carter as its one director, who owns it, acts for it and holds the login.</summary>
    public static async Task<NominatedWorld> ApprovedCompanyAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customerId = world.Customer.PublicId;
        await DueDiligenceHttp.SaveAsync(token, customerId, CompanyBody(Lee()));
        var ids = PartyIds(await DueDiligenceHttp.GetAsync(token, customerId));
        var extract = await EvidenceHttp.AddDocumentAsync(token, customerId, ids[CompanyName], new Dictionary<string, object?>
        {
            ["type"] = "RegisterExtract",
            ["description"] = "Extract of the register of companies, 1 December 2026",
            ["issuingCountry"] = "NZ"
        });
        var passport = await EvidenceHttp.AddDocumentAsync(token, customerId, ids["Lee Carter"], EvidenceHttp.Passport("LC500600"));
        await EvidenceHttp.AddVerificationAsync(token, customerId, ids[CompanyName], EnhancedHttp.Verification(["Name", "Structure"], extract));
        await EvidenceHttp.AddVerificationAsync(token, customerId, ids["Lee Carter"], EvidenceHttp.InPerson(passport));
        await EvidenceHttp.AddVerificationAsync(token, customerId, ids["Lee Carter"], EnhancedHttp.Verification(["Authority"]));
        await DecisionHttp.SubmitAsync(token, customerId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customerId);
        return world;
    }

    /// <summary>Lee Carter of §1.1: director and shareholder, a beneficial owner, who acts and holds the login.</summary>
    public static Dictionary<string, object?> Lee() => new()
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

    /// <summary>The ids of the parties of a read, by the family name of a person or the legal name of an entity.</summary>
    public static Dictionary<string, Guid> PartyIds(JsonElement item) =>
        item.GetProperty("parties").EnumerateArray().ToDictionary(
            party => party.TryGetProperty("person", out var person)
                ? $"{person.GetProperty("firstName").GetString()} {person.GetProperty("familyName").GetString()}"
                : party.GetProperty("entity").GetProperty("legalName").GetString()!,
            party => party.GetProperty("id").GetGuid());

    public static List<object?> PartiesOf(Dictionary<string, object?> body) => (List<object?>)body["parties"]!;

    public static Dictionary<string, object?> CustomerEntryOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)PartiesOf(body)[0]!;

    public static Dictionary<string, object?> EntityOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)CustomerEntryOf(body)["entity"]!;

    public static JsonElement CustomerPartyOf(JsonElement item) =>
        item.GetProperty("parties").EnumerateArray().Single(party => party.GetProperty("role").GetString() == "Customer");
}
