using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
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

    /// <summary>Advice-records R41: the staff read of one version.</summary>
    public static string VersionPath(Guid customerId, int number) => $"{Path(customerId)}/versions/{number}";

    public static string MyVersionPath(int number) => $"{MePath}/versions/{number}";

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        AccountHttp.Send(method, path, accessToken, body);

    public static async Task<JsonElement> GetAsync(string accessToken, Guid customerId) =>
        await ReadAsync(await Send(HttpMethod.Get, Path(customerId), accessToken));

    /// <summary>R27: the caller's own item.</summary>
    public static async Task<JsonElement> GetMineAsync(string accessToken) =>
        await ReadAsync(await Send(HttpMethod.Get, MePath, accessToken));

    /// <summary>The write of §8.1 with every part, for a Customer with no fact find.</summary>
    public static JsonObject FullBody(string? rowVersion = null) => new()
    {
        ["situation"] = new JsonObject
        {
            ["statedOn"] = "2026-12-20",
            ["lines"] = new JsonArray(
                Line("Income", "Salary", 95000),
                Line("Spending", "Living costs and mortgage payments", 71000),
                Line("Asset", "Home", 900000),
                Line("Asset", "Savings at the bank", 50000),
                Line("Debt", "Mortgage", 420000)),
            ["savingsPerYear"] = new JsonObject { ["amount"] = 6000, ["currency"] = "NZD" },
            ["note"] = Note
        },
        ["needs"] = new JsonObject { ["statedOn"] = "2026-12-21", ["text"] = Needs },
        ["experience"] = new JsonObject { ["statedOn"] = "2026-12-20", ["text"] = Experience },
        ["goals"] = new JsonObject
        {
            ["statedOn"] = "2026-12-21",
            ["items"] = new JsonArray(
                Goal(GoalName),
                new JsonObject
                {
                    ["name"] = "Help with a first home for a niece",
                    ["amount"] = new JsonObject { ["amount"] = 40000, ["currency"] = "NZD" },
                    ["targetDate"] = "2034-01-01",
                    ["importance"] = "NiceToHave"
                })
        },
        ["rowVersion"] = rowVersion
    };

    public static JsonObject Line(string kind, string name, decimal amount, string currency = "NZD") =>
        new() { ["kind"] = kind, ["name"] = name, ["amount"] = amount, ["currency"] = currency };

    public static JsonObject Goal(string name, Guid? id = null)
    {
        var goal = new JsonObject
        {
            ["name"] = name, ["amount"] = null, ["targetDate"] = "2051-06-30", ["importance"] = "Essential"
        };
        if (id is { } stored)
        {
            goal["id"] = stored;
        }

        return goal;
    }

    /// <summary>A write that holds the goals only.</summary>
    public static JsonObject GoalsBody(string? rowVersion, params JsonObject[] goals) => new()
    {
        ["goals"] = new JsonObject { ["statedOn"] = "2026-12-21", ["items"] = new JsonArray([.. goals]) },
        ["rowVersion"] = rowVersion
    };

    public static Task<HttpResponseMessage> PutAsync(string? accessToken, Guid customerId, JsonObject body) =>
        Send(HttpMethod.Put, Path(customerId), accessToken, body);

    /// <summary>Writes <paramref name="body"/> and returns the item the read gives after it.</summary>
    public static async Task<JsonElement> SaveAsync(string accessToken, Guid customerId, JsonObject body)
    {
        var response = await PutAsync(accessToken, customerId, body);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var item = await GetAsync(accessToken, customerId);
        item.GetProperty("version").ValueKind.ShouldBe(JsonValueKind.Number, "a write leaves a stored fact find");
        return item;
    }

    public static (Guid Id, string Name)[] GoalsOf(JsonElement item) =>
        item.GetProperty("goals").GetProperty("items").EnumerateArray()
            .Select(goal => (goal.GetProperty("id").GetGuid(), goal.GetProperty("name").GetString()!))
            .ToArray();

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

    /// <summary>Advice-records R41: the versions of the fact find, as the read orders them.</summary>
    public static (int Number, DateTimeOffset? KeptAt)[] Versions(JsonElement item) =>
        item.GetProperty("versions").EnumerateArray()
            .Select(row => (
                row.GetProperty("number").GetInt32(),
                row.GetProperty("keptAt").ValueKind == JsonValueKind.Null ? (DateTimeOffset?)null : row.GetProperty("keptAt").GetDateTimeOffset()))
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
        item.GetProperty("kept").GetBoolean().ShouldBeFalse();
        Versions(item).ShouldBeEmpty();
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
