using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The tax settings and the income of a managed fund, by their routes (docs/features/fund-income.md §8).</summary>
internal static class FundIncomeHttp
{
    public static string SettingsPath(Guid fundId) => $"{FundHttp.Path}/{fundId}/tax-settings";

    public static Task<HttpResponseMessage> PostAsync(string? accessToken, Guid fundId, DateOnly? multiRatePieFrom) =>
        TenantHttp.Send(HttpMethod.Post, SettingsPath(fundId), accessToken, new { multiRatePieFrom });

    public static Task<HttpResponseMessage> PutAsync(string? accessToken, Guid fundId, DateOnly? multiRatePieFrom, string? rowVersion) =>
        TenantHttp.Send(HttpMethod.Put, SettingsPath(fundId), accessToken, new { multiRatePieFrom, rowVersion });

    public static Task<HttpResponseMessage> DeleteAsync(string? accessToken, Guid fundId) =>
        TenantHttp.Send(HttpMethod.Delete, SettingsPath(fundId), accessToken);

    /// <summary>States the settings by the route.</summary>
    public static async Task<Guid> StateAsync(string accessToken, Guid fundId, DateOnly multiRatePieFrom) =>
        await FundChargeHttp.CreatedAsync(await PostAsync(accessToken, fundId, multiRatePieFrom));

    /// <summary>Moves the day of the settings, as time does.</summary>
    public static async Task MoveAsync(Guid settingsId, DateOnly multiRatePieFrom)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [FundTaxSettings] SET [MultiRatePieFrom] = {multiRatePieFrom} WHERE [PublicId] = {settingsId}");
    }
}
