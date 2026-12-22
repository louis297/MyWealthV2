using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.FactFinds;

/// <summary>The fact find routes (docs/features/fact-finds.md §8), with the document of its §8.1.</summary>
internal static class FactFindHttp
{
    public const string MePath = "/users/me/fact-find";
    public const string StaleRowVersion = "AAAAAAAAAAE=";

    public const string Note = "Single, no dependants. Works full time.";
    public const string Needs = "Wants the savings invested for the long term.";
    public const string Experience = "Has had a growth fund in a KiwiSaver scheme since 2012.";
    public const string GoalName = "Retire at 65";

    public static readonly string[] AllMissing = ["FinancialSituation", "Needs", "Goals"];

    public static string Path(Guid customerId) => $"/users/customers/{customerId}/fact-find";

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        AccountHttp.Send(method, path, accessToken, body);

    public static async Task<JsonElement> GetAsync(string accessToken, Guid customerId) =>
        await ReadAsync(await Send(HttpMethod.Get, Path(customerId), accessToken));

    public static string? RowVersionOf(JsonElement item) => item.GetProperty("rowVersion").GetString();

    public static string[] Missing(JsonElement item) =>
        item.GetProperty("missing").EnumerateArray().Select(entry => entry.GetString()!).ToArray();

    public static (string? Currency, decimal Income, decimal Spending, decimal Assets, decimal Debts)[] Totals(JsonElement item) =>
        item.GetProperty("totals").EnumerateArray()
            .Select(row => (
                row.GetProperty("currency").GetString(),
                row.GetProperty("income").GetDecimal(),
                row.GetProperty("spending").GetDecimal(),
                row.GetProperty("assets").GetDecimal(),
                row.GetProperty("debts").GetDecimal()))
            .ToArray();

    /// <summary>R24: what the reads of a Customer with no fact find share.</summary>
    public static void ShouldHoldNothing(JsonElement item)
    {
        foreach (var field in new[] { "version", "situation", "needs", "experience", "goals", "updatedAt" })
        {
            item.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        Missing(item).ShouldBe(AllMissing);
        item.GetProperty("totals").GetArrayLength().ShouldBe(0);
    }

    /// <summary>R24: the staff item of a Customer with no fact find.</summary>
    public static void ShouldBeEmptyItem(JsonElement item)
    {
        ShouldHoldNothing(item);
        item.GetProperty("updatedBy").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("rowVersion").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }
}
