using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.DueDiligence;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Tenants;

/// <summary>Due-diligence-screening R46; tenants R26: <c>screening</c> on the tenant item.</summary>
public sealed record TenantScreeningDto(
    string? Connection,
    bool ApprovalWaits,
    int? RepeatDays,
    string? Country,
    string? CountryName);

/// <summary>
/// Due-diligence-screening R6: <c>screening</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read as a JSON
/// value so that every wrong shape is refused at <c>errors.Screening</c>: an object with exactly
/// <c>connection</c> (a text or null), <c>approvalWaits</c> (true or false) and <c>repeatDays</c> (null or 1 to 366).
/// </summary>
public static class ScreeningRule
{
    public const string UnknownMessage = "Unknown screening connection.";

    private static readonly string[] Members = ["connection", "approvalWaits", "repeatDays"];

    /// <summary>True when <paramref name="screening"/> is left out, null, or of the shape of R6.</summary>
    public static bool IsShape(JsonElement? screening) =>
        screening is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The settings <paramref name="screening"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>; an unknown connection is refused at <c>errors.Screening</c>.</summary>
    public static ScreeningSettings? Parse(JsonElement? screening, IScreeningConnections connections)
    {
        if (screening is not { } value || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var (connection, approvalWaits, repeatDays) = Read(value)
                                                      ?? throw Refused(ScreeningSettings.ShapeMessage);
        if (connection is not null && !connections.IsConfigured(connection))
        {
            throw Refused(UnknownMessage);
        }

        return ScreeningSettings.Create(connection, approvalWaits, repeatDays);
    }

    /// <summary>R46: the settings with the country of the connection, null when it is not configured on this host.</summary>
    public static TenantScreeningDto ToDto(ScreeningSettings settings, IScreeningConnections connections)
    {
        var country = connections.Find(settings.Connection)?.Country;
        return new TenantScreeningDto(
            settings.Connection,
            settings.ApprovalWaits,
            settings.RepeatDays,
            country,
            Domain.Instruments.Countries.NameOf(country));
    }

    private static (string? Connection, bool ApprovalWaits, int? RepeatDays)? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = value.EnumerateObject().ToList();
        if (properties.Count != Members.Length
            || Members.Any(member => properties.Count(property =>
                string.Equals(property.Name, member, StringComparison.OrdinalIgnoreCase)) != 1))
        {
            return null;
        }

        var connection = Member(properties, "connection");
        var approvalWaits = Member(properties, "approvalWaits");
        var repeatDays = Member(properties, "repeatDays");
        if (connection.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)
            || approvalWaits.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return null;
        }

        int? days = null;
        if (repeatDays.ValueKind != JsonValueKind.Null)
        {
            if (repeatDays.ValueKind != JsonValueKind.Number || !repeatDays.TryGetInt32(out var parsed)
                || parsed is < 1 or > ScreeningSettings.RepeatDaysMax)
            {
                return null;
            }

            days = parsed;
        }

        return (connection.ValueKind == JsonValueKind.String ? connection.GetString() : null, approvalWaits.GetBoolean(), days);
    }

    private static JsonElement Member(IEnumerable<JsonProperty> properties, string name) =>
        properties.Single(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Value;

    private static ValidationException Refused(string message) =>
        new([new ValidationFailure("Screening", message)]);
}
