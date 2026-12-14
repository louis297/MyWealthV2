using System.Text.Json;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The bodies and reads of enhanced due diligence (docs/features/due-diligence-enhanced.md §8).</summary>
internal static class EnhancedHttp
{
    public const string Reason =
        "Non-resident, and a first deposit of about NZD 1.5 million from the sale of a business.";

    public const string SourceOfWealth =
        "Founded and ran a freight business for twenty years and sold it in 2026. Owns a home in Sydney.";

    public static Dictionary<string, object?> EnhancedPart(params string[] examines) => new()
    {
        ["circumstances"] = new List<object?> { "AssessedRisk" },
        ["reason"] = Reason,
        ["examines"] = (examines.Length == 0 ? ["SourceOfWealth", "SourceOfFunds"] : examines).Cast<object?>().ToList()
    };

    /// <summary>The whole document of KY1 with a source of wealth and, unless <paramref name="enhanced"/> is false, the
    /// enhanced part examining both sources.</summary>
    public static Dictionary<string, object?> Body(bool enhanced = true)
    {
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.RelationshipOf(body)["sourceOfWealth"] = SourceOfWealth;
        body["enhanced"] = enhanced ? EnhancedPart() : null;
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

    public static string Level(JsonElement item) => item.GetProperty("level").GetString()!;

    public static string[] Names(JsonElement array) =>
        array.EnumerateArray().Select(entry => entry.GetString()!).ToArray();
}
