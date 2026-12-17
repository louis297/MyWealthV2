using System.Text.Json.Serialization;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-records R20, R21: the staff item of a Customer's due diligence record; due-diligence-decision
/// R39: with its status, the change beside an approval, whether it is ready, the current submission and the approved
/// one.</summary>
public sealed record DueDiligenceDto(
    string? HolderKind,
    IReadOnlyList<DueDiligencePartyDto> Parties,
    DueDiligenceRelationshipDto Relationship,
    IReadOnlyList<string> Missing,
    string Status,
    string? Change,
    DateTimeOffset? Since,
    bool Ready,
    DueDiligenceCurrentSubmissionDto? Submission,
    DueDiligenceApprovedDto? Approved,
    DueDiligenceUpdatedByDto? UpdatedBy,
    DateTimeOffset? UpdatedAt,
    string? RowVersion)
{
    /// <summary>Due-diligence-enhanced R4, R34: the level of the current submission.</summary>
    public string? Level { get; init; }

    /// <summary>Due-diligence-enhanced R6, R34: the enhanced part of the current submission, or <c>null</c>.</summary>
    public DueDiligenceEnhancedDto? Enhanced { get; init; }

    /// <summary>Due-diligence-enhanced R13, R15, R34: the indicators the caller reads.</summary>
    public IReadOnlyList<string> Indicators { get; init; } = [];

    /// <summary>Due-diligence-screening R41: the state of the screening, as the caller may read it.</summary>
    public DueDiligenceScreeningDto Screening { get; init; } = new(nameof(ScreeningState.NotAsked), true);

    /// <summary>Due-diligence-review R34: whether the approved record is due for review, and why as far as the caller
    /// may read; null for a record that is not approved.</summary>
    public DueDiligenceReviewStateDto? Review { get; init; }
}

/// <summary>
/// Due-diligence-screening R41: the screening on the staff read. Every caller reads the state and the Tenant's setting;
/// a holder of <c>due-diligence.screen</c> also reads what the answer says (<see cref="DueDiligenceScreeningDetailDto"/>).
/// A field a reader may not read is left out, not null.
/// </summary>
[System.Text.Json.Serialization.JsonDerivedType(typeof(DueDiligenceScreeningDto))]
[System.Text.Json.Serialization.JsonDerivedType(typeof(DueDiligenceScreeningDetailDto))]
public record DueDiligenceScreeningDto(string State, bool ApprovalWaits);

/// <summary>R41: the screening for a holder of <c>due-diligence.screen</c>.</summary>
public sealed record DueDiligenceScreeningDetailDto(
    string State,
    bool ApprovalWaits,
    bool Screened,
    int HitsToDecide,
    IReadOnlyList<string> Matches) : DueDiligenceScreeningDto(State, ApprovalWaits);

/// <summary>Due-diligence-enhanced R6: the enhanced part of a submission.</summary>
public sealed record DueDiligenceEnhancedDto(
    IReadOnlyList<string> Circumstances,
    string Reason,
    IReadOnlyList<string> Examines,
    string? RiskMitigated = null);

/// <summary>A party of the staff item, with the PublicId the evidence hangs on, and what no verification covers
/// (due-diligence-evidence R36). Due-diligence-entities R41: a person carries <c>person</c>, an entity <c>entity</c>,
/// and the other is left out.</summary>
[JsonDerivedType(typeof(DueDiligencePartyDto))]
[JsonDerivedType(typeof(DueDiligenceRelatedPartyDto))]
public record DueDiligencePartyDto(
    Guid Id,
    string Kind,
    string Role,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DueDiligencePersonDto? Person,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DueDiligenceEntityDto? Entity,
    [property: JsonPropertyOrder(4)] IReadOnlyList<string> Unverified)
{
    /// <summary>Due-diligence-entities R21: the Customer party, a beneficial owner or a party that acts on behalf.</summary>
    [JsonPropertyOrder(2)]
    public bool UnderDueDiligence { get; init; }

    /// <summary>Due-diligence-identity-checks R30, R33: a verification in force of the party that covers something has
    /// an open link.</summary>
    [JsonPropertyOrder(5)]
    public bool LinkOpen { get; init; }

    /// <summary>Due-diligence-reliance R33: a verification by reliance in force covers something of the party.</summary>
    [JsonPropertyOrder(5)]
    public bool ReliedOn { get; init; }

    /// <summary>Due-diligence-reliance R33: such a verification has verification records that are requested.</summary>
    [JsonPropertyOrder(5)]
    public bool RelianceRecordsAwaited { get; init; }
}

