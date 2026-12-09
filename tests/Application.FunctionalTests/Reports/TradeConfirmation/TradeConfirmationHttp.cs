using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>Calls of the Trade Confirmation tests (trade-confirmation §10).</summary>
internal static class TradeConfirmationHttp
{
    public static readonly Guid ReportId = Guid.Parse("6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88");

    public const string Code = "customer-trade-confirmation";

    /// <summary>A SystemAdmin grants the Trade Confirmation to the Tenant.</summary>
    public static Task GrantAsync(Guid tenantId) => BatchHttp.GrantAsync(tenantId, ReportId);

    /// <summary>A TenantAdmin turns the Trade Confirmation on or off for the Customer.</summary>
    public static Task TurnAsync(string token, Guid customerId, bool enabled) => BatchHttp.TurnAsync(token, customerId, ReportId, enabled);

    public static async Task<List<string>> CatalogCodesAsync(string token)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, "/reports", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray().Select(item => item.GetProperty("code").GetString()!).ToList();
    }
}
