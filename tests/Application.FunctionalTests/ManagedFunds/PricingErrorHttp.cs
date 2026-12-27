using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;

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

    public static string Path(Guid fundId, Guid? errorId = null, string? rest = null) =>
        $"{FundHttp.Path}/{fundId}/pricing-errors{(errorId is { } id ? $"/{id}" : "")}{(rest is null ? "" : $"/{rest}")}";

    public const string Cause = "KORU consolidated 10 for 1 with the ex date 8 June, and the consolidation was entered on 11 June.";

    public const string NoticeText = "On 8 and 9 June one holding of the fund was counted at too high a value.";

    /// <summary>A whole body, with the fields of <paramref name="with"/> added or replaced.</summary>
    public static Dictionary<string, object?> Body(object? with = null, params (DateOnly Date, decimal CorrectNetAssetValue)[] days)
    {
        var body = new Dictionary<string, object?>
        {
            ["cause"] = Cause,
            ["foundOn"] = DateOnly.FromDateTime(DateTime.UtcNow),
            ["noticeText"] = NoticeText,
            ["days"] = days.Select(day => new { date = day.Date, correctNetAssetValue = day.CorrectNetAssetValue }).ToList()
        };
        return FundUnitHttp.With(body, with);
    }

    /// <summary>The two days of the example at the values they should have had.</summary>
    public static Dictionary<string, object?> ExampleBody(object? with = null) => Body(
        with, (PricingErrorWorld.June(8), 1_102_160.00m), (PricingErrorWorld.June(9), 1_121_550.00m));

    public static Task<HttpResponseMessage> PostAsync(string? accessToken, Guid fundId, Dictionary<string, object?> body) =>
        TenantHttp.Send(HttpMethod.Post, Path(fundId), accessToken, body);

    /// <summary>Records a draft and answers its id.</summary>
    public static async Task<Guid> RecordAsync(string accessToken, Guid fundId, Dictionary<string, object?> body) =>
        (await FundHttp.JsonAsync(await PostAsync(accessToken, fundId, body), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    public static Task<JsonElement> ItemAsync(string accessToken, Guid fundId, Guid errorId) => ReadAsync(accessToken, Path(fundId, errorId));

    public static async Task<List<JsonElement>> ListAsync(string accessToken, Guid fundId, string query = "") =>
        (await ReadAsync(accessToken, Path(fundId) + query)).GetProperty("items").EnumerateArray().ToList();

    public static async Task<List<JsonElement>> LinesAsync(string accessToken, Guid fundId, Guid errorId, string query = "") =>
        (await ReadAsync(accessToken, Path(fundId, errorId, "compensation-lines") + query)).GetProperty("items").EnumerateArray().ToList();

    /// <summary>Sends <paramref name="step"/> with the current <c>rowVersion</c> of the error, unless <paramref name="with"/> has
    /// one.</summary>
    public static async Task<HttpResponseMessage> StepAsync(string accessToken, Guid fundId, Guid errorId, string step, object? with = null)
    {
        var body = new Dictionary<string, object?> { ["rowVersion"] = await RowVersionAsync(errorId) };
        return await TenantHttp.Send(
            step == "follow-up" ? HttpMethod.Put : HttpMethod.Post, Path(fundId, errorId, step), accessToken, FundUnitHttp.With(body, with));
    }

    public static async Task<HttpResponseMessage> ChangeAsync(string accessToken, Guid fundId, Guid errorId, Dictionary<string, object?> body)
    {
        body.TryAdd("rowVersion", await RowVersionAsync(errorId));
        return await TenantHttp.Send(HttpMethod.Put, Path(fundId, errorId), accessToken, body);
    }

    /// <summary>Proposed by the first TenantAdmin and approved by the second.</summary>
    public static async Task DecideAsync(FundWorld fund, Guid errorId, string outcome = "Material")
    {
        (await StepAsync(fund.Admin, fund.FundId, errorId, "propose", new { outcome, reason = "Both days are above the threshold." }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StepAsync(fund.SecondAdmin, fund.FundId, errorId, "approve")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<string> RowVersionAsync(Guid errorId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var rowVersion = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().PricingErrors.IgnoreQueryFilters()
            .Where(row => row.PublicId == errorId).Select(row => row.RowVersion).SingleOrDefaultAsync();
        return Convert.ToBase64String(rowVersion ?? [1, 2, 3, 4, 5, 6, 7, 8]);
    }
}
