using System.Linq.Expressions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R1: only a SystemAdmin may name a Tenant; the Tenant of anybody else is their own.</summary>
internal static class NamedTenant
{
    private const string Message = "TenantId cannot be set.";

    /// <summary>A write, which no SystemAdmin has.</summary>
    public static void RefuseTenant<T>(this AbstractValidator<T> validator, Expression<Func<T, Guid?>> tenantId) =>
        validator.RuleFor(tenantId).Null().WithMessage(Message);

    /// <summary>A read, which a SystemAdmin has for the fund of any Tenant.</summary>
    public static void RefuseTenant<T>(this AbstractValidator<T> validator, Expression<Func<T, Guid?>> tenantId, ICurrentUser currentUser) =>
        validator.When(_ => currentUser.Role != UserRole.SystemAdmin, () => validator.RefuseTenant(tenantId));
}
