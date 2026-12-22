using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Portfolios;

/// <summary>The caller of an assignment or a proposal, as the rows of the Tenant keep them.</summary>
internal static class PortfolioCaller
{
    /// <summary>Advice-assignments R16: the text an assignment keeps for the caller who assigned or removed it. It is the
    /// PublicId, since a SystemAdmin has no Tenant.</summary>
    public static string IdOf(ICurrentUser currentUser) => currentUser.PublicId?.ToString("D") ?? "system";

    /// <summary>Rebalances §8.1: the person of the firm who proposes, or null for a SystemAdmin, who has no Tenant.</summary>
    public static int? ProposerOf(ICurrentUser currentUser) =>
        currentUser.Person is { TenantId: not null } person ? person.Id : null;
}
