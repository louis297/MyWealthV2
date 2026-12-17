namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R31: the evidence of each party of a Customer's record, and what the host takes as a
/// copy.</summary>
public sealed record CustomerEvidenceDto(IReadOnlyList<EvidencePartyDto> Parties, EvidenceUploadDto Upload)
{
    /// <summary>Due-diligence-identity-checks R32: the Tenant's identity check connection with its country, or null
    /// when the Tenant has none or this host does not know it.</summary>
    public IdentityCheckProviderDto? IdentityCheckProvider { get; init; }
}

/// <summary>Due-diligence-identity-checks R32.</summary>
public sealed record IdentityCheckProviderDto(string Connection, string Country, string? CountryName);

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

    /// <summary>Due-diligence-identity-checks R32: every identity check of the party, oldest first.</summary>
    public IReadOnlyList<IdentityCheckDto> IdentityChecks { get; init; } = [];

    /// <summary>Due-diligence-identity-checks R30: a verification in force of the party that covers something has an
    /// open link.</summary>
    public bool LinkOpen { get; init; }

    /// <summary>Due-diligence-entities R43: left out for a former party.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? UnderDueDiligence { get; init; }

    /// <summary>Due-diligence-entities R43: the name of a former party in the latest submission that holds it; left out
    /// for a party in the current submission, and when that submission holds no name of it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>Due-diligence-reliance R32: a verification by reliance in force covers something of the party.</summary>
    public bool ReliedOn { get; init; }

    /// <summary>Due-diligence-reliance R32: such a verification has verification records that are requested.</summary>
    public bool RelianceRecordsAwaited { get; init; }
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
    VerificationWithdrawalDto? Withdrawn)
{
    /// <summary>Due-diligence-identity-checks R32: the identity checks it rests on.</summary>
    public IReadOnlyList<Guid> IdentityChecks { get; init; } = [];

    /// <summary>Due-diligence-identity-checks R27, R28: the link, or null.</summary>
    public VerificationLinkDto? Link { get; init; }

    /// <summary>Due-diligence-reliance R32: the arrangement of a verification by reliance, or null.</summary>
    public VerificationRelianceDto? Reliance { get; init; }
}

/// <summary>Due-diligence-reliance R32: the arrangement a verification by reliance names: the firm name it kept, and
/// the basis and the day of the end of the arrangement now.</summary>
public sealed record VerificationRelianceDto(RelianceArrangementRefDto Arrangement)
{
    /// <summary>R17 to R19: the state of the verification records, with the days, who and the documents that came.</summary>
    public RelianceRecordsDto? Records { get; init; }
}

/// <summary>Due-diligence-reliance R32: the verification records of a verification by reliance.</summary>
public sealed record RelianceRecordsDto(
    string State,
    DateOnly? RequestedOn,
    EvidencePersonDto? RequestedBy,
    DateOnly? ReceivedOn,
    EvidencePersonDto? ReceivedBy,
    string? Note,
    IReadOnlyList<Guid> Documents);

/// <summary>Due-diligence-reliance R32: an arrangement as a verification names it.</summary>
public sealed record RelianceArrangementRefDto(Guid Id, string FirmName, string Basis, DateOnly? Ended);

/// <summary>Due-diligence-identity-checks R27, R28, §8.1: a link with whether it is open and what its completion
/// kept.</summary>
public sealed record VerificationLinkDto(string Mechanism, string? Note, bool Open, LinkCompletionDto? Completed);

/// <summary>R28.</summary>
public sealed record LinkCompletionDto(DateOnly On, EvidencePersonDto By, DateTimeOffset At, string? Note, LinkReceiptDto? Receipt);

/// <summary>R29: what was copied of the receipt of a first payment.</summary>
public sealed record LinkReceiptDto(Guid Transaction, DateOnly ValueDate, string? PayerName, string? PayerAccount);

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

/// <summary>Due-diligence-identity-checks R32, §8.1: an identity check of a party.</summary>
public sealed record IdentityCheckDto(
    Guid Id,
    string Status,
    IdentityCheckCheckedDto Checked,
    int Submission,
    bool MatchesParticulars,
    IdentityCheckDocumentDto? Document,
    IdentityCheckConsentDto Consent,
    string Connection,
    string Country,
    string? CountryName,
    EvidencePersonDto RequestedBy,
    DateTimeOffset RequestedAt,
    int Attempts,
    DateTimeOffset? LastAttemptAt,
    string? LastFailure,
    DateTimeOffset? AnsweredAt,
    string? Reference,
    IReadOnlyList<IdentityCheckResultDto> Results,
    IdentityCheckCancelledDto? Cancelled,
    bool InEvidence);

/// <summary>R10: the name and the date of birth a check kept.</summary>
public sealed record IdentityCheckCheckedDto(string? FirstName, string? MiddleNames, string FamilyName, DateOnly DateOfBirth);

/// <summary>R11, R26: the document a check names, without its number; a removed one with its type alone.</summary>
public sealed record IdentityCheckDocumentDto(Guid Id, string Type, string? IssuingCountry, bool Removed);

/// <summary>R12.</summary>
public sealed record IdentityCheckConsentDto(DateOnly GivenOn, string How);

/// <summary>R20: one result as the provider gave it.</summary>
public sealed record IdentityCheckResultDto(string Source, string Name, string DateOfBirth, string Document, string? Detail);

/// <summary>R14.</summary>
public sealed record IdentityCheckCancelledDto(EvidencePersonDto By, DateTimeOffset At);
