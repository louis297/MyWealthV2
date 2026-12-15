using System.Net;
using System.Text.Json;
using MyWealthV2.Simulator.Tests.Control;

namespace MyWealthV2.Simulator.Tests.IdentityChecks;

/// <summary>The simulator identity check provider's control and party routes
/// (docs/features/due-diligence-identity-checks.md §4.8).</summary>
internal static class IdentityCheckHttp
{
    public const string ResetIdentityChecks = """
        IF OBJECT_ID(N'dbo.IdentityRecords', N'U') IS NOT NULL
            EXEC(N'DELETE FROM [IdentityChecks]; DELETE FROM [IdentityRecords]; UPDATE [IdentityCheckSettings] SET [Mode] = 0;');
        """;

    public static Task<HttpResponseMessage> AddAsync(HttpClient control, object record) =>
        control.PostJsonAsync("/control/identity-checks/records", JsonSerializer.Serialize(record));

    public static async Task<string> AddOkAsync(
        HttpClient control,
        string source = "Sample credit file",
        string familyName = "Ngata",
        string? firstName = "Casey",
        string dateOfBirth = "1992-11-03",
        string? documentType = null,
        string? issuingCountry = null,
        string? documentNumber = null,
        string? detail = null)
    {
        var response = await AddAsync(control, new
        {
            source, familyName, firstName, dateOfBirth, documentType, issuingCountry, documentNumber, detail
        });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetString()!;
    }

    public static string Check(
        string checkId = "c41a1e1e-0000-4000-8000-000000000001",
        string? firstName = "Casey",
        string? middleNames = null,
        string familyName = "Ngata",
        string dateOfBirth = "1992-11-03",
        object? document = null) =>
        JsonSerializer.Serialize(new { checkId, firstName, middleNames, familyName, dateOfBirth, document });

    public static object Passport(string number = "LN112233", string type = "Passport", string country = "NZ") =>
        new { type, issuingCountry = country, number, expiryDate = "2031-06-30" };

    public static Task<HttpResponseMessage> CheckAsync(HttpClient party, string body) =>
        party.PostJsonAsync("/party/identity-checks/checks", body);

    public static async Task<JsonElement> CheckOkAsync(HttpClient party, string body)
    {
        var response = await CheckAsync(party, body);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    /// <summary>The result of <paramref name="source"/> in an answer, as (name, dateOfBirth, document, detail).</summary>
    public static (string?, string?, string?, string?) Result(JsonElement answer, string source)
    {
        var result = answer.GetProperty("results").EnumerateArray().Single(item => item.GetProperty("source").GetString() == source);
        return (result.GetProperty("name").GetString(), result.GetProperty("dateOfBirth").GetString(),
            result.GetProperty("document").GetString(),
            result.GetProperty("detail").ValueKind == JsonValueKind.Null ? null : result.GetProperty("detail").GetString());
    }

    public static Task<HttpResponseMessage> SetModeAsync(HttpClient control, string mode) =>
        control.PostJsonAsync("/control/identity-checks/mode", JsonSerializer.Serialize(new { mode }));

    public static async Task<JsonElement> GetAsync(HttpClient control, string path)
    {
        var response = await control.GetAsync(path);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }
}
