using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.FunctionalTests.PeriodClose;

/// <summary>The routes of period-close §8.</summary>
internal static class PeriodCloseHttp
{
    public const string Route = "/period-close/changes";

    /// <summary>The last final day of the platform clock now (period-close R7).</summary>
    public static DateOnly LastFinalDay() => ValuationRules.LastFinalDay(LedgerDay.Of(DateTimeOffset.UtcNow));

    public static Task<HttpResponseMessage> ChangeAsync(string? accessToken, object body) =>
        AccountHttp.Send(HttpMethod.Post, Route, accessToken, body);

    /// <summary>A change that must be accepted; answers the new record's id.</summary>
    public static async Task<Guid> ChangedAsync(string accessToken, string? closedThrough, string? note = null)
    {
        var response = await ChangeAsync(accessToken, new { closedThrough, note });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>A close through <paramref name="closedThrough"/> by the TenantAdmin of <paramref name="accessToken"/>.</summary>
    public static Task<Guid> CloseAsync(string accessToken, string closedThrough) => ChangedAsync(accessToken, closedThrough);

    /// <summary>A reopening to <paramref name="closedThrough"/> with a note.</summary>
    public static Task<Guid> ReopenAsync(string accessToken, string? closedThrough, string note = "Correct an old entry") =>
        ChangedAsync(accessToken, closedThrough, note);

    public static async Task<JsonElement> ListAsync(string accessToken, string query = "")
    {
        var response = await AccountHttp.Send(HttpMethod.Get, Route + query, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        return JsonDocument.Parse(content).RootElement.Clone();
    }

    public static Task<HttpResponseMessage> GetAsync(string? accessToken, Guid id) =>
        AccountHttp.Send(HttpMethod.Get, $"{Route}/{id}", accessToken);

    /// <summary><c>closedThrough</c> on <c>GET /tenants/by-code/{code}</c>, or null.</summary>
    public static async Task<string?> ClosedThroughAsync(string accessToken, string tenantCode)
    {
        var response = await AccountHttp.Send(HttpMethod.Get, $"/tenants/by-code/{tenantCode}", accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        var value = json.RootElement.GetProperty("closedThrough");
        return value.ValueKind == JsonValueKind.Null ? null : value.GetString();
    }

    /// <summary>The 400 of <paramref name="response"/> under <paramref name="key"/>.</summary>
    public static async Task<string[]> RefusalAsync(HttpResponseMessage response, string key)
    {
        var errors = await Custody.CustodialHttp.ErrorsAsync(response);
        errors.ShouldContainKey(key);
        return errors[key];
    }
}
