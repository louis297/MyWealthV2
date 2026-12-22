using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>The routes of docs/features/risk-profiles.md §8, with the answers and the bodies of its §1.1 and §8.1.</summary>
internal static class RiskProfileHttp
{
    public const string MePath = "/users/me/risk-profile";

    /// <summary>The day the answers of these tests were given.</summary>
    public const string Day = "2026-12-20";

    /// <summary>§1.1: 19 and Growth on the starting questionnaire, with no ceiling.</summary>
    public static readonly int[] Riley = [4, 4, 4, 4, 2, 3, 2, 4, 3, 3];

    /// <summary>§1.1: 21 and Growth, lowered to the ceiling Conservative of question 8.</summary>
    public static readonly int[] Kiri = [4, 4, 4, 4, 3, 3, 2, 2, 2, 2];

    public static string QuestionnairePath(Guid tenantId) => $"/tenants/{tenantId}/risk-questionnaire";

    public static string VersionPath(Guid tenantId, int number) => $"{QuestionnairePath(tenantId)}/versions/{number}";

    public static string PreviewPath(Guid tenantId) => $"{QuestionnairePath(tenantId)}/preview";

    public static string Path(Guid customerId) => $"/users/customers/{customerId}/risk-profile";

    public static string AssessmentsPath(Guid customerId) => $"{Path(customerId)}/assessments";

    public static string AssessmentPath(Guid customerId, Guid assessmentId) => $"{AssessmentsPath(customerId)}/{assessmentId}";

    public static string WithdrawPath(Guid customerId, Guid assessmentId) => $"{AssessmentPath(customerId, assessmentId)}/withdraw";

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        AccountHttp.Send(method, path, accessToken, body);

    public static async Task<JsonElement> GetAsync(string accessToken, string path) =>
        await ReadAsync(await Send(HttpMethod.Get, path, accessToken));

    /// <summary>The write of §8.1, whole: four profiles, a tolerance and a capacity question.</summary>
    public static JsonObject QuestionnaireBody(int? replaces = 1) => new()
    {
        ["name"] = "Risk questionnaire 2027",
        ["profiles"] = new JsonArray(
            Profile("Defensive", 0, "Wants the value of the money to stay steady, and accepts low growth for that."),
            Profile("Balanced", 3, "Accepts some falls in value for moderate growth over time."),
            Profile("Growth", 6),
            Profile("Aggressive", null)),
        ["questions"] = new JsonArray(
            new JsonObject
            {
                ["kind"] = "Tolerance",
                ["text"] = "What matters most to you for this money?",
                ["answers"] = new JsonArray(
                    new JsonObject { ["text"] = "That its value does not go down", ["score"] = 0 },
                    new JsonObject { ["text"] = "Steady value and growth, about equally", ["score"] = 3 },
                    new JsonObject { ["text"] = "The most growth, however large the ups and downs", ["score"] = 6 })
            },
            new JsonObject
            {
                ["kind"] = "Capacity",
                ["text"] = "When do you expect to start spending most of this money?",
                ["answers"] = new JsonArray(
                    new JsonObject { ["text"] = "Within 5 years", ["ceiling"] = "Defensive" },
                    new JsonObject { ["text"] = "Later", ["ceiling"] = null })
            }),
        ["replaces"] = replaces
    };

    public static JsonObject Profile(string? name, int? scoreFrom, string? description = null) =>
        new() { ["name"] = name, ["description"] = description, ["scoreFrom"] = scoreFrom };

    /// <summary>The answer to question 1, to question 2 and so on, as they are sent.</summary>
    public static JsonArray Answers(params int[] answers) => new(answers
        .Select((answer, index) => (JsonNode)new JsonObject { ["question"] = index + 1, ["answer"] = answer }).ToArray());

    /// <summary>The names of a list of profiles, and the item of a list by its number.</summary>
    public static string?[] Names(JsonElement item) =>
        item.GetProperty("profiles").EnumerateArray().Select(row => row.GetProperty("name").GetString()).ToArray();

    /// <summary>How many versions the Tenant has stored.</summary>
    public static async Task<int> StoredVersionsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.RiskQuestionnaireVersions.IgnoreQueryFilters().CountAsync(row => row.TenantId == tenantId);
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    public static async Task ShouldBeAsync(this Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        var response = await request;
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync());
    }
}
