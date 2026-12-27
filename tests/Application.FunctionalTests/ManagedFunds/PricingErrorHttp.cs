using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The price checks and the pricing errors of a fund, by their routes (docs/features/fund-pricing-errors.md §8).</summary>
internal static class PricingErrorHttp
{
    public static string ChecksPath(Guid fundId, DateOnly from, DateOnly to) => ChecksPath(fundId, $"?from={Text(from)}&to={Text(to)}");

    public static string ChecksPath(Guid fundId, string rest = "") => $"{FundHttp.Path}/{fundId}/unit-price-checks{rest}";

    public static async Task<List<JsonElement>> ChecksAsync(string accessToken, Guid fundId, DateOnly from, DateOnly to) =>
        (await ReadAsync(accessToken, ChecksPath(fundId, from, to))).GetProperty("items").EnumerateArray().ToList();

    public static Task<JsonElement> CheckAsync(string accessToken, Guid fundId, DateOnly day) =>
        ReadAsync(accessToken, ChecksPath(fundId, "/" + Text(day)));

    public static async Task<JsonElement> ReadAsync(string accessToken, string path) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, accessToken), HttpStatusCode.OK);

    public static string Text(DateOnly day) => day.ToString("yyyy-MM-dd");

    public static List<string> Fields(JsonElement item) => item.EnumerateObject().Select(field => field.Name).ToList();

    /// <summary>The number of a field; null when it is null.</summary>
    public static decimal? Number(JsonElement item, string field) =>
        item.GetProperty(field) is { ValueKind: not JsonValueKind.Null } value ? value.GetDecimal() : null;

    /// <summary>The truth of a field; null when it is null.</summary>
    public static bool? Flag(JsonElement item, string field) =>
        item.GetProperty(field) is { ValueKind: not JsonValueKind.Null } value ? value.GetBoolean() : null;
}
