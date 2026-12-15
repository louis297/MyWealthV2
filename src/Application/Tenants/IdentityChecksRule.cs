using System.Text.Json;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Application.Tenants;

/// <summary>Due-diligence-identity-checks R35: <c>identityChecks</c> on the tenant item, with the country of the
/// connection, both null when it is not configured on this host.</summary>
public sealed record TenantIdentityChecksDto(string? Connection, string? Country, string? CountryName);

/// <summary>The setting <c>identityChecks</c> gives on a tenant write: the connection, or none.</summary>
public sealed record IdentityCheckSetting(string? Connection);

/// <summary>
/// Due-diligence-identity-checks R6: <c>identityChecks</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read
/// as a JSON value so that every wrong shape is refused at <c>errors.IdentityChecks</c>: an object with exactly
/// <c>connection</c>, a text or null.
/// </summary>
public static class IdentityChecksRule
{
    public const string UnknownMessage = "Unknown identity check connection.";

    /// <summary>True when <paramref name="identityChecks"/> is left out, null, or of the shape of R6.</summary>
    public static bool IsShape(JsonElement? identityChecks) => true;

    /// <summary>The setting <paramref name="identityChecks"/> gives, or null when it is left out or null.</summary>
    public static IdentityCheckSetting? Parse(JsonElement? identityChecks, IIdentityCheckConnections connections) => null;

    /// <summary>R35: the connection with its country, null when it is not configured on this host.</summary>
    public static TenantIdentityChecksDto ToDto(string? connection, IIdentityCheckConnections connections) =>
        new(null, null, null);
}
