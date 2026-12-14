using System.Net;
using System.Text.Json;
using MyWealthV2.Simulator.Tests.Control;

namespace MyWealthV2.Simulator.Tests.Screening;

/// <summary>The simulator screening provider's control and party routes (docs/features/due-diligence-screening.md
/// §4.8).</summary>
internal static class ScreeningHttp
{
    public const string ResetScreening = """
        IF OBJECT_ID(N'dbo.ScreeningEntries', N'U') IS NOT NULL
            EXEC(N'DELETE FROM [ScreeningChecks]; DELETE FROM [ScreeningEntries]; UPDATE [ScreeningSettings] SET [Mode] = 0;');
        """;

    public static Task<HttpResponseMessage> AddAsync(HttpClient control, object entry) =>
        control.PostJsonAsync("/control/screening/entries", JsonSerializer.Serialize(entry));

    public static async Task<string> AddOkAsync(
        HttpClient control,
        string familyName = "Rivers",
        string? firstName = null,
        string? dateOfBirth = null,
        string kind = "PoliticallyExposedPerson",
        string listName = "Sample list of prominent public functions")
    {
        var response = await AddAsync(control, new
        {
            kind, familyName, firstName, dateOfBirth, country = (string?)null, listName, detail = "Sample entry: invented."
        });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetString()!;
    }

    public static string Check(
        string checkId = "5f0c1e1e-0000-4000-8000-000000000001",
        string? firstName = "Sam",
        string? middleNames = null,
        string familyName = "Rivers",
        string dateOfBirth = "1990-08-12") =>
        JsonSerializer.Serialize(new { checkId, firstName, middleNames, familyName, dateOfBirth });

    public static Task<HttpResponseMessage> CheckAsync(HttpClient party, string body) =>
        party.PostJsonAsync("/party/screening/checks", body);

    public static async Task<JsonElement> CheckOkAsync(HttpClient party, string body)
    {
        var response = await CheckAsync(party, body);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    public static Task<HttpResponseMessage> SetModeAsync(HttpClient control, string mode) =>
        control.PostJsonAsync("/control/screening/mode", JsonSerializer.Serialize(new { mode }));

    public static async Task<JsonElement> GetAsync(HttpClient control, string path)
    {
        var response = await control.GetAsync(path);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }
}
