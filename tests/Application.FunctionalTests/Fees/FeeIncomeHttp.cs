using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Valuations;

namespace MyWealthV2.Application.FunctionalTests.Fees;

/// <summary><c>GET /fees/income</c> (fee-income-report §8).</summary>
internal static class FeeIncomeHttp
{
    public const string Route = "/fees/income";

    public static string Range(DateOnly from, DateOnly to) => $"?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    public static Task<HttpResponseMessage> Send(string? accessToken, string query = "") =>
        AccountHttp.Send(HttpMethod.Get, Route + query, accessToken);

    /// <summary>The item, asserted 200.</summary>
    public static Task<JsonElement> GetAsync(string accessToken, string query) => ValuationRunHttp.GetAsync(accessToken, Route + query);

    public static Task<JsonElement> GetAsync(string accessToken, DateOnly from, DateOnly to) => GetAsync(accessToken, Range(from, to));

    public static decimal? Amount(JsonElement item, string name) =>
        item.GetProperty(name).ValueKind == JsonValueKind.Null ? null : item.GetProperty(name).GetDecimal();
}
