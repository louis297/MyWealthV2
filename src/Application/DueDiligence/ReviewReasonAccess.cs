using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-review R38: who reads which reason. Everyone who reads the record reads the kinds whose fact they may
/// read; a match only with <c>due-diligence.screen</c>, as a hit is, and a rating that left the list only with
/// <c>due-diligence.approve</c>, as a rating is. Every reader, and the no-update decision, asks this one function.
/// </summary>
public static class ReviewReasonAccess
{
    /// <summary>The kinds a caller who holds what <paramref name="holds"/> says may read, in the order of §4.3.</summary>
    public static IReadOnlyList<ReviewReasonKind> Readable(Func<string, bool> holds) => [];

    /// <summary>The kinds <paramref name="role"/> may read.</summary>
    public static IReadOnlyList<ReviewReasonKind> Readable(UserRole role) => [];

    /// <summary>The kinds the current user may read; none without a role.</summary>
    public static IReadOnlyList<ReviewReasonKind> Readable(ICurrentUser currentUser) => [];
}
