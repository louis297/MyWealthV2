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

    /// <summary>The recorded breach of §1.1, from the first day of a fund that starts today or later.</summary>
    public static Dictionary<string, object?> RecordBody(DateOnly firstDay, object? with = null) => FundUnitHttp.With(
        new Dictionary<string, object?>
        {
            ["group"] = "PieRequirement",
            ["title"] = "Shareholding in KORU Limited above 20%",
            ["description"] = "The share register shows 21%.",
            ["firstDay"] = firstDay
        },
        with);

    public static async Task<Guid> RecordAsync(string accessToken, Guid fundId, DateOnly firstDay, object? with = null) =>
        (await FundHttp.JsonAsync(await PostAsync(accessToken, BreachesPath(fundId), RecordBody(firstDay, with)), HttpStatusCode.Created))
        .GetProperty("id").GetGuid();

    public static async Task<JsonElement> BreachAsync(string accessToken, Guid fundId, Guid breachId) =>
        await FundHttp.JsonAsync(await GetAsync(accessToken, BreachesPath(fundId, breachId)), HttpStatusCode.OK);

    /// <summary>Ends or withdraws a breach with its current <c>rowVersion</c>.</summary>
    public static async Task<HttpResponseMessage> EndOrWithdrawAsync(string accessToken, Guid fundId, Guid breachId, string step, object with) =>
        await PostAsync(accessToken, BreachesPath(fundId, breachId, $"/{step}"), FundUnitHttp.With(
            new Dictionary<string, object?> { ["rowVersion"] = FundHttp.Text(await BreachAsync(accessToken, fundId, breachId), "rowVersion") }, with));

    /// <summary>The assessment of §1.1.</summary>
    public static Dictionary<string, object?> AssessBody(DateOnly awareOn, object? with = null) => FundUnitHttp.With(
        new Dictionary<string, object?>
        {
            ["outcome"] = "Material",
            ["awareOn"] = awareOn,
            ["cause"] = "KORU rose by 3.5% in four days.",
            ["reason"] = "The fund was above its range for Australasian equities for four days.",
            ["correctionSteps"] = "2,000 KORU shares were sold on 12 May.",
            ["preventionSteps"] = null,
            ["timeframe"] = null,
            ["reportedOn"] = null
        },
        with);

    public static async Task<Guid> AssessAsync(string accessToken, Guid fundId, Guid breachId, DateOnly awareOn, object? with = null) =>
        (await FundHttp.JsonAsync(
            await PostAsync(accessToken, BreachesPath(fundId, breachId, "/assessments"), AssessBody(awareOn, with)), HttpStatusCode.Created))
        .GetProperty("id").GetGuid();
}
