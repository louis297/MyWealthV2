using System.Text.Json;
using MyWealthV2.Domain.Disclosure;

namespace MyWealthV2.Application.Tenants;

/// <summary>Advice-disclosure R30: <c>disclosure</c> on the tenant item.</summary>
public sealed record TenantDisclosureDto(bool AdviceNeedsDisclosure);

/// <summary>
/// Advice-disclosure R30: <c>disclosure</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read as a JSON value so that
/// every wrong shape is refused at <c>errors.Disclosure</c>: an object with exactly <c>adviceNeedsDisclosure</c>, true or
/// false. The member is read without regard to case, as every field of those writes.
/// </summary>
public static class DisclosureRule
{
    private const string Member = "adviceNeedsDisclosure";

    /// <summary>True when <paramref name="disclosure"/> is left out, null, or of the shape of R30.</summary>
    public static bool IsShape(JsonElement? disclosure) =>
        disclosure is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The setting <paramref name="disclosure"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static DisclosureSettings? Parse(JsonElement? disclosure) =>
        disclosure is { ValueKind: not JsonValueKind.Null } value ? Read(value) : null;

    public static TenantDisclosureDto ToDto(DisclosureSettings settings) => new(settings.AdviceNeedsDisclosure);

    private static DisclosureSettings? Read(JsonElement value) =>
        value.ValueKind == JsonValueKind.Object
        && value.EnumerateObject().ToList() is [var only]
        && string.Equals(only.Name, Member, StringComparison.OrdinalIgnoreCase)
        && only.Value.ValueKind is (JsonValueKind.True or JsonValueKind.False)
            ? new DisclosureSettings(only.Value.GetBoolean())
            : null;
}