/// <summary>Due-diligence-entities R41: a related party of the staff item, with what it is to the Customer.</summary>
public sealed record DueDiligenceRelatedPartyDto(
    Guid Id,
    string Kind,
    string Role,
    DueDiligencePersonDto? Person,
    DueDiligenceEntityDto? Entity,
    IReadOnlyList<string> Unverified,
    [property: JsonPropertyOrder(1)] IReadOnlyList<string> Positions,
    [property: JsonPropertyOrder(1)] IReadOnlyList<string>? BeneficialOwner,
    [property: JsonPropertyOrder(1)] bool ActsOnBehalf,
    [property: JsonPropertyOrder(1)] string? Authority,
    [property: JsonPropertyOrder(1)] bool HoldsLogin,
    [property: JsonPropertyOrder(1)] string? Note,
    [property: JsonPropertyOrder(3)] IReadOnlyList<string> Missing)
    : DueDiligencePartyDto(Id, Kind, Role, Person, Entity, Unverified);

/// <summary>Due-diligence-entities R13: the particulars of an entity, with the English short name of its country. The
/// Customer party of a trust also carries its classes and objects (<see cref="DueDiligenceTrustEntityDto"/>).</summary>
[JsonDerivedType(typeof(DueDiligenceEntityDto))]
[JsonDerivedType(typeof(DueDiligenceTrustEntityDto))]
public record DueDiligenceEntityDto(
    string? LegalName,
    string? LegalForm,
    string? Country,
    string? CountryName,
    string? RegistrationNumber,
    DateOnly? FormedOn,
    DueDiligenceAddressDto? Address,
    string? Structure);

/// <summary>Due-diligence-entities R14: the Customer party of a trust.</summary>
public sealed record DueDiligenceTrustEntityDto(
    string? LegalName,
    string? LegalForm,
    string? Country,
    string? CountryName,
    string? RegistrationNumber,
    DateOnly? FormedOn,
    DueDiligenceAddressDto? Address,
    string? Structure,
    string? BeneficiaryClasses,
    string? CharitableObjects)
    : DueDiligenceEntityDto(LegalName, LegalForm, Country, CountryName, RegistrationNumber, FormedOn, Address, Structure);

/// <summary>Due-diligence-records §4.3: the particulars of a person.</summary>
public sealed record DueDiligencePersonDto(
    string? FirstName,
    string? MiddleNames,
    string? FamilyName,
    DateOnly? DateOfBirth,
    DueDiligenceAddressDto? Address);

/// <summary>R11: the lines, the code and the English short name of the country.</summary>
public sealed record DueDiligenceAddressDto(IReadOnlyList<string> Lines, string Country, string CountryName);

/// <summary>Due-diligence-records §4.4: the relationship.</summary>
public sealed record DueDiligenceRelationshipDto(
    string? Purpose,
    string? SourceOfFunds,
    DueDiligenceAmountDto? ExpectedDeposits,
    string? ExpectedActivity,
    string? SourceOfWealth);

/// <summary>R16: an amount in a currency.</summary>
public sealed record DueDiligenceAmountDto(decimal Amount, string Currency);

/// <summary>R30: who last wrote the record.</summary>
public sealed record DueDiligenceUpdatedByDto(Guid Id, string Name);

/// <summary>Due-diligence-records R24: the Customer's own item. No relationship, no <c>updatedBy</c>, no party id and
/// no row version. Due-diligence-decision R43: <c>status</c> is <c>Approved</c> or <c>InProgress</c>, and nothing else
/// of the decision reaches a Customer.</summary>
public sealed record MyDueDiligenceDto(
    string Status,
    string? HolderKind,
    IReadOnlyList<MyDueDiligencePartyDto> Parties,
    IReadOnlyList<string> Missing,
    DateTimeOffset? UpdatedAt);

/// <summary>A party of the Customer's own item, without its id; with what no verification covers and the type and the
/// time of each identity document, and nothing else of the evidence (due-diligence-evidence R35).</summary>
[JsonDerivedType(typeof(MyDueDiligencePartyDto))]
[JsonDerivedType(typeof(MyDueDiligenceRelatedPartyDto))]
public record MyDueDiligencePartyDto(
    string Kind,
    string Role,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Person,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Entity,
    [property: JsonPropertyOrder(3)] IReadOnlyList<string> Unverified,
    [property: JsonPropertyOrder(4)] IReadOnlyList<MyIdentityDocumentDto> Documents);

