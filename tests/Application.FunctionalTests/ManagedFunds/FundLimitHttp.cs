using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The routes of the limits of a managed fund (docs/features/fund-limits.md §8).</summary>
internal static class FundLimitHttp
{
    public static string LimitChecksPath(Guid fundId, string rest = "") => $"{FundHttp.Path}/{fundId}/limit-checks{rest}";

    public static string BreachesPath(Guid fundId, Guid? breachId = null, string rest = "") =>
        $"{FundHttp.Path}/{fundId}/limit-breaches{(breachId is null ? "" : $"/{breachId}")}{rest}";

    public static Task<HttpResponseMessage> GetAsync(string? accessToken, string path) => TenantHttp.Send(HttpMethod.Get, path, accessToken);

    public static Task<HttpResponseMessage> PostAsync(string? accessToken, string path, Dictionary<string, object?> body) =>
        TenantHttp.Send(HttpMethod.Post, path, accessToken, body);
}
