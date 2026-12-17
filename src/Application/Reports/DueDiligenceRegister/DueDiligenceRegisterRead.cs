using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>Due-diligence-file-and-register R37: the approval of a line: the approved submission, the UTC day of its
/// decision, its level and rating, and the UTC day of the first approval of the record.</summary>
public sealed record RegisterApproved(int Submission, DateOnly On, string Level, string RiskRatingName, string RiskRatingBand, DateOnly FirstOn);

/// <summary>R37, R13: the review of an approved record.</summary>
public sealed record RegisterReview(
    DateOnly LastReviewedOn, DateOnly? NextReviewOn, bool Due, DateTimeOffset? DueSince, bool Overdue, int? DueDays);

/// <summary>R37: whether the record is screened and how many hits wait for a decision.</summary>
public sealed record RegisterScreening(bool Screened, int HitsToDecide);

/// <summary>R38: the three marks, each what the platform holds. <see cref="Residence"/> is <c>NewZealand</c>,
/// <c>Overseas</c> with <see cref="Country"/>, or <c>NotKnown</c>.</summary>
public sealed record RegisterMarks(bool PoliticallyExposed, bool PersonalAssetVehicle, string Residence, string? Country)
{
    public const string NewZealand = "NewZealand";
    public const string Overseas = "Overseas";
    public const string NotKnown = "NotKnown";
}

/// <summary>R37, R9: the end in force and its keep-until day.</summary>
public sealed record RegisterRelationship(DateOnly EndedOn, DateOnly KeepUntil);

/// <summary>Due-diligence-reliance R31: an approved record whose approved submission rests on a verification by reliance
/// in force: the firm names those verifications kept, each once in the order of the name, and whether one has verification
/// records that are requested.</summary>
public sealed record RegisterReliance(IReadOnlyList<string> Firms, bool RecordsAwaited);

/// <summary>R37: the line of one Customer.</summary>
public sealed record RegisterLine(
    Guid CustomerId,
    string Name,
    string UserStatus,
    DateOnly CreatedOn,
    string Adviser,
    string? HolderKind,
    string? LegalName,
    string RecordStatus,
    string? Change,
    DateTimeOffset? Since,
    RegisterApproved? Approved,
    RegisterReview? Review,
    RegisterScreening Screening,
    RegisterMarks Marks,
    bool Restricted,
    int OpenAlerts,
    bool HasAccount,
    DateOnly? FirstAccountOn,
    RegisterRelationship? Relationship,
    RegisterReliance? Reliance = null);

/// <summary>R40: a count with its share in percent, to one decimal place.</summary>
public sealed record RegisterShare(string Kind, int Count, decimal Percent);

/// <summary>R40: the counts of the year.</summary>
public sealed record RegisterYearCounts(
    int InYear,
    int ApprovedByTo,
    int AccountWithoutApproval,
    int Neither,
    int PoliticallyExposed,
    int PersonalAssetVehicle,
    int Overseas,
    IReadOnlyList<(string Country, int Count)> TopCountries,
    int AtEnd,
    IReadOnlyList<RegisterShare> Kinds,
    int Created,
    int Ended,
    int AlertsRaised,
    int AlertsExplained,
    int AlertsUnexplained,
    int AlertsOpen)
{
    public const string IndividualNewZealand = "IndividualNewZealand";
    public const string IndividualOverseas = "IndividualOverseas";
    public const string EntityNewZealand = "EntityNewZealand";
    public const string EntityOverseas = "EntityOverseas";
    public const string NotKnown = "NotKnown";
}

/// <summary>R41: the counts of now. <see cref="ByStatus"/> is by <c>record.status</c>, in the order of R45;
/// <see cref="Approved"/> is by level and band, Standard then Enhanced, each Low, Medium, High.</summary>
public sealed record RegisterNowCounts(
    int Customers,
    IReadOnlyList<(string Status, int Count)> ByStatus,
    int WithChange,
    IReadOnlyList<(string Level, string Band, int Count)> Approved,
    int Due,
    int Overdue,
    int NoNextReview,
    int Restricted,
    int WithHitToDecide,
    int WithOpenAlert,
    int Ended,
    int KeptPast,
    int Reliance = 0,
    int RelianceRecordsAwaited = 0);

/// <summary>Due-diligence-file-and-register R36 to R41: the register of a Tenant as the reader gives it.</summary>
public sealed record DueDiligenceRegisterRead(
    string TenantName,
    RecordKeepingSettings RecordKeeping,
    DateOnly From,
    DateOnly To,
    DateTimeOffset At,
    IReadOnlyList<RegisterLine> Lines,
    RegisterYearCounts Year,
    RegisterNowCounts Now);
