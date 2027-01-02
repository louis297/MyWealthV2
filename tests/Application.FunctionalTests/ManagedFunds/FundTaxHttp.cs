using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The tax of a managed fund by its routes (docs/features/fund-tax.md §8).</summary>
internal static class FundTaxHttp
{
    public static string AttributionsPath(Guid fundId, string rest = "") => $"{FundHttp.Path}/{fundId}/attributions{rest}";

    public static string QuartersPath(Guid fundId, string rest = "") => $"{FundHttp.Path}/{fundId}/tax-quarters{rest}";

    public static string LinesPath(Guid fundId, Guid quarterId, string query = "") => QuartersPath(fundId, $"/{quarterId}/lines{query}");

    /// <summary>The tax years of a fund (docs/features/fund-tax-statements.md §8).</summary>
    public static string YearsPath(Guid fundId, string rest = "") => $"{FundHttp.Path}/{fundId}/tax-years{rest}";

    public static Task<HttpResponseMessage> ReleaseAsync(string? token, Guid fundId, Guid quarterId, object body) =>
        TenantHttp.Send(HttpMethod.Post, QuartersPath(fundId, $"/{quarterId}/release"), token, body);

    /// <summary>Records a line of the bank as a payment of the tax of the fund (R29).</summary>
    public static Task<HttpResponseMessage> PayAsync(string? token, Guid fundId, object body) =>
        TenantHttp.Send(HttpMethod.Post, $"{FundHttp.Path}/{fundId}/tax-payments", token, body);

    public static Task<JsonElement> QuarterAsync(string token, Guid fundId, Guid quarterId) =>
        FundChargeHttp.GetAsync(token, QuartersPath(fundId, $"/{quarterId}"));

    public static async Task<List<JsonElement>> LinesAsync(string token, Guid fundId, Guid quarterId, string query = "") =>
        Items(await FundChargeHttp.GetAsync(token, LinesPath(fundId, quarterId, query)));

    public static List<JsonElement> Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToList();

    public static List<string> Fields(JsonElement item) => item.EnumerateObject().Select(field => field.Name).ToList();

    public static decimal? Number(JsonElement item, string field) =>
        item.GetProperty(field) is { ValueKind: JsonValueKind.Number } value ? value.GetDecimal() : null;
}
