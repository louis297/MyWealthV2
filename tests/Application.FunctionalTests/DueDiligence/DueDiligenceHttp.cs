using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The due diligence routes (docs/features/due-diligence-records.md §8).</summary>
internal static class DueDiligenceHttp
{
    public const string MePath = "/users/me/due-diligence";
    public const string StaleRowVersion = "AAAAAAAAAAE=";

    public const string FamilyName = "Leeworthy";
    public const string DateOfBirth = "1984-03-17";
    public const string AddressLine = "12 Kowhai Example Street";
    public const string Purpose = "Long-term savings for retirement, in a managed portfolio.";
    public const string SourceOfFunds = "Salary as a teacher, and the sale of a house in 2025.";
    public const string ExpectedActivity = "A first deposit, then a deposit each month.";

    public static readonly string[] AllMissing = ["FamilyName", "DateOfBirth", "Address", "Purpose"];

    public static string Path(Guid customerId) => $"/users/customers/{customerId}/due-diligence";

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        AccountHttp.Send(method, path, accessToken, body);

    /// <summary>The whole document of §8.1 for Jordan, every field filled in.</summary>
    public static Dictionary<string, object?> Body(string? rowVersion = null) => new()
    {
        ["holderKind"] = "Individual",
        ["parties"] = new List<object?>
        {
            new Dictionary<string, object?>
            {
                ["role"] = "Customer",
                ["person"] = new Dictionary<string, object?>
                {
                    ["firstName"] = "Jordan",
                    ["middleNames"] = "Mere",
                    ["familyName"] = FamilyName,
                    ["dateOfBirth"] = DateOfBirth,
                    ["address"] = new Dictionary<string, object?>
                    {
                        ["lines"] = new List<object?> { AddressLine, "Kelburn", "Wellington 6012" },
                        ["country"] = "NZ"
                    }
                }
            }
        },
        ["relationship"] = new Dictionary<string, object?>
        {
            ["purpose"] = Purpose,
            ["sourceOfFunds"] = SourceOfFunds,
            ["expectedDeposits"] = new Dictionary<string, object?> { ["amount"] = 60000m, ["currency"] = "NZD" },
            ["expectedActivity"] = ExpectedActivity
        },
        ["rowVersion"] = rowVersion
    };

    public static Dictionary<string, object?> PartyOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)((List<object?>)body["parties"]!)[0]!;

    public static Dictionary<string, object?> PersonOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)PartyOf(body)["person"]!;

    public static Dictionary<string, object?> AddressOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)PersonOf(body)["address"]!;

    public static Dictionary<string, object?> RelationshipOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)body["relationship"]!;

    public static Dictionary<string, object?> DepositsOf(Dictionary<string, object?> body) =>
        (Dictionary<string, object?>)RelationshipOf(body)["expectedDeposits"]!;

    public static Task<HttpResponseMessage> PutAsync(string accessToken, Guid customerId, object body) =>
        Send(HttpMethod.Put, Path(customerId), accessToken, body);

    public static async Task<JsonElement> GetAsync(string accessToken, Guid customerId) =>
        await ReadAsync(await Send(HttpMethod.Get, Path(customerId), accessToken));

    public static async Task<JsonElement> GetMineAsync(string accessToken) =>
        await ReadAsync(await Send(HttpMethod.Get, MePath, accessToken));

    /// <summary>Saves <paramref name="body"/> (by default <see cref="Body"/>) with the row version the read returns.</summary>
    public static async Task SaveAsync(string accessToken, Guid customerId, Dictionary<string, object?>? body = null)
    {
        body ??= Body();
        body["rowVersion"] = RowVersionOf(await GetAsync(accessToken, customerId));
        var response = await PutAsync(accessToken, customerId, body);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    public static string? RowVersionOf(JsonElement item)
    {
        var rowVersion = item.GetProperty("rowVersion");
        return rowVersion.ValueKind == JsonValueKind.Null ? null : rowVersion.GetString();
    }

    public static string[] Missing(JsonElement item) =>
        item.GetProperty("missing").EnumerateArray().Select(entry => entry.GetString()!).ToArray();

    /// <summary>The empty item of R21: no record.</summary>
    public static void ShouldBeEmptyItem(JsonElement item)
    {
        item.GetProperty("holderKind").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("parties").GetArrayLength().ShouldBe(0);
        var relationship = item.GetProperty("relationship");
        foreach (var field in new[] { "purpose", "sourceOfFunds", "expectedDeposits", "expectedActivity" })
        {
            relationship.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        Missing(item).ShouldBe(AllMissing);
        item.GetProperty("updatedBy").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("updatedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("rowVersion").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }
}
