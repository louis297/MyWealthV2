using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-evidence R22 to R28: the statement of a person of the firm that they verified particulars of a party,
/// by a method, from documents of the same party, on a day. It keeps the name and the date of birth it verified, as the
/// submission it read held them, and the name of the person as it was. Kept as written: it is withdrawn, never changed
/// or deleted. No domain event (R37).
/// </summary>
public class IdentityVerification : BaseAuditableEntity
{
    public const int SourceMaxLength = 200;

    public const int SourceReferenceMaxLength = 100;

    public const int NoteMaxLength = 1000;

    public const int ReasonMaxLength = 1000;

    /// <summary>R24: the documents a verification rests on.</summary>
    public const int MaxDocuments = 5;

    public const string VerifiesMessage = "Verifies must name Name, DateOfBirth or both, without a repeat.";

    public const string VerifiesNotHeldMessage = "Verifies names a particular the record does not hold.";

    public const string MethodMessage = "Method must be InPerson, CertifiedCopy, Electronic or Other.";

    public const string DocumentsMessage = "Documents must name at most 5 documents of the party that are not removed, without a repeat.";

    public const string DocumentsNeededMessage = "Documents must name at least one document for this method.";

    public const string CertifiedDocumentMessage = "Documents must name at least one document with a certification for the method CertifiedCopy.";

    public const string SourceRequiredMessage = "Source is required for the method Electronic and must be at most 200 characters.";

    public const string SourceRefusedMessage = "Source is taken for the method Electronic only.";

    public const string SourceReferenceMessage = "SourceReference must be at most 100 characters.";

    public const string SourceReferenceRefusedMessage = "SourceReference is taken for the method Electronic only.";

    public const string NoteRequiredMessage = "Note is required for the method Other.";

    public const string NoteLengthMessage = "Note must be at most 1000 characters.";

    public const string VerifiedOnMessage = "VerifiedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    public const string ReasonMessage = "Reason is required and must be at most 1000 characters.";

    public const string WithdrawnMessage = "The verification is already withdrawn.";

    private readonly List<IdentityVerificationDocument> _documents = [];

    private IdentityVerification()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int PartyId { get; private set; }

    /// <summary>The submission whose particulars it read (R5).</summary>
    public int SubmissionId { get; private set; }

    public VerificationMethod Method { get; private set; }

    public bool VerifiesName { get; private set; }

    public bool VerifiesDateOfBirth { get; private set; }

    public string? FirstName { get; private set; }

    public string? MiddleNames { get; private set; }

