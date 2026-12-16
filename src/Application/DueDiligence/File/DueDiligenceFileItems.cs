using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.Users;
using MyWealthV2.Application.Users.RelationshipEnds;
using MyWealthV2.Application.Users.Restrictions;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>
/// Due-diligence-file-and-register R20: the items a file is built from, each as a route of an earlier spec gives it to a
/// caller who holds every part, read once and without paging. Lists are in the order their routes give them.
/// </summary>
public sealed record DueDiligenceFileItems(
    string TenantName,
    FirmDetails FirmDetails,
    RecordKeepingSettings RecordKeeping,
    CustomerDto Customer,
    string AdviserName,
    string? TaxResidency,
    DueDiligenceDto Record,
    IReadOnlyList<DueDiligenceSubmissionItemDto> Submissions,
    CustomerEvidenceDto Evidence,
    ScreeningReadDto Screening,
    IReadOnlyList<ScreeningItemDto> Screenings,
    DueDiligenceReviewWithNextDto Review,
    IReadOnlyList<ReviewReasonDto> Reasons,
    IReadOnlyList<NoUpdateDecisionDto> NoUpdateDecisions,
    IReadOnlyList<CustomerRestrictionDto> Restrictions,
    IReadOnlyList<MonitoringAlertDto> Alerts,
    IReadOnlyList<RelationshipEndDto> Ends,
    IReadOnlyList<DueDiligenceFileExportDto> Exports,
    IReadOnlyDictionary<string, int> CurrencyDecimals,
    DateOnly Today)
{
    /// <summary>R3: whether the Customer has a due diligence record.</summary>
    public bool HasRecord => Record.Status != DueDiligenceReader.NoneStatus;
}
