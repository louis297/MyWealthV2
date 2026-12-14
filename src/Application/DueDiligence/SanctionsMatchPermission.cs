using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-screening R1, R36: a match of a hit on a sanctions list sets a restriction, so it also takes
/// <c>customers.restrict</c>.</summary>
public static class SanctionsMatchPermission
{
    /// <summary>True when a caller who holds what <paramref name="holds"/> says may not mark a hit of
    /// <paramref name="kind"/> as a match.</summary>
    public static bool Refuses(ScreeningHitKind kind, Func<string, bool> holds) =>
        kind == ScreeningHitKind.Sanctions && !holds(Policies.CustomersRestrict);
}
