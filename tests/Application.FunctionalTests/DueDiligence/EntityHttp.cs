using System.Text.Json;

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

    public static List<object?> PartiesOf(Dictionary<string, object?> body) => (List<object?>)body["parties"]!;

    public static Dictionary<string, object?> CustomerEntryOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)PartiesOf(body)[0]!;

    public static Dictionary<string, object?> EntityOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)CustomerEntryOf(body)["entity"]!;

    public static JsonElement CustomerPartyOf(JsonElement item) =>
        item.GetProperty("parties").EnumerateArray().Single(party => party.GetProperty("role").GetString() == "Customer");
}
