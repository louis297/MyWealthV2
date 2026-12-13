namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Due-diligence-decision R4, R5: the status of a submission. A record's status uses the first four, and the state of a
/// change that waits beside an approval uses <see cref="InPreparation"/>, <see cref="Submitted"/> and
/// <see cref="Declined"/>.
/// </summary>
public enum DueDiligenceSubmissionStatus
{
    InPreparation = 0,
    Submitted = 1,
    Approved = 2,
    Declined = 3,
    Discarded = 4
}
