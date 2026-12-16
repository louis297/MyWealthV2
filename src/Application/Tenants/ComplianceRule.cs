using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Tenants;

/// <summary>Compliance-role R14: <c>compliance</c> on the tenant item.</summary>
public sealed record TenantComplianceDto(bool Reserved);

/// <summary>
/// Compliance-role R14, R16: <c>compliance</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read as a JSON value
/// so that every wrong shape is refused at <c>errors.Compliance</c>: an object with exactly <c>reserved</c>, a boolean.
/// The member is read without regard to case, as every field of those writes.
/// </summary>
public static class ComplianceRule
{
    public const string ShapeMessage = "Compliance must give reserved as true or false.";

    /// <summary>True when <paramref name="compliance"/> is left out, null, or of the shape of R14.</summary>
    public static bool IsShape(JsonElement? compliance) =>
        compliance is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The value of <c>reserved</c>, or null when the field is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static bool? Parse(JsonElement? compliance) =>
        compliance is { ValueKind: not JsonValueKind.Null } value ? Read(value) : null;

    public static TenantComplianceDto ToDto(Tenant tenant) => new(tenant.ComplianceReserved);

    /// <summary>R16: writes <paramref name="reserved"/> on <paramref name="tenant"/>; true only for a Tenant with an Active
    /// ComplianceOfficer, else 400 at <c>Compliance</c>. Nothing when it is null.</summary>
    public static async Task ApplyAsync(
        IApplicationDbContext db, Tenant tenant, bool? reserved, CancellationToken cancellationToken)
    {
        switch (reserved)
        {
            case false:
                tenant.ReleaseCompliance();
                return;
            case true:
                var hasActiveOfficer = tenant.Id != 0 && await db.Users.AnyAsync(
                    person => person.TenantId == tenant.Id
                              && person.Role == UserRole.ComplianceOfficer
                              && person.Status == UserStatus.Active,
                    cancellationToken);
                try
                {
                    tenant.ReserveCompliance(hasActiveOfficer);
                }
                catch (DomainException)
                {
                    throw new ValidationException([new ValidationFailure("Compliance", Tenant.ReserveComplianceMessage)]);
                }

                return;
        }
    }

    private static bool? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = value.EnumerateObject().ToList();
        if (properties.Count != 1 || !string.Equals(properties[0].Name, "reserved", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return properties[0].Value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }
}
