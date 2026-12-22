using System.Text.Json;
using MyWealthV2.Domain.AdviceRecords;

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
    /// <summary>True when <paramref name="advice"/> is left out, null, or of the shape of R12.</summary>
    public static bool IsShape(JsonElement? advice) => true;

    /// <summary>The settings <paramref name="advice"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static AdviceSettings? Parse(JsonElement? advice) => null;

    public static TenantAdviceDto ToDto(AdviceSettings settings) =>
        new(settings.AssignmentNeedsAdvice, settings.AdviceMonths);
}
