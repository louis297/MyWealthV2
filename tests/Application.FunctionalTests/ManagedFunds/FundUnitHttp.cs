using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The unit of a managed fund and its pricing settings, by their routes (docs/features/fund-units.md §8).</summary>
internal static class FundUnitHttp
{
    public static readonly string[] MondayToFriday = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];

    public static string Path(Guid fundId) => $"{FundHttp.Path}/{fundId}/unit";

    public static string SettingsPath(Guid fundId, Guid? settingsId = null) =>
        $"{FundHttp.Path}/{fundId}/unit-pricing-settings{(settingsId is { } id ? $"/{id}" : "")}";

    /// <summary>The three fields a set-up always carries, with those of <paramref name="with"/> added or replaced.</summary>
    public static Dictionary<string, object?> Body(string? rowVersion, object? with = null)
    {
        var body = new Dictionary<string, object?> { ["symbol"] = "NBF", ["launchPrice"] = 1.0000m, ["rowVersion"] = rowVersion };
        return With(body, with);
    }

    /// <summary>A whole row of pricing settings, with the fields of <paramref name="with"/> added or replaced.</summary>
    public static Dictionary<string, object?> SettingsBody(DateOnly? effectiveFrom, object? with = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["effectiveFrom"] = effectiveFrom,
            ["pricingWeekdays"] = MondayToFriday,
            ["priceDecimals"] = 4,
            ["unitDecimals"] = 4,
            ["priceMoveLimitPercent"] = 3.00m,
            ["cutOffTime"] = "02:00",
            ["minimumApplicationAmount"] = 0m,
            ["minimumHoldingUnits"] = 0m
        };
        return With(body, with);
    }

    /// <summary>Sets the units of the fund up with its current <c>rowVersion</c>.</summary>
    public static async Task<HttpResponseMessage> PostAsync(string accessToken, Guid fundId, object? with = null) =>
        await TenantHttp.Send(
            HttpMethod.Post, Path(fundId), accessToken, Body(await FundHttp.RowVersionAsync(accessToken, fundId), with));

    /// <summary>The PublicId of the unit Instrument.</summary>
    public static async Task<Guid> SetUpAsync(string accessToken, Guid fundId, object? with = null) =>
        (await FundHttp.JsonAsync(await PostAsync(accessToken, fundId, with), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    public static Task<HttpResponseMessage> PostSettingsAsync(string accessToken, Guid fundId, DateOnly? effectiveFrom, object? with = null) =>
        TenantHttp.Send(HttpMethod.Post, SettingsPath(fundId), accessToken, SettingsBody(effectiveFrom, with));

    public static async Task<Guid> AddSettingsAsync(string accessToken, Guid fundId, DateOnly effectiveFrom, object? with = null) =>
        (await FundHttp.JsonAsync(await PostSettingsAsync(accessToken, fundId, effectiveFrom, with), HttpStatusCode.Created))
        .GetProperty("id").GetGuid();

    public static async Task<List<JsonElement>> SettingsAsync(string accessToken, Guid fundId) =>
        (await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, SettingsPath(fundId), accessToken), HttpStatusCode.OK))
        .GetProperty("items").EnumerateArray().ToList();

    /// <summary>One of the five writes on a held price: <c>release</c>, <c>stated-value</c>, <c>stated-value/approve</c>,
    /// <c>stated-value/withdraw</c> or <c>pass</c>, with the current <c>rowVersion</c> of the record of the day when the body
    /// carries none.</summary>
    public static async Task<HttpResponseMessage> DecideAsync(
        string? accessToken, Guid fundId, DateOnly day, string action, object? with = null)
    {
        var record = (await FundUnitDb.PricesAsync(fundId)).SingleOrDefault(row => row.Date == day);
        var body = new Dictionary<string, object?> { ["rowVersion"] = Convert.ToBase64String(record?.RowVersion ?? [1, 2, 3, 4, 5, 6, 7, 8]) };
        return await TenantHttp.Send(HttpMethod.Post, PricePath(fundId, day, action), accessToken, With(body, with));
    }

    public static string PricePath(Guid fundId, DateOnly day, string? action = null) =>
        $"{FundHttp.Path}/{fundId}/unit-prices/{day:yyyy-MM-dd}{(action is null ? "" : $"/{action}")}";

    private static Dictionary<string, object?> With(Dictionary<string, object?> body, object? with)
    {
        foreach (var field in with?.GetType().GetProperties() ?? [])
        {
            body[field.Name] = field.GetValue(with);
        }

        return body;
    }
}
