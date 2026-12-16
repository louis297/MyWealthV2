using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-identity-checks R30: whether a party's link is open, for the staff read and the evidence
/// read alike.</summary>
public static class VerificationLinks
{
    /// <summary>True when a verification in force of <paramref name="verifications"/> that covers something of
    /// <paramref name="now"/> (and <paramref name="relationship"/>) has an open link.</summary>
    public static bool LinkOpen(
        IEnumerable<IdentityVerification> verifications,
        PartyParticulars now,
        DueDiligenceRelationship? relationship = null) =>
        verifications.Any(verification =>
            verification.Link is { IsOpen: true }
            && verification.Verifies.Any(particular => verification.Covers(particular, now, relationship)));
}
