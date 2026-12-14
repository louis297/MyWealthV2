using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-enhanced R1, R3: an approval at the level Enhanced takes <c>due-diligence.approve-enhanced</c> besides
/// <c>due-diligence.approve</c>. Decided from the caller and the body, before a Customer is loaded. While the TenantAdmin
/// is the only role that decides, every caller of the approve route holds both.
/// </summary>
public static class ApproveEnhancedPermission
{
    /// <summary>Whether a caller who holds the permissions <paramref name="holds"/> says is refused an approval at
    /// <paramref name="level"/>. A level that is not Enhanced is the validator's.</summary>
    public static bool Refuses(string? level, Func<string, bool> holds) =>
        level == nameof(DueDiligenceLevel.Enhanced) && !holds(Policies.DueDiligenceApproveEnhanced);
}