/// <summary>Due-diligence-entities R44: a related party as the Customer reads it: what it is to the Customer, and of its
/// particulars the names alone, unless it holds the login.</summary>
public sealed record MyDueDiligenceRelatedPartyDto(
    string Kind,
    string Role,
    object? Person,
    object? Entity,
    IReadOnlyList<string> Unverified,
    IReadOnlyList<MyIdentityDocumentDto> Documents,
    [property: JsonPropertyOrder(1)] IReadOnlyList<string> Positions,
    [property: JsonPropertyOrder(1)] IReadOnlyList<string>? BeneficialOwner,
    [property: JsonPropertyOrder(1)] bool ActsOnBehalf,
    [property: JsonPropertyOrder(1)] bool HoldsLogin,
    [property: JsonPropertyOrder(2)] IReadOnlyList<string> Missing)
    : MyDueDiligencePartyDto(Kind, Role, Person, Entity, Unverified, Documents);

/// <summary>Due-diligence-entities R44: the names of a person who does not hold the login.</summary>
public sealed record MyPersonNameDto(string? FirstName, string? MiddleNames, string? FamilyName);

/// <summary>Due-diligence-entities R44: the legal name of a related entity.</summary>
public sealed record MyEntityNameDto(string? LegalName);

/// <summary>Due-diligence-entities R44: the Customer party of a company as the Customer reads it, without the structure,
/// which the firm writes. The Customer party of a trust also carries its classes and objects.</summary>
[JsonDerivedType(typeof(MyEntityDto))]
[JsonDerivedType(typeof(MyTrustEntityDto))]
public record MyEntityDto(
    string? LegalName,
    string? LegalForm,
    string? Country,
    string? CountryName,
    string? RegistrationNumber,
    DateOnly? FormedOn,
    DueDiligenceAddressDto? Address);

public sealed record MyTrustEntityDto(
    string? LegalName,
    string? LegalForm,
    string? Country,
    string? CountryName,
    string? RegistrationNumber,
    DateOnly? FormedOn,
    DueDiligenceAddressDto? Address,
    string? BeneficiaryClasses,
    string? CharitableObjects)
    : MyEntityDto(LegalName, LegalForm, Country, CountryName, RegistrationNumber, FormedOn, Address);

/// <summary>Due-diligence-decision R39: a person as a submission kept them.</summary>
public sealed record DueDiligencePersonRefDto(Guid Id, string Name);

/// <summary>Due-diligence-decision R10, R39: the last return of a submission.</summary>
public sealed record DueDiligenceReturnedDto(DueDiligencePersonRefDto By, DateTimeOffset At, string Note);

/// <summary>Due-diligence-decision R41: who discarded a submission and when.</summary>
public sealed record DueDiligenceDiscardedDto(DueDiligencePersonRefDto By, DateTimeOffset At);

/// <summary>Due-diligence-decision R39: the name and the band of a rating as the approval kept them.</summary>
public sealed record DueDiligenceRiskRatingDto(string Name, string Band);

/// <summary>
/// Due-diligence-decision R39, R40: a decision as everyone who reads the record reads it. A decline adds its note
/// (<see cref="DueDiligenceDeclineDto"/>); the people who decide read the note, the rating and its reason of an approval
/// too (<see cref="DueDiligenceRatedDecisionDto"/>). A field a reader may not read is left out, not null.
/// </summary>
[System.Text.Json.Serialization.JsonDerivedType(typeof(DueDiligenceDecisionDto))]
[System.Text.Json.Serialization.JsonDerivedType(typeof(DueDiligenceDeclineDto))]
[System.Text.Json.Serialization.JsonDerivedType(typeof(DueDiligenceRatedDecisionDto))]
public record DueDiligenceDecisionDto(
    string Outcome,
    DueDiligencePersonRefDto By,
    DateTimeOffset At,
    DueDiligencePersonRefDto Adviser,
    string? Level)
{
    /// <summary>Due-diligence-enhanced R29: the indicators the decision kept, as the reader may read them.</summary>
    public IReadOnlyList<string>? Indicators { get; init; }

    /// <summary>Due-diligence-screening R39: whether the record was screened at the decision; null for a decision from
    /// before that slice.</summary>
    public bool? Screened { get; init; }
}

