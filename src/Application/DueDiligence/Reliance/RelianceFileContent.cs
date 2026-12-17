using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>
/// Due-diligence-reliance R25, R26: what a reliance file may print, and nothing else: the identity information of the
/// approved submission of a record and how each part of it was verified. It has no field for a rating, a note, a hit,
/// an alert, a suspicion record or a person of the firm, so none of them can be on a page.
/// </summary>
public sealed record RelianceFileContent(
    string TenantName,
    FirmDetails FirmDetails,
    Guid CustomerId,
    string HolderKind,
    string CustomerName,
    DateOnly ApprovedOn,
    string Level,
    DateOnly FirstApprovedOn,
    IReadOnlyList<RelianceFileParty> Parties,
    IReadOnlyList<RelianceFileSource> Sources,
    IReadOnlyList<RelianceFileVerification> Verifications,
    IReadOnlyList<RelianceFileDocument> Documents);

/// <summary>R25 section 2: a party of the approved submission with its particulars; for a related party its positions,
/// its beneficial ownership, whether it acts on behalf and on what authority.</summary>
public sealed record RelianceFileParty(
    Guid Id,
    string Name,
    string Kind,
    string Role,
    DueDiligencePersonDto? Person,
    DueDiligenceEntityDto? Entity,
    RelianceFileStanding? Standing);

/// <summary>R25 section 2: what a related party is to the Customer.</summary>
public sealed record RelianceFileStanding(
    IReadOnlyList<string> Positions,
    IReadOnlyList<string>? BeneficialOwner,
    bool ActsOnBehalf,
    string? Authority);

/// <summary>R25 section 2: a source the enhanced part says the firm examines, as the submission states it.</summary>
public sealed record RelianceFileSource(string Name, string? Statement);

/// <summary>R25 section 3: a verification the approved submission rests on.</summary>
public sealed record RelianceFileVerification(
    Guid Id,
    string Party,
    string Method,
    IReadOnlyList<string> Verifies,
    VerifiedParticularsDto Verified,
    DateOnly VerifiedOn,
    string? Source,
    string? SourceReference,
    IReadOnlyList<Guid> Documents,
    IReadOnlyList<RelianceFileIdentityCheck> IdentityChecks,
    RelianceFileLink? Link,
    DateOnly? WithdrawnOn,
    RelianceFileReliance? Reliance);

/// <summary>R25: an identity check a verification rests on, with the time of the answer, the reference and the results.</summary>
public sealed record RelianceFileIdentityCheck(
    DateTimeOffset? AnsweredAt, string? Reference, IReadOnlyList<IdentityCheckResultDto> Results);

/// <summary>R25: the mechanism of a link, and whether it is open or the day it was completed.</summary>
public sealed record RelianceFileLink(string Mechanism, DateOnly? CompletedOn);

/// <summary>R25: the other firm of a verification by reliance, its basis, and the state of its verification records.</summary>
public sealed record RelianceFileReliance(
    string FirmName, string Basis, string RecordsState, DateOnly? RequestedOn, DateOnly? ReceivedOn);

/// <summary>R25: a document a printed verification rests on, with its number masked and its copies.</summary>
public sealed record RelianceFileDocument(
    Guid Id,
    string Type,
    string Group,
    string? Description,
    string? IssuingCountry,
    string? Number,
    DateOnly? IssueDate,
    DateOnly? ExpiryDate,
    bool Expired,
    DocumentCertificationDto? Certification,
    IReadOnlyList<RelianceFileCopy> Copies);

/// <summary>R25, R27: a copy of a document, numbered from 1 in the order of section 3, with no name of who uploaded
/// it.</summary>
public sealed record RelianceFileCopy(int Number, Guid Id, string DocumentType, string ContentType, int SizeBytes, string Sha256)
{
    /// <summary>R27: the name of the copy in the archive, as in an archive of a due diligence file.</summary>
    public string ArchiveName =>
        $"copies/{Number:00}-{DocumentType}-{Id:D}{Domain.Entities.IdentityDocumentFile.ExtensionOf(ContentType)}";
}
