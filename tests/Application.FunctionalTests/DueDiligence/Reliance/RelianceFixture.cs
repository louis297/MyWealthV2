using System.Text.Json;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance §9.1: the routes of <c>/reliance-arrangements</c>, and arrangements made over them.</summary>
internal static class RelianceFixture
{
    public const string ArrangementsPath = "/reliance-arrangements";

    public const string Kauri = "Kauri Wealth Limited";

    public const string Harbour = "Harbour Trustees Limited";

    public const string InwardNote =
        "Kauri is on the Financial Service Providers Register. Its letter confirms that it keeps identity records for five years.";

    public static string ItemPath(Guid id) => $"{ArrangementsPath}/{id}";

    public static string EndPath(Guid id) => $"{ArrangementsPath}/{id}/end";

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        DueDiligenceHttp.Send(method, path, accessToken, body);

    /// <summary>§1.1: Kauri Wealth Limited, inward, as a reporting entity.</summary>
    public static Dictionary<string, object?> Body(
        string direction = "Inward",
        string basis = "ReportingEntity",
        string firmName = Kauri,
        string country = "NZ") => new()
    {
        ["direction"] = direction,
        ["basis"] = basis,
        ["firmName"] = firmName,
        ["country"] = country,
        ["registration"] = "FSP000000",
        ["agreedOn"] = "2026-03-01",
        ["note"] = direction == "Inward" ? InwardNote : null
    };

    /// <summary>Creates an arrangement as <paramref name="accessToken"/>, a holder of the compliance permissions, and
    /// returns its id.</summary>
    public static async Task<Guid> ArrangementAsync(
        string accessToken,
        RelianceDirection direction = RelianceDirection.Inward,
        RelianceBasis basis = RelianceBasis.ReportingEntity,
        string? firmName = null) =>
        await EvidenceHttp.CreatedIdAsync(await Send(HttpMethod.Post, ArrangementsPath, accessToken, Body(
            direction.ToString(), basis.ToString(), firmName ?? (direction == RelianceDirection.Inward ? Kauri : Harbour),
            basis == RelianceBasis.OverseasEquivalent ? "AU" : "NZ")));

    public static async Task<JsonElement> GetAsync(string accessToken, Guid id) =>
        await EvidenceHttp.ReadAsync(await Send(HttpMethod.Get, ItemPath(id), accessToken));

    public static async Task<JsonElement> ListAsync(string accessToken, string query = "") =>
        await EvidenceHttp.ReadAsync(await Send(HttpMethod.Get, ArrangementsPath + query, accessToken));

    public static string[] FirmNames(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("firmName").GetString()!).ToArray();

    /// <summary>A ComplianceOfficer of <paramref name="tenant"/> and a token for the person.</summary>
    public static async Task<(User Officer, string Token)> OfficerAsync(Tenant tenant, string name = "Morgan Reid")
    {
        var officer = await TestApp.CreatePersonAsync(
            UserRole.ComplianceOfficer, name, $"officer-{Guid.NewGuid():N}@{tenant.Code}.example", "Password1!", tenant.Id);
        return (officer, (await TestApp.IssueAccessTokenAsync(officer)).AccessToken);
    }
}
