namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-screening R33, R34, R39: what a decision is given of the screening of the record, worked out by the
/// handler at the moment of the decision. <see cref="Held"/>: a hit is not decided, or (by the Tenant's setting) a
/// party has no screening that covers it; an approval is then refused. The other three are kept on the decision.
/// </summary>
public sealed record ApprovalScreening(
    bool Screened,
    bool Held,
    bool PoliticallyExposedPersonMatch,
    bool SanctionsMatch);

/// <summary>Due-diligence-screening R33, R34: the approval waits for the screening. The detail names no hit.</summary>
public sealed class ScreeningHoldException()
    : DomainException("The record waits for its screening: an answer is missing or a hit is not decided.");
