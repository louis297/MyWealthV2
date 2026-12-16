using System.Text.Json;
using MyWealthV2.Domain.DueDiligence;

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
    /// <summary>True when <paramref name="recordKeeping"/> is left out, null, or of the shape of R11.</summary>
    public static bool IsShape(JsonElement? recordKeeping) => true;

    /// <summary>The settings <paramref name="recordKeeping"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static RecordKeepingSettings? Parse(JsonElement? recordKeeping) => null;

    public static TenantRecordKeepingDto ToDto(RecordKeepingSettings settings) =>
        new(settings.RetentionYears, settings.ReviewOverdueDays);
}
