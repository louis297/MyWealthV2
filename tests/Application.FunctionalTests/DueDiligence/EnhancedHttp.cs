using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The bodies and reads of enhanced due diligence (docs/features/due-diligence-enhanced.md §8).</summary>
internal static class EnhancedHttp
{
    public const string Reason =
        "Non-resident, and a first deposit of about NZD 1.5 million from the sale of a business.";

    public const string SourceOfWealth =
        "Founded and ran a freight business for twenty years and sold it in 2026. Owns a home in Sydney.";

    public static Dictionary<string, object?> EnhancedPart(params string[] examines) => EnhancedPart(["AssessedRisk"], examines);

    /// <summary>The enhanced part with <paramref name="circumstances"/>, examining both sources unless
    /// <paramref name="examines"/> says.</summary>
    public static Dictionary<string, object?> EnhancedPart(string[] circumstances, string[] examines) => new()
    {
        ["circumstances"] = circumstances.Cast<object?>().ToList(),
        ["reason"] = Reason,
        ["examines"] = (examines.Length == 0 ? ["SourceOfWealth", "SourceOfFunds"] : examines).Cast<object?>().ToList()
    };

    /// <summary>The whole document of KY1 with a source of wealth and, unless <paramref name="enhanced"/> is false, the
    /// enhanced part examining both sources.</summary>
    public static Dictionary<string, object?> Body(bool enhanced = true, string[]? circumstances = null)
    {
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.RelationshipOf(body)["sourceOfWealth"] = SourceOfWealth;
        body["enhanced"] = enhanced ? EnhancedPart(circumstances ?? ["AssessedRisk"], []) : null;
        return body;
    }

    /// <summary>§8.1: a supporting document of <paramref name="type"/>, with a description and no number.</summary>
    public static Dictionary<string, object?> Supporting(string type = "SaleAgreement") => new()
    {
        ["type"] = type,
        ["description"] = type switch
        {
            "SaleAgreement" => "Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026",
            "UtilityDocument" => "Electricity bill of November 2026",
            _ => $"A {type} of 2026"
        },
        ["issuingCountry"] = null,
        ["issueDate"] = "2026-03-03"
    };

    public const string SourcesNote =
        "The agreement shows a sale to an unrelated buyer. The statement shows the proceeds arriving in the Customer's account.";

    /// <summary>§1.1 step 4: a verification of <paramref name="verifies"/> by the method Other with a note.</summary>
    public static Dictionary<string, object?> Verification(string[] verifies, params Guid[] documents) => new()
    {
        ["verifies"] = verifies,
        ["method"] = "Other",
        ["documents"] = documents,
        ["verifiedOn"] = "2026-12-01",
        ["note"] = verifies.Any(name => name.StartsWith("Source", StringComparison.Ordinal))
            ? SourcesNote
            : "Bill received by email from the Customer."
    };

    public static Dictionary<string, object?> AddressVerification(params Guid[] documents) =>
        Verification(["Address"], documents);

    public static Dictionary<string, object?> SourcesVerification(params Guid[] documents) =>
        Verification(["SourceOfWealth", "SourceOfFunds"], documents);

    /// <summary>§1.1 steps 1 to 3: Ned's record prepared at the enhanced level by Tess, examining both sources, with
    /// the passport and a verification of the name and the date of birth by Ann, a bill, a sale agreement and a bank
    /// statement. The address and the sources are not verified yet.</summary>
    public static async Task<EnhancedWorld> PreparedWorldAsync(
        string name = "North Advisory",
        string code = "north-advisory",
        string[]? circumstances = null)
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        var customer = world.Customer.PublicId;
        var token = world.AdviserToken.AccessToken;
        var party = await EvidenceHttp.RecordAsync(world.TenantAdmin.AccessToken, customer, Body(circumstances: circumstances));
        var passport = await EvidenceHttp.AddDocumentAsync(token, customer, party);
        var identity = await EvidenceHttp.AddVerificationAsync(token, customer, party, EvidenceHttp.InPerson(passport));
        var bill = await EvidenceHttp.AddDocumentAsync(token, customer, party, Supporting("UtilityDocument"));
        var agreement = await EvidenceHttp.AddDocumentAsync(token, customer, party, Supporting("SaleAgreement"));
        var statement = await EvidenceHttp.AddDocumentAsync(token, customer, party, new Dictionary<string, object?>
        {
            ["type"] = "BankDocument", ["description"] = "Statement of April 2026", ["issuingCountry"] = "AU"
        });
        return new EnhancedWorld(world, party, identity, bill, agreement, statement);
    }

    /// <summary>§1.1 step 4: verifies the address from the bill and both sources from the agreement and the
    /// statement; the record is then ready.</summary>
    public static async Task<(Guid Address, Guid Sources)> VerifyAddressAndSourcesAsync(EnhancedWorld enhanced)
    {
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;
        var address = await EvidenceHttp.AddVerificationAsync(token, customer, enhanced.Party, AddressVerification(enhanced.Bill));
        var sources = await EvidenceHttp.AddVerificationAsync(
            token, customer, enhanced.Party, SourcesVerification(enhanced.Agreement, enhanced.Statement));
        return (address, sources);
    }

    /// <summary><see cref="PreparedWorldAsync"/>, verified and submitted by Ann: it waits for a decision.</summary>
    public static async Task<EnhancedWorld> SubmittedWorldAsync(
        string name = "North Advisory",
        string code = "north-advisory",
        string[]? circumstances = null)
    {
        var enhanced = await PreparedWorldAsync(name, code, circumstances);
        await VerifyAddressAndSourcesAsync(enhanced);
        await DecisionHttp.SubmitAsync(enhanced.World.AdviserToken.AccessToken, enhanced.World.Customer.PublicId);
        return enhanced;
    }

    /// <summary>The <c>unverified</c> of the Customer party on the staff read of the record and on the evidence read,
    /// which must agree.</summary>
    public static async Task<string[]> UnverifiedAsync(string token, Guid customerId)
    {
        var onRecord = EvidenceHttp.Unverified((await DueDiligenceHttp.GetAsync(token, customerId)).GetProperty("parties")[0]);
        var onEvidence = EvidenceHttp.Unverified((await EvidenceHttp.GetEvidenceAsync(token, customerId)).GetProperty("parties")[0]);
        onEvidence.ShouldBe(onRecord);
        return onRecord;
    }

    public const string HighReason = "Non-resident and a large single deposit. The source is a documented sale to an unrelated buyer.";

    /// <summary>§8.1: the body of an approval at <paramref name="level"/>.</summary>
    public static Dictionary<string, object?> ApproveBody(string level = "Enhanced", string rating = "High") => new()
    {
        ["level"] = level,
        ["riskRating"] = rating,
        ["riskRatingReason"] = HighReason,
        ["note"] = null
    };

    public static string Level(JsonElement item) => item.GetProperty("level").GetString()!;

    public static string[] Names(JsonElement array) =>
        array.EnumerateArray().Select(entry => entry.GetString()!).ToArray();
}

/// <summary>A world of <see cref="EnhancedHttp.PreparedWorldAsync"/>.</summary>
internal sealed record EnhancedWorld(
    NominatedWorld World,
    Guid Party,
    Guid Identity,
    Guid Bill,
    Guid Agreement,
    Guid Statement);
