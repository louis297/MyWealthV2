using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.GoalProjections;

/// <summary>The routes and the bodies of docs/features/goal-projections.md §8.</summary>
internal static class GoalProjectionHttp
{
    public static string AssumptionsPath(Guid tenantId) => $"/tenants/{tenantId}/projection-assumptions";

    public static string AssumptionsVersionPath(Guid tenantId, int number) => $"{AssumptionsPath(tenantId)}/versions/{number}";

    public static string PreviewPath(Guid customerId) => $"/users/customers/{customerId}/goal-projections/preview";

    public static Task<HttpResponseMessage> SendPreviewAsync(string? accessToken, Guid customerId, JsonObject body) =>
        AccountHttp.Send(HttpMethod.Post, PreviewPath(customerId), accessToken, body);

    /// <summary>The item of the preview, asserted 200.</summary>
    public static async Task<JsonElement> PreviewAsync(string accessToken, Guid customerId, JsonObject body) =>
        await AdviceHttp.ReadAsync(await SendPreviewAsync(accessToken, customerId, body));

    /// <summary>The inputs of §1.1: 50,000 of other money, 6,000 a year, the return of Growth and 25 years of spending.</summary>
    public static JsonObject Projection(Guid? goalId, params Guid[] accountIds) => new()
    {
        ["goalId"] = goalId,
        ["currency"] = "NZD",
        ["accountIds"] = new JsonArray(accountIds.Select(id => (JsonNode)id).ToArray()),
        ["otherAmount"] = 50000,
        ["contributionPerYear"] = 6000,
        ["returnProfile"] = "Growth",
        ["spendingYears"] = 25
    };

    /// <summary><paramref name="body"/> with <paramref name="field"/> set to <paramref name="value"/>.</summary>
    public static JsonObject With(this JsonObject body, string field, JsonNode? value)
    {
        body[field] = value;
        return body;
    }

    /// <summary>A day that is <paramref name="years"/> years away, and some days, so that no test turns at midnight.</summary>
    public static string InYears(int years) =>
        DateOnly.FromDateTime(DateTime.UtcNow).AddYears(years).AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static JsonObject Goal(
        string name, string? targetDate, decimal? amount = null, string currency = "NZD", Guid? id = null)
    {
        var goal = FactFindHttp.Goal(name, id);
        goal["targetDate"] = targetDate;
        goal["amount"] = amount is { } needed ? new JsonObject { ["amount"] = needed, ["currency"] = currency } : null;
        return goal;
    }

    /// <summary>Writes a fact find that holds <paramref name="goals"/> and nothing else, and returns their ids.</summary>
    public static async Task<Guid[]> SaveGoalsAsync(string accessToken, Guid customerId, params JsonObject[] goals)
    {
        var rowVersion = FactFindHttp.RowVersionOf(await FactFindHttp.GetAsync(accessToken, customerId));
        var item = await FactFindHttp.SaveAsync(accessToken, customerId, FactFindHttp.GoalsBody(rowVersion, goals));
        return FactFindHttp.GoalsOf(item).Select(goal => goal.Id).ToArray();
    }

    /// <summary>The goal of §1.1, 25 years away and with no amount.</summary>
    public static async Task<Guid> RetireAsync(string accessToken, Guid customerId) =>
        (await SaveGoalsAsync(accessToken, customerId, Goal(FactFindHttp.GoalName, InYears(25)))).Single();

    public static string[] Missing(JsonElement projection) => AdviceHttp.Missing(projection);

    public static (decimal Projected, decimal? Weekly) Figures(JsonElement projection)
    {
        var result = projection.GetProperty("result");
        return (result.GetProperty("projected").GetDecimal(), Decimal(result.GetProperty("weekly")));
    }

    public static decimal? Decimal(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetDecimal();

    /// <summary>The write of §8.1, whole.</summary>
    public static JsonObject AssumptionsBody(int? replaces = 1) => new()
    {
        ["replaces"] = replaces,
        ["basis"] = "Our investment committee's long-term view of March 2027.",
        ["inflationPercent"] = 2,
        ["contributionGrowthPercent"] = 3,
        ["spendingReturnPercent"] = 2.5,
        ["returns"] = new JsonArray(
            Return("Defensive", 1.5m), Return("Conservative", 2.5m), Return("Balanced", 3.25m), Return("Growth", 4m),
            Return("Aggressive", 5m))
    };

    public static JsonObject Return(string? profile, decimal? percent) => new() { ["profile"] = profile, ["percent"] = percent };

    /// <summary>How many versions of the assumptions the Tenant has stored.</summary>
    public static async Task<int> StoredAssumptionsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ProjectionAssumptionsVersions.IgnoreQueryFilters().CountAsync(row => row.TenantId == tenantId);
    }
}