    public string? FamilyName { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public DateOnly VerifiedOn { get; private set; }

    public string? Source { get; private set; }

    public string? SourceReference { get; private set; }

    public string? Note { get; private set; }

    public int VerifiedByUserId { get; private set; }

    /// <summary>R26: the name of the person as it was at the write.</summary>
    public string VerifiedByName { get; private set; } = null!;

    public DateTimeOffset RecordedAt { get; private set; }

    public int? WithdrawnByUserId { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public string? WithdrawalReason { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>The documents it rests on.</summary>
    public IReadOnlyList<IdentityVerificationDocument> Documents => _documents;

    /// <summary>R28: not withdrawn.</summary>
    public bool IsInForce => WithdrawnAt is null;

    /// <summary>What it verifies, in the order of <see cref="VerifiedParticular"/>.</summary>
    public IReadOnlyList<VerifiedParticular> Verifies =>
        (VerifiesName, VerifiesDateOfBirth) switch
        {
            (true, true) => [VerifiedParticular.Name, VerifiedParticular.DateOfBirth],
            (true, false) => [VerifiedParticular.Name],
            (false, true) => [VerifiedParticular.DateOfBirth],
            _ => []
        };

    /// <summary>The refusals of R23 to R25 that need neither the record nor the documents; empty when the body has the
    /// shape of a verification. <paramref name="today"/> is the current UTC day.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> ShapeRefusalsOf(
        IReadOnlyList<VerifiedParticular> verifies,
        VerificationMethod method,
        int documentCount,
        string? source,
        string? sourceReference,
        string? note,
        DateOnly? verifiedOn,
        DateOnly today)
    {
        throw new NotImplementedException();
    }

    /// <summary>The refusals of R23 and R24 that need the particulars and the documents: a particular that is not
    /// filled in; a document that is missing (<c>null</c>), removed, of another party or named twice; no certified
    /// document for <c>CertifiedCopy</c>.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> EvidenceRefusalsOf(
        int partyId,
        PersonParticulars particulars,
        IReadOnlyList<VerifiedParticular> verifies,
        VerificationMethod method,
        IReadOnlyList<IdentityDocument?> documents)
    {
        throw new NotImplementedException();
    }

    /// <summary>R22 to R26: records a verification of <paramref name="partyId"/>, copying from
    /// <paramref name="particulars"/> what it verifies. A refusal throws a <see cref="DomainException"/>.</summary>
    public static IdentityVerification Record(
        int tenantId,
        int partyId,
        int submissionId,
        PersonParticulars particulars,
        IReadOnlyList<VerifiedParticular> verifies,
        VerificationMethod method,
        IReadOnlyList<IdentityDocument> documents,
        DateOnly verifiedOn,
        string? source,
        string? sourceReference,
        string? note,
        int verifiedByUserId,
        string verifiedByName,
        DateTimeOffset recordedAt,
        Guid? publicId = null)
    {
        throw new NotImplementedException();
    }

    /// <summary>R27: withdraws the verification with who, when and why.</summary>
    public void Withdraw(int withdrawnByUserId, DateTimeOffset withdrawnAt, string? reason)
    {
        throw new NotImplementedException();
    }

    /// <summary>R28: in force, verifies <paramref name="particular"/>, and what it kept equals <paramref name="now"/>,
    /// character for character.</summary>
    public bool Covers(VerifiedParticular particular, PersonParticulars now) => throw new NotImplementedException();

    /// <summary>R28: every particular it verified equals <paramref name="now"/>.</summary>
    public bool MatchesParticulars(PersonParticulars now) => throw new NotImplementedException();

    /// <summary>R28: the particulars, in the order of <see cref="VerifiedParticular"/>, that none of
    /// <paramref name="verifications"/> covers.</summary>
    public static IReadOnlyList<VerifiedParticular> Unverified(
        IEnumerable<IdentityVerification> verifications,
        PersonParticulars now)
    {
        throw new NotImplementedException();
    }

    private bool Matches(VerifiedParticular particular, PersonParticulars now) => throw new NotImplementedException();
}

/// <summary>Due-diligence-evidence R24: a document a verification rests on.</summary>
public class IdentityVerificationDocument
{
    private IdentityVerificationDocument()
    {
    }

    public int VerificationId { get; private set; }

    public int DocumentId { get; private set; }

    public int TenantId { get; private set; }

    internal static IdentityVerificationDocument Create(int tenantId, int documentId) => throw new NotImplementedException();
}

/// <summary>
/// Due-diligence-evidence R33, R34: a read of the full number of a document or of a copy, written before anything is
/// returned and never changed or deleted.
/// </summary>
public class DocumentRead
{
    private DocumentRead()
    {
    }

    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public int DocumentId { get; private set; }

    public int? FileId { get; private set; }

    public DocumentReadKind Kind { get; private set; }

    public int ReadByUserId { get; private set; }

    public DateTimeOffset ReadAt { get; private set; }

    /// <summary>R32: the full number was read.</summary>
    public static DocumentRead OfNumber(int tenantId, int documentId, int readByUserId, DateTimeOffset readAt) => throw new NotImplementedException();

    /// <summary>R20: a copy was read.</summary>
    public static DocumentRead OfCopy(int tenantId, int documentId, int fileId, int readByUserId, DateTimeOffset readAt) => throw new NotImplementedException();
}
