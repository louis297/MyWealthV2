using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.GoalProjections;

/// <summary>The routes and the bodies of docs/features/goal-projections.md §8.</summary>
internal static class GoalProjectionHttp
{
    public static string AssumptionsPath(Guid tenantId) => $"/tenants/{tenantId}/projection-assumptions";

    public static string AssumptionsVersionPath(Guid tenantId, int number) => $"{AssumptionsPath(tenantId)}/versions/{number}";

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