/// <summary>R40: a decline, whose note everyone who reads the record reads.</summary>
public sealed record DueDiligenceDeclineDto(
    string Outcome,
    DueDiligencePersonRefDto By,
    DateTimeOffset At,
    DueDiligencePersonRefDto Adviser,
    string? Level,
    string? Note) : DueDiligenceDecisionDto(Outcome, By, At, Adviser, Level);

/// <summary>R40: a decision for a reader who holds <c>due-diligence.approve</c>.</summary>
public sealed record DueDiligenceRatedDecisionDto(
    string Outcome,
    DueDiligencePersonRefDto By,
    DateTimeOffset At,
    DueDiligencePersonRefDto Adviser,
    string? Level,
    string? Note,
    DueDiligenceRiskRatingDto? RiskRating,
    string? RiskRatingReason) : DueDiligenceDecisionDto(Outcome, By, At, Adviser, Level);

/// <summary>Due-diligence-decision R39: the current submission on the staff read.</summary>
public sealed record DueDiligenceCurrentSubmissionDto(
    int Number,
    string Status,
    DueDiligencePersonRefDto? SubmittedBy,
    DateTimeOffset? SubmittedAt,
    DueDiligenceReturnedDto? Returned,
    DueDiligenceDecisionDto? Decision);

/// <summary>Due-diligence-decision R39: the approved submission on the staff read.</summary>
public sealed record DueDiligenceApprovedDto(int Number, DueDiligenceDecisionDto Decision, bool EvidenceWithdrawn);

/// <summary>Due-diligence-decision R41: one line of the submissions of a record.</summary>
public record DueDiligenceSubmissionDto(
    int Number,
    string Status,
    DueDiligencePersonRefDto? SubmittedBy,
    DateTimeOffset? SubmittedAt,
    DueDiligenceReturnedDto? Returned,
    DueDiligenceDecisionDto? Decision,
    DueDiligenceDiscardedDto? Discarded)
{
    /// <summary>Due-diligence-enhanced R35: the level the submission is prepared at.</summary>
    public string? Level { get; init; }
}

/// <summary>Due-diligence-decision R41: a party of a submission, with its content.</summary>
[JsonDerivedType(typeof(DueDiligenceSubmissionPartyDto))]
[JsonDerivedType(typeof(DueDiligenceSubmissionRelatedPartyDto))]
public record DueDiligenceSubmissionPartyDto(
    Guid Id,
    string Kind,
    string Role,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DueDiligencePersonDto? Person,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DueDiligenceEntityDto? Entity);

/// <summary>Due-diligence-entities R42: a related party as the submission kept it.</summary>
public sealed record DueDiligenceSubmissionRelatedPartyDto(
    Guid Id,
    string Kind,
    string Role,
    DueDiligencePersonDto? Person,
    DueDiligenceEntityDto? Entity,
    IReadOnlyList<string> Positions,
    IReadOnlyList<string>? BeneficialOwner,
    bool ActsOnBehalf,
    string? Authority,
    bool HoldsLogin,
    string? Note)
    : DueDiligenceSubmissionPartyDto(Id, Kind, Role, Person, Entity);

/// <summary>Due-diligence-decision R41: one submission with its content and the verifications it rests on.</summary>
public sealed record DueDiligenceSubmissionItemDto(
    int Number,
    string Status,
    DueDiligencePersonRefDto? SubmittedBy,
    DateTimeOffset? SubmittedAt,
    DueDiligenceReturnedDto? Returned,
    DueDiligenceDecisionDto? Decision,
    DueDiligenceDiscardedDto? Discarded,
    IReadOnlyList<DueDiligenceSubmissionPartyDto> Parties,
    DueDiligenceRelationshipDto Relationship,
    IReadOnlyList<Guid> RestsOn)
{
    /// <summary>Due-diligence-review R37: the review reasons the submission answers that the caller may read.</summary>
    public IReadOnlyList<Guid> Answers { get; init; } = [];

    /// <summary>Due-diligence-enhanced R35: the level the submission is prepared at.</summary>
    public string? Level { get; init; }

    /// <summary>Due-diligence-enhanced R35: the enhanced part of the submission, or <c>null</c>.</summary>
    public DueDiligenceEnhancedDto? Enhanced { get; init; }
}
