namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R31: the evidence of each party of a Customer's record, and what the host takes as a
/// copy.</summary>
public sealed record CustomerEvidenceDto(IReadOnlyList<EvidencePartyDto> Parties, EvidenceUploadDto Upload);

/// <summary>R31: a party with what no verification covers, its documents and its verifications, oldest first.
/// Due-diligence-entities R43: every party of the record, a former one too, and whether a party in the current
/// submission is under due diligence.</summary>
public sealed record EvidencePartyDto(
    Guid Id,
    string Kind,
    string Role,
    IReadOnlyList<string> Unverified,
    IReadOnlyList<IdentityDocumentDto> Documents,
    IReadOnlyList<IdentityVerificationDto> Verifications)
{
    /// <summary>Due-diligence-entities R43: whether the party is not in the current submission.</summary>
    public bool Former { get; init; }

    /// <summary>Due-diligence-entities R43: left out for a former party.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? UnderDueDiligence { get; init; }
}

/// <summary>R31, R32: a document; <see cref="Number"/> is masked but on the read of R32. Due-diligence-enhanced R20:
/// with its group, <c>Identity</c> or <c>Supporting</c>.</summary>
public sealed record IdentityDocumentDto(
    Guid Id,
    string Type,
    string Group,
    string? Description,
    string? IssuingCountry,
    string? IssuingCountryName,
    string? Number,
    DateOnly? IssueDate,
    DateOnly? ExpiryDate,
    bool? Expired,
    DocumentCertificationDto? Certification,
    bool InEvidence,
    SameNumberDto SameNumber,
    IReadOnlyList<IdentityDocumentCopyDto> Copies,
    EvidencePersonDto RecordedBy,
    DateTimeOffset RecordedAt);

/// <summary>R12.</summary>
public sealed record DocumentCertificationDto(string CertifierName, string Capacity, DateOnly CertifiedOn);

/// <summary>R30: the Customers the caller can read who have shown the same document, and whether another has.</summary>
public sealed record SameNumberDto(IReadOnlyList<EvidencePersonDto> Customers, bool Elsewhere)
{
    public static SameNumberDto None { get; } = new([], false);
}

/// <summary>R17, R31: a copy, without its bytes and without a file name.</summary>
public sealed record IdentityDocumentCopyDto(
    Guid Id,
    string ContentType,
    int SizeBytes,
    string Sha256,
    EvidencePersonDto UploadedBy,
    DateTimeOffset UploadedAt);

/// <summary>A person of the firm, or a Customer of R30, as <c>{ id, name }</c>.</summary>
public sealed record EvidencePersonDto(Guid Id, string Name);

/// <summary>R31: a verification as it was written, with whether it still matches the particulars.</summary>
public sealed record IdentityVerificationDto(
    Guid Id,
    string Method,
    IReadOnlyList<string> Verifies,
    VerifiedParticularsDto Verified,
    bool MatchesParticulars,
    IReadOnlyList<Guid> Documents,
    DateOnly VerifiedOn,
    string? Source,
    string? SourceReference,
    string? Note,
    EvidencePersonDto VerifiedBy,
    DateTimeOffset RecordedAt,
    VerificationWithdrawalDto? Withdrawn);

/// <summary>R23: what a verification kept. Due-diligence-entities R43: of an entity, its structure and an authority
/// too; <c>null</c> for what it did not verify.</summary>
public sealed record VerifiedParticularsDto(
    string? FirstName,
    string? MiddleNames,
    string? FamilyName,
    DateOnly? DateOfBirth,
    DueDiligenceAddressDto? Address,
    string? SourceOfWealth,
    string? SourceOfFunds)
{
    public string? LegalName { get; init; }

    public string? RegistrationNumber { get; init; }

    public string? LegalForm { get; init; }

    public string? Country { get; init; }

    public string? CountryName { get; init; }

    public DateOnly? FormedOn { get; init; }

    public string? Structure { get; init; }

    public string? Authority { get; init; }
}

/// <summary>R27.</summary>
public sealed record VerificationWithdrawalDto(EvidencePersonDto By, DateTimeOffset At, string Reason);

/// <summary>R16, R18: whether this host takes a copy, the largest it takes, and the content types.</summary>
public sealed record EvidenceUploadDto(bool Enabled, int MaxFileBytes, IReadOnlyList<string> ContentTypes);

/// <summary>R33: one recorded read of a document.</summary>
public sealed record DocumentReadDto(string Kind, Guid? FileId, EvidencePersonDto ReadBy, DateTimeOffset ReadAt);

/// <summary>R35: a document as the Customer sees it: its type and when it was recorded.</summary>
public sealed record MyIdentityDocumentDto(string Type, DateTimeOffset RecordedAt);
