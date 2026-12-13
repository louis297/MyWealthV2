namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-records R20, R21: the staff item of a Customer's due diligence record.</summary>
public sealed record DueDiligenceDto(
    string? HolderKind,
    IReadOnlyList<DueDiligencePartyDto> Parties,
    DueDiligenceRelationshipDto Relationship,
    IReadOnlyList<string> Missing,
    DueDiligenceUpdatedByDto? UpdatedBy,
    DateTimeOffset? UpdatedAt,
    string? RowVersion);

/// <summary>A party of the staff item, with the PublicId the evidence hangs on, and what no verification covers
/// (due-diligence-evidence R36).</summary>
public sealed record DueDiligencePartyDto(
    Guid Id,
    string Kind,
    string Role,
    DueDiligencePersonDto Person,
    IReadOnlyList<string> Unverified);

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
    string? ExpectedActivity);

/// <summary>R16: an amount in a currency.</summary>
public sealed record DueDiligenceAmountDto(decimal Amount, string Currency);

/// <summary>R30: who last wrote the record.</summary>
public sealed record DueDiligenceUpdatedByDto(Guid Id, string Name);

/// <summary>Due-diligence-records R24: the Customer's own item. No relationship, no <c>updatedBy</c>, no party id and
/// no row version.</summary>
public sealed record MyDueDiligenceDto(
    string? HolderKind,
    IReadOnlyList<MyDueDiligencePartyDto> Parties,
    IReadOnlyList<string> Missing,
    DateTimeOffset? UpdatedAt);

/// <summary>A party of the Customer's own item, without its id; with what no verification covers and the type and the
/// time of each identity document, and nothing else of the evidence (due-diligence-evidence R35).</summary>
public sealed record MyDueDiligencePartyDto(
    string Kind,
    string Role,
    DueDiligencePersonDto Person,
    IReadOnlyList<string> Unverified,
    IReadOnlyList<MyIdentityDocumentDto> Documents);
