using System.Text.Json;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Application.Tenants;

/// <summary>Due-diligence-file-and-register R11: <c>recordKeeping</c> on the tenant item.</summary>
public sealed record TenantRecordKeepingDto(int RetentionYears, int ReviewOverdueDays);

/// <summary>
/// Due-diligence-file-and-register R11: <c>recordKeeping</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read
/// as a JSON value so that every wrong shape is refused at <c>errors.RecordKeeping</c>: an object with exactly
/// <c>retentionYears</c> and <c>reviewOverdueDays</c>, whole numbers within their limits. The members are read without
/// regard to case, as every field of those writes.
/// </summary>
public static class RecordKeepingRule
{
    private static readonly string[] Members = ["retentionYears", "reviewOverdueDays"];

    /// <summary>True when <paramref name="recordKeeping"/> is left out, null, or of the shape of R11.</summary>
    public static bool IsShape(JsonElement? recordKeeping) =>
        recordKeeping is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The settings <paramref name="recordKeeping"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static RecordKeepingSettings? Parse(JsonElement? recordKeeping) =>
        recordKeeping is { ValueKind: not JsonValueKind.Null } value && Read(value) is { } settings ? settings : null;

    public static TenantRecordKeepingDto ToDto(RecordKeepingSettings settings) =>
        new(settings.RetentionYears, settings.ReviewOverdueDays);

    private static RecordKeepingSettings? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = value.EnumerateObject().ToList();
        if (properties.Count != Members.Length
            || Members.Any(name => properties.Count(property =>
                string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) != 1))
        {
            return null;
        }

        int? Whole(string name)
        {
            var member = properties.Single(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
            return member.ValueKind == JsonValueKind.Number && member.TryGetInt32(out var number) ? number : null;
        }

        if (Whole("retentionYears") is not { } years || Whole("reviewOverdueDays") is not { } days)
        {
            return null;
        }

        try
        {
            return RecordKeepingSettings.Create(years, days);
        }
        catch (DomainException)
        {
            return null;
        }
    }
}
