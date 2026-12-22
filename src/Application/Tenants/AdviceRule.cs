using System.Text.Json;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Application.Tenants;

/// <summary>Advice-assignments R12, tenants R33: <c>advice</c> on the tenant item.</summary>
public sealed record TenantAdviceDto(bool AssignmentNeedsAdvice, int AdviceMonths);

/// <summary>
/// Advice-assignments R12: <c>advice</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read as a JSON value so that
/// every wrong shape is refused at <c>errors.Advice</c>: an object with exactly <c>assignmentNeedsAdvice</c>, true or false,
/// and <c>adviceMonths</c>, a whole number within its limits. The members are read without regard to case, as every field of
/// those writes.
/// </summary>
public static class AdviceRule
{
    private static readonly string[] Members = ["assignmentNeedsAdvice", "adviceMonths"];

    /// <summary>True when <paramref name="advice"/> is left out, null, or of the shape of R12.</summary>
    public static bool IsShape(JsonElement? advice) =>
        advice is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The settings <paramref name="advice"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static AdviceSettings? Parse(JsonElement? advice) =>
        advice is { ValueKind: not JsonValueKind.Null } value ? Read(value) : null;

    public static TenantAdviceDto ToDto(AdviceSettings settings) =>
        new(settings.AssignmentNeedsAdvice, settings.AdviceMonths);

    private static AdviceSettings? Read(JsonElement value)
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

        var needsAdvice = Member("assignmentNeedsAdvice");
        var months = Member("adviceMonths");
        if (needsAdvice.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || months.ValueKind != JsonValueKind.Number
            || !months.TryGetInt32(out var number))
        {
            return null;
        }

        try
        {
            return AdviceSettings.Create(needsAdvice.GetBoolean(), number);
        }
        catch (DomainException)
        {
            return null;
        }

        JsonElement Member(string name) =>
            properties.Single(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
    }
}
