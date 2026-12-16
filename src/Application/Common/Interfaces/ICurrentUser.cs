using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Common.Interfaces;

public interface ICurrentUser : IUser
{
    Guid? PublicId { get; }

    UserRole? Role { get; }

    int? TenantId { get; }

    User? Person { get; }

    /// <summary>Compliance-role R18: whether the caller holds <paramref name="policy"/> at this request, from the role
    /// and the <c>ComplianceReserved</c> of the caller's Tenant; false without a caller.</summary>
    bool Holds(string policy);
}
