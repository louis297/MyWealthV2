using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Valuations;

namespace MyWealthV2.Application.FunctionalTests.NetWorth;

/// <summary><c>GET /net-worth/funds-under-management/movement</c> (funds-under-management-report §8).</summary>
internal static class MovementHttp
{
    public const string Route = "/net-worth/funds-under-management/movement";

    public static Task<HttpResponseMessage> Send(string? accessToken, string query = "") =>
        AccountHttp.Send(HttpMethod.Get, Route + query, accessToken);

    /// <summary>The item, asserted 200.</summary>
    public static Task<JsonElement> GetAsync(string accessToken, string query) => ValuationRunHttp.GetAsync(accessToken, Route + query);

    public static Task<JsonElement> GetAsync(string accessToken, DateOnly from, DateOnly to) => GetAsync(accessToken, FundsHttp.Range(from, to));

    public static decimal? Amount(JsonElement item, string name) =>
        item.GetProperty(name).ValueKind == JsonValueKind.Null ? null : item.GetProperty(name).GetDecimal();
}
