using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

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
    public static bool IsShape(JsonElement? identityChecks) =>
        identityChecks is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The setting <paramref name="identityChecks"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>; an unknown connection is refused at <c>errors.IdentityChecks</c>.</summary>
    public static IdentityCheckSetting? Parse(JsonElement? identityChecks, IIdentityCheckConnections connections)
    {
        if (identityChecks is not { } value || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var setting = Read(value) ?? throw Refused(Tenant.IdentityChecksShapeMessage);
        if (setting.Connection is not null && !connections.IsConfigured(setting.Connection))
        {
            throw Refused(UnknownMessage);
        }

        return setting;
    }

    /// <summary>R35: the connection with its country, null when it is not configured on this host.</summary>
    public static TenantIdentityChecksDto ToDto(string? connection, IIdentityCheckConnections connections)
    {
        var country = connections.Find(connection)?.Country;
        return new TenantIdentityChecksDto(connection, country, Domain.Instruments.Countries.NameOf(country));
    }

    private static IdentityCheckSetting? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = value.EnumerateObject().ToList();
        if (properties.Count != 1 || !string.Equals(properties[0].Name, "connection", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var connection = properties[0].Value;
        return connection.ValueKind switch
        {
            JsonValueKind.Null => new IdentityCheckSetting(null),
            // A text that is no connection name is a connection that is not configured, as for the screening.
            JsonValueKind.String => new IdentityCheckSetting(connection.GetString()),
            _ => null
        };
    }

    private static ValidationException Refused(string message) =>
        new([new ValidationFailure("IdentityChecks", message)]);
}
