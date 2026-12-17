using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-evidence R22 to R28: the statement of a person of the firm that they verified particulars of a party,
/// by a method, from documents of the same party, on a day. It keeps the name and the date of birth it verified, as the
/// submission it read held them, and the name of the person as it was. Due-diligence-enhanced R23 to R25: it may also
/// verify the address and the sources of wealth and of funds, and keeps them too. Kept as written: it is withdrawn, never changed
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

    /// <summary>Due-diligence-identity-checks R23: the identity checks a verification rests on.</summary>
    public const int MaxIdentityChecks = 5;

    /// <summary>Due-diligence-identity-checks R23.</summary>
    public const string IdentityChecksMessage =
        "IdentityChecks names a check that is not an answered check of this party's name and date of birth.";

    /// <summary>Due-diligence-identity-checks R23.</summary>
    public const string IdentityChecksVerifiesMessage = "An identity check supports a verification of the name or the date of birth.";

    /// <summary>Due-diligence-identity-checks R24.</summary>
    public const string CheckOrSourceMessage = "An electronic verification names an identity check or a source.";

    public const string VerifiesMessage =
        "Verifies must name one or more of Name, DateOfBirth, Address, SourceOfWealth and SourceOfFunds, without a repeat.";

    public const string VerifiesNotHeldMessage = "Verifies names something the record does not hold.";

    public const string SourcePartyMessage = "SourceOfWealth and SourceOfFunds are verified on the customer party.";

    public const string SourceNoteMessage = "Note is required when a source of wealth or of funds is verified.";

    /// <summary>Due-diligence-entities R29.</summary>
    public const string StructureNoteMessage = "Note is required when a structure is verified.";

    public const string MethodMessage = "Method must be InPerson, CertifiedCopy, Electronic, Other or Reliance.";

    public const string DocumentsMessage = "Documents must name at most 5 documents of the party that are not removed, without a repeat.";

    public const string DocumentsNeededMessage = "Documents must name at least one document for this method.";

    public const string CertifiedDocumentMessage = "Documents must name at least one document with a certification for the method CertifiedCopy.";

    public const string SourceLengthMessage = "Source must be at most 200 characters.";

    public const string SourceRefusedMessage = "Source is taken for the method Electronic only.";

    public const string SourceReferenceMessage = "SourceReference must be at most 100 characters.";

    public const string SourceReferenceRefusedMessage = "SourceReference is taken for the methods Electronic and Reliance only.";

    public const string NoteRequiredMessage = "Note is required for the method Other.";

    public const string NoteLengthMessage = "Note must be at most 1000 characters.";

    public const string VerifiedOnMessage = "VerifiedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    public const string ReasonMessage = "Reason is required and must be at most 1000 characters.";

    public const string WithdrawnMessage = "The verification is already withdrawn.";

    /// <summary>Due-diligence-reliance R13.</summary>
    public const string RelianceArrangementNeededMessage = "A verification by reliance names a reliance arrangement.";

    /// <summary>Due-diligence-reliance R13.</summary>
    public const string RelianceArrangementMessage =
        "RelianceArrangement must be an inward reliance arrangement of the firm that has not ended.";

    /// <summary>Due-diligence-reliance R13.</summary>
    public const string RelianceArrangementRefusedMessage = "Only a verification by reliance names a reliance arrangement.";

    /// <summary>Due-diligence-reliance R18, R19.</summary>
    public const string RecordsMethodMessage = "Only a verification by reliance has verification records.";

    public const string RecordsWithdrawnMessage = "The verification is withdrawn.";

    public const string RecordsRequestedMessage = "The verification records are already requested or received.";

    public const string RecordsReceivedMessage = "The verification records are already received.";

    public const string RequestedOnMessage =
        "RequestedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    public const string ReceivedOnMessage =
        "ReceivedOn is required and must be a date from 1900-01-01 to the day after the current UTC day, and not before the day of the request.";

    public const string RecordsDocumentsMessage =
        "Documents must name at most 5 documents of the party that are not removed, without a repeat, and none the verification rests on already.";

    public const string RecordsNoteMessage = "Note must be at most 1000 characters.";

    public const string RecordsNoteNeededMessage = "Say what was received when no document is named.";

    private readonly List<IdentityVerificationDocument> _documents = [];

    private readonly List<IdentityVerificationIdentityCheck> _identityChecks = [];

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

    public bool VerifiesAddress { get; private set; }

    public bool VerifiesSourceOfWealth { get; private set; }

    public bool VerifiesSourceOfFunds { get; private set; }

    public string? AddressLine1 { get; private set; }

    public string? AddressLine2 { get; private set; }

    public string? AddressLine3 { get; private set; }

    public string? AddressLine4 { get; private set; }

    public string? AddressCountry { get; private set; }

    /// <summary>Due-diligence-enhanced R23: the source of wealth it verified, as the record held it.</summary>
    public string? SourceOfWealth { get; private set; }

    /// <summary>Due-diligence-enhanced R23: the source of funds it verified, as the record held it.</summary>
    public string? SourceOfFunds { get; private set; }

    /// <summary>Due-diligence-entities R29.</summary>
    public bool VerifiesStructure { get; private set; }

    /// <summary>Due-diligence-entities R29.</summary>
    public bool VerifiesAuthority { get; private set; }

    /// <summary>Due-diligence-entities R29: the legal name of an entity, when it verifies the name of one.</summary>
    public string? LegalName { get; private set; }

    public string? RegistrationNumber { get; private set; }

    /// <summary>Due-diligence-entities R29: what it kept of the structure, when it verifies it.</summary>
    public string? LegalForm { get; private set; }

    public string? Country { get; private set; }

    public DateOnly? FormedOn { get; private set; }

    public string? Structure { get; private set; }

    /// <summary>Due-diligence-entities R29: the authority it kept, when it verifies it.</summary>
    public string? Authority { get; private set; }

    /// <summary>Due-diligence-enhanced R23: the address it verified, as the record held it, or null.</summary>
    public Address? VerifiedAddress => AddressLine1 is { } first && AddressCountry is { } country
        ? Address.FromStored(
            new[] { first, AddressLine2, AddressLine3, AddressLine4 }.OfType<string>().ToList(),
            country)
        : null;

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

    /// <summary>Due-diligence-identity-checks R27: the mechanism of its link, or none.</summary>
    public LinkMechanism? LinkMechanism { get; private set; }

    public string? LinkNote { get; private set; }

    /// <summary>R28: the day the link was made, set with who and when once it is completed.</summary>
    public DateOnly? LinkCompletedOn { get; private set; }

    public int? LinkCompletedByUserId { get; private set; }

    public string? LinkCompletedByName { get; private set; }

    public DateTimeOffset? LinkCompletedAt { get; private set; }

    public string? LinkCompletionNote { get; private set; }

    /// <summary>R29: the receipt of a first payment and what was copied of it.</summary>
    public int? LinkReceiptTransactionId { get; private set; }

    public DateOnly? LinkReceiptValueDate { get; private set; }

    public string? LinkReceiptPayerName { get; private set; }

    public string? LinkReceiptPayerAccount { get; private set; }

    /// <summary>Due-diligence-reliance R13, R15: the inward arrangement a verification by reliance names.</summary>
    public int? RelianceArrangementId { get; private set; }

    /// <summary>Due-diligence-reliance R15: the firm name of the arrangement as it was at the write.</summary>
    public string? RelianceFirmName { get; private set; }

    /// <summary>Due-diligence-reliance R18: the day the firm asked the other firm for its verification records.</summary>
    public DateOnly? RecordsRequestedOn { get; private set; }

    public int? RecordsRequestedByUserId { get; private set; }

    public string? RecordsRequestedByName { get; private set; }

    public DateTimeOffset? RecordsRequestedAt { get; private set; }

    /// <summary>Due-diligence-reliance R19: the day the verification records came.</summary>
    public DateOnly? RecordsReceivedOn { get; private set; }

    public int? RecordsReceivedByUserId { get; private set; }

    public string? RecordsReceivedByName { get; private set; }

    public DateTimeOffset? RecordsReceivedAt { get; private set; }

    public string? RecordsNote { get; private set; }

    /// <summary>Due-diligence-reliance R17: the state of the verification records of a verification by reliance; null
    /// for another method.</summary>
    public RelianceRecordsState? RecordsState => Method != VerificationMethod.Reliance
        ? null
        : RecordsReceivedOn is not null
            ? RelianceRecordsState.Received
            : RecordsRequestedOn is not null
                ? RelianceRecordsState.Requested
                : RelianceRecordsState.NotRequested;

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>Due-diligence-identity-checks R27, R28: the link, or null.</summary>
    public VerificationLink? Link => LinkMechanism is { } mechanism
        ? new VerificationLink(
            mechanism,
            LinkNote,
            LinkCompletedOn is { } on && LinkCompletedByUserId is { } by && LinkCompletedByName is { } name && LinkCompletedAt is { } at
                ? new LinkCompletion(
                    on, by, name, at, LinkCompletionNote,
                    LinkReceiptTransactionId is { } transaction && LinkReceiptValueDate is { } valueDate
                        ? new LinkReceipt(transaction, valueDate, LinkReceiptPayerName, LinkReceiptPayerAccount)
                        : null)
                : null)
        : null;

    /// <summary>The documents it rests on.</summary>
    public IReadOnlyList<IdentityVerificationDocument> Documents => _documents;

    /// <summary>Due-diligence-identity-checks R23: the identity checks it rests on.</summary>
    public IReadOnlyList<IdentityVerificationIdentityCheck> IdentityChecks => _identityChecks;

    /// <summary>R28: not withdrawn.</summary>
    public bool IsInForce => WithdrawnAt is null;

    /// <summary>What it verifies, in the order of <see cref="VerifiedParticular"/>.</summary>
    public IReadOnlyList<VerifiedParticular> Verifies =>
        new (bool Set, VerifiedParticular Particular)[]
            {
                (VerifiesName, VerifiedParticular.Name),
                (VerifiesDateOfBirth, VerifiedParticular.DateOfBirth),
                (VerifiesAddress, VerifiedParticular.Address),
                (VerifiesSourceOfWealth, VerifiedParticular.SourceOfWealth),
                (VerifiesSourceOfFunds, VerifiedParticular.SourceOfFunds),
                (VerifiesStructure, VerifiedParticular.Structure),
                (VerifiesAuthority, VerifiedParticular.Authority)
            }
            .Where(entry => entry.Set)
            .Select(entry => entry.Particular)
            .ToList();

    /// <summary>Due-diligence-enhanced R23: the particulars that are sources of the relationship.</summary>
    public static bool IsSource(VerifiedParticular particular) =>
        particular is VerifiedParticular.SourceOfWealth or VerifiedParticular.SourceOfFunds;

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
        DateOnly today,
        int identityCheckCount = 0,
        bool namesArrangement = false)
    {
        var refusals = new List<DueDiligenceRefusal>();
        if (verifies.Count < 1
            || verifies.Count > Enum.GetValues<VerifiedParticular>().Length
            || verifies.Distinct().Count() != verifies.Count
            || verifies.Any(particular => !Enum.IsDefined(particular)))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Verifies), VerifiesMessage));
        }

        if (!Enum.IsDefined(method))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Method), MethodMessage));
            return refusals;
        }

        if (documentCount > MaxDocuments)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Documents), DocumentsMessage));
        }
        else if (documentCount == 0 && method is VerificationMethod.InPerson or VerificationMethod.CertifiedCopy)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Documents), DocumentsNeededMessage));
        }

        // Due-diligence-identity-checks R23: at most 5 checks, on a verification of the name or the date of birth.
        if (identityCheckCount > MaxIdentityChecks)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(IdentityChecks), IdentityChecksMessage));
        }
        else if (identityCheckCount > 0
                 && !verifies.Contains(VerifiedParticular.Name)
                 && !verifies.Contains(VerifiedParticular.DateOfBirth))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(IdentityChecks), IdentityChecksVerifiesMessage));
        }

        var trimmedSource = PersonParticulars.Normalise(source);
        var trimmedReference = PersonParticulars.Normalise(sourceReference);
        if (method == VerificationMethod.Electronic)
        {
            // Due-diligence-identity-checks R24: an electronic verification names an identity check or a source.
            if (trimmedSource is null && identityCheckCount == 0)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(Source), CheckOrSourceMessage));
            }
            else if (trimmedSource is { Length: > SourceMaxLength })
            {
                refusals.Add(new DueDiligenceRefusal(nameof(Source), SourceLengthMessage));
            }

            if (trimmedReference is { Length: > SourceReferenceMaxLength })
            {
                refusals.Add(new DueDiligenceRefusal(nameof(SourceReference), SourceReferenceMessage));
            }
        }
        else
        {
            if (source is not null)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(Source), SourceRefusedMessage));
            }

            // Due-diligence-reliance R13: the reference of the other firm is taken for Reliance too.
            if (method == VerificationMethod.Reliance)
            {
                if (trimmedReference is { Length: > SourceReferenceMaxLength } || (sourceReference is not null && trimmedReference is null))
                {
                    refusals.Add(new DueDiligenceRefusal(nameof(SourceReference), SourceReferenceMessage));
                }
            }
            else if (sourceReference is not null)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(SourceReference), SourceReferenceRefusedMessage));
            }
        }

        // Due-diligence-reliance R13: a verification by reliance names an arrangement, and only it.
        if (method == VerificationMethod.Reliance && !namesArrangement)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(RelianceArrangement), RelianceArrangementNeededMessage));
        }
        else if (method != VerificationMethod.Reliance && namesArrangement)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(RelianceArrangement), RelianceArrangementRefusedMessage));
        }

        switch (PersonParticulars.Normalise(note))
        {
            case null when verifies.Any(IsSource):
                refusals.Add(new DueDiligenceRefusal(nameof(Note), SourceNoteMessage));
                break;
            case null when verifies.Contains(VerifiedParticular.Structure):
                refusals.Add(new DueDiligenceRefusal(nameof(Note), StructureNoteMessage));
                break;
            case null when method == VerificationMethod.Other:
                refusals.Add(new DueDiligenceRefusal(nameof(Note), NoteRequiredMessage));
                break;
            case { Length: > NoteMaxLength }:
                refusals.Add(new DueDiligenceRefusal(nameof(Note), NoteLengthMessage));
                break;
        }

        if (verifiedOn is not { } day || !EvidenceDays.IsTypedDay(day, today))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(VerifiedOn), VerifiedOnMessage));
        }

        return refusals;
    }

    /// <summary>Due-diligence-reliance R13: the arrangement a verification by reliance names, as the handler found it
    /// under the tenant filter (null when it is unknown or of another Tenant).</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RelianceRefusalsOf(VerificationMethod method, RelianceArrangement? arrangement) =>
        method == VerificationMethod.Reliance
        && arrangement is not { Direction: RelianceDirection.Inward, InForce: true }
            ? [new DueDiligenceRefusal(nameof(RelianceArrangement), RelianceArrangementMessage)]
            : [];

    /// <summary>The refusals of R23 and R24 that need the particulars and the documents: a particular that is not
    /// filled in; a document that is missing (<c>null</c>), removed, of another party or named twice; no certified
    /// document for <c>CertifiedCopy</c>. Due-diligence-enhanced R23: <paramref name="relationship"/> is the relationship
    /// of the current submission when the party is the Customer party, else null, and a source is verified only
    /// there.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> EvidenceRefusalsOf(
        int partyId,
        PartyParticulars now,
        IReadOnlyList<VerifiedParticular> verifies,
        VerificationMethod method,
        IReadOnlyList<IdentityDocument?> documents,
        DueDiligenceRelationship? relationship = null,
        IReadOnlyList<DueDiligenceIdentityCheck?>? identityChecks = null)
    {
        var refusals = new List<DueDiligenceRefusal>();
        if (verifies.Any(IsSource) && relationship is null)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Verifies), SourcePartyMessage));
        }
        else if (verifies.Any(particular => !Holds(now, particular, relationship)))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Verifies), VerifiesNotHeldMessage));
        }

        if (documents.Any(document => document is null || document.IsRemoved || document.PartyId != partyId)
            || documents.Distinct().Count() != documents.Count)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Documents), DocumentsMessage));
        }
        else if (method == VerificationMethod.CertifiedCopy && !documents.Any(document => document!.Certification is not null))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Documents), CertifiedDocumentMessage));
        }

        // Due-diligence-identity-checks R23: answered checks of the same party, of the particulars, each named once.
        var checks = identityChecks ?? [];
        var person = now.Person ?? PersonParticulars.Empty;
        if (checks.Any(check => check is not { Status: IdentityCheckStatus.Answered } || check.PartyId != partyId || !check.IsOf(person))
            || checks.Distinct().Count() != checks.Count)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(IdentityChecks), IdentityChecksMessage));
        }

        return refusals;
    }

    /// <summary>R23, due-diligence-enhanced R23, due-diligence-entities R29: whether the party holds what
    /// <paramref name="particular"/> would verify. A person has no structure, an entity no date of birth, and only a
    /// party that acts on behalf has an authority.</summary>
    private static bool Holds(PartyParticulars now, VerifiedParticular particular, DueDiligenceRelationship? relationship) =>
        (now.Entity, particular) switch
        {
            (null, VerifiedParticular.Name) => now.Person?.FamilyName is not null,
            (null, VerifiedParticular.DateOfBirth) => now.Person?.DateOfBirth is not null,
            (null, VerifiedParticular.Address) => now.Person?.Address is not null,
            (null, VerifiedParticular.Structure) => false,
            ({ } entity, VerifiedParticular.Name) => entity.LegalName is not null,
            ({ }, VerifiedParticular.DateOfBirth) => false,
            ({ } entity, VerifiedParticular.Address) => entity.Address is not null,
            ({ } entity, VerifiedParticular.Structure) => entity.Structure is not null,
            (_, VerifiedParticular.SourceOfWealth) => relationship?.SourceOfWealth is not null,
            (_, VerifiedParticular.SourceOfFunds) => relationship?.SourceOfFunds is not null,
            (_, VerifiedParticular.Authority) => now.Authority is not null,
            _ => false
        };

    /// <summary>R22 to R26: records a verification of <paramref name="partyId"/>, copying from
    /// <paramref name="particulars"/> and (due-diligence-enhanced R23) <paramref name="relationship"/> what it verifies.
    /// A refusal throws a <see cref="DomainException"/>.</summary>
    public static IdentityVerification Record(
        int tenantId,
        int partyId,
        int submissionId,
        PartyParticulars now,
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
        Guid? publicId = null,
        DueDiligenceRelationship? relationship = null,
        IReadOnlyList<DueDiligenceIdentityCheck>? identityChecks = null,
        LinkStatement? link = null,
        RelianceArrangement? arrangement = null)
    {
        var today = DateOnly.FromDateTime(recordedAt.UtcDateTime);
        var checks = identityChecks ?? [];
        if (ShapeRefusalsOf(
                    verifies, method, documents.Count, source, sourceReference, note, verifiedOn, today, checks.Count,
                    namesArrangement: arrangement is not null || method == VerificationMethod.Reliance)
                .Concat(RelianceRefusalsOf(method, arrangement))
                .Concat(VerificationLink.RefusalsOf(method, link, today))
                .Concat(EvidenceRefusalsOf(partyId, now, verifies, method, documents, relationship, checks))
                .FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        var particulars = now.Person ?? PersonParticulars.Empty;
        var entity = now.Entity;
        var name = verifies.Contains(VerifiedParticular.Name);
        var personName = name && entity is null;
        var dateOfBirth = verifies.Contains(VerifiedParticular.DateOfBirth);
        var address = verifies.Contains(VerifiedParticular.Address) ? entity?.Address ?? particulars.Address : null;
        var structure = verifies.Contains(VerifiedParticular.Structure);
        var authority = verifies.Contains(VerifiedParticular.Authority);
        var wealth = verifies.Contains(VerifiedParticular.SourceOfWealth);
        var funds = verifies.Contains(VerifiedParticular.SourceOfFunds);
        var verification = new IdentityVerification
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            SubmissionId = submissionId,
            Method = method,
            VerifiesName = name,
            VerifiesDateOfBirth = dateOfBirth,
            FirstName = personName ? particulars.FirstName : null,
            MiddleNames = personName ? particulars.MiddleNames : null,
            FamilyName = personName ? particulars.FamilyName : null,
            LegalName = name && entity is not null ? entity.LegalName : null,
            RegistrationNumber = name && entity is not null ? entity.RegistrationNumber : null,
            VerifiesStructure = structure,
            LegalForm = structure ? entity!.LegalForm : null,
            Country = structure ? entity!.Country : null,
            FormedOn = structure ? entity!.FormedOn : null,
            Structure = structure ? entity!.Structure : null,
            VerifiesAuthority = authority,
            Authority = authority ? now.Authority : null,
            DateOfBirth = dateOfBirth ? particulars.DateOfBirth : null,
            VerifiesAddress = address is not null,
            AddressLine1 = address?.Lines.ElementAtOrDefault(0),
            AddressLine2 = address?.Lines.ElementAtOrDefault(1),
            AddressLine3 = address?.Lines.ElementAtOrDefault(2),
            AddressLine4 = address?.Lines.ElementAtOrDefault(3),
            AddressCountry = address?.Country,
            VerifiesSourceOfWealth = wealth,
            VerifiesSourceOfFunds = funds,
            SourceOfWealth = wealth ? relationship!.SourceOfWealth : null,
            SourceOfFunds = funds ? relationship!.SourceOfFunds : null,
            VerifiedOn = verifiedOn,
            Source = PersonParticulars.Normalise(source),
            SourceReference = PersonParticulars.Normalise(sourceReference),
            Note = PersonParticulars.Normalise(note),
            VerifiedByUserId = verifiedByUserId,
            VerifiedByName = verifiedByName,
            RecordedAt = recordedAt,
            LinkMechanism = link?.Mechanism,
            LinkNote = PersonParticulars.Normalise(link?.Note),
            RelianceArrangementId = method == VerificationMethod.Reliance ? arrangement!.Id : null,
            RelianceFirmName = method == VerificationMethod.Reliance ? arrangement!.FirmName : null
        };

        // Due-diligence-identity-checks R28: a link complete at the write keeps the verifier and the time of the write.
        if (link?.CompletedOn is { } completedOn)
        {
            verification.LinkCompletedOn = completedOn;
            verification.LinkCompletedByUserId = verifiedByUserId;
            verification.LinkCompletedByName = verifiedByName;
            verification.LinkCompletedAt = recordedAt;
        }
        foreach (var document in documents)
        {
            verification._documents.Add(IdentityVerificationDocument.Create(tenantId, document.Id));
        }

        foreach (var check in checks)
        {
            verification._identityChecks.Add(IdentityVerificationIdentityCheck.Create(tenantId, check.Id));
        }

        return verification;
    }

    /// <summary>Due-diligence-reliance R18: the refusals of recording that the records were requested on
    /// <paramref name="requestedOn"/>.</summary>
    public IReadOnlyList<DueDiligenceRefusal> RequestRecordsRefusalsOf(DateOnly? requestedOn, DateOnly today)
    {
        if (RecordsRefusal() is { } refusal)
        {
            return [refusal];
        }

        if (RecordsState != RelianceRecordsState.NotRequested)
        {
            return [new DueDiligenceRefusal("Records", RecordsRequestedMessage)];
        }

        return requestedOn is { } day && EvidenceDays.IsTypedDay(day, today)
            ? []
            : [new DueDiligenceRefusal("RequestedOn", RequestedOnMessage)];
    }

    /// <summary>Due-diligence-reliance R18: records the request, with who and when. A request is not undone.</summary>
    public void RequestRecords(DateOnly requestedOn, DueDiligenceActor by, DateTimeOffset at)
    {
        Refuse(RequestRecordsRefusalsOf(requestedOn, DateOnly.FromDateTime(at.UtcDateTime)));
        RecordsRequestedOn = requestedOn;
        RecordsRequestedByUserId = by.UserId;
        RecordsRequestedByName = by.Name;
        RecordsRequestedAt = at;
    }

    /// <summary>Due-diligence-reliance R19: the refusals of recording that the records came on
    /// <paramref name="receivedOn"/> with <paramref name="documents"/> (null for one that was not found).</summary>
    public IReadOnlyList<DueDiligenceRefusal> ReceiveRecordsRefusalsOf(
        DateOnly? receivedOn, IReadOnlyList<IdentityDocument?> documents, string? note, DateOnly today)
    {
        if (RecordsRefusal() is { } refusal)
        {
            return [refusal];
        }

        if (RecordsState == RelianceRecordsState.Received)
        {
            return [new DueDiligenceRefusal("Records", RecordsReceivedMessage)];
        }

        var refusals = new List<DueDiligenceRefusal>();
        if (receivedOn is not { } day || !EvidenceDays.IsTypedDay(day, today) || day < RecordsRequestedOn)
        {
            refusals.Add(new DueDiligenceRefusal("ReceivedOn", ReceivedOnMessage));
        }

        if (documents.Count > MaxDocuments
            || documents.Any(document => document is null || document.IsRemoved || document.PartyId != PartyId
                                         || _documents.Any(row => row.DocumentId == document.Id))
            || documents.Select(document => document?.Id).Distinct().Count() != documents.Count)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Documents), RecordsDocumentsMessage));
        }

        var trimmed = PersonParticulars.Normalise(note);
        if (note is not null && (trimmed is null || trimmed.Length > NoteMaxLength))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Note), trimmed is null ? RecordsNoteNeededMessage : RecordsNoteMessage));
        }
        else if (trimmed is null && documents.Count == 0)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Note), RecordsNoteNeededMessage));
        }

        return refusals;
    }

    /// <summary>Due-diligence-reliance R19: records the receipt, with who and when; the verification rests on
    /// <paramref name="documents"/> from then on, each marked as having come with the records. A receipt is not
    /// undone.</summary>
    public void ReceiveRecords(
        DateOnly receivedOn, IReadOnlyList<IdentityDocument> documents, string? note, DueDiligenceActor by, DateTimeOffset at)
    {
        Refuse(ReceiveRecordsRefusalsOf(receivedOn, documents, note, DateOnly.FromDateTime(at.UtcDateTime)));
        RecordsReceivedOn = receivedOn;
        RecordsReceivedByUserId = by.UserId;
        RecordsReceivedByName = by.Name;
        RecordsReceivedAt = at;
        RecordsNote = PersonParticulars.Normalise(note);
        foreach (var document in documents)
        {
            _documents.Add(IdentityVerificationDocument.WithTheRecords(TenantId, document.Id));
        }
    }

    /// <summary>Due-diligence-reliance R18, R19: only a verification by reliance in force has verification records.</summary>
    private DueDiligenceRefusal? RecordsRefusal() =>
        Method != VerificationMethod.Reliance
            ? new DueDiligenceRefusal("Records", RecordsMethodMessage)
            : !IsInForce
                ? new DueDiligenceRefusal("Records", RecordsWithdrawnMessage)
                : null;

    private static void Refuse(IReadOnlyList<DueDiligenceRefusal> refusals)
    {
        if (refusals.FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }
    }

    /// <summary>Due-diligence-identity-checks R28, R29: the refusals of completing the link on
    /// <paramref name="completedOn"/>, with a receipt or not; empty when it may be completed. Whether the receipt is a
    /// deposit of the Customer is the handler's. <paramref name="today"/> is the current UTC day.</summary>
    public IReadOnlyList<DueDiligenceRefusal> CompletionRefusalsOf(DateOnly completedOn, string? note, bool withReceipt, DateOnly today)
    {
        if (!IsInForce || Link is not { IsOpen: true })
        {
            return [new DueDiligenceRefusal("Link", VerificationLink.NoOpenLinkMessage)];
        }

        if (!EvidenceDays.IsTypedDay(completedOn, today))
        {
            return [new DueDiligenceRefusal("Link", VerificationLink.CompletedOnMessage)];
        }

        if (PersonParticulars.Normalise(note) is { Length: > VerificationLink.NoteMaxLength })
        {
            return [new DueDiligenceRefusal("Note", VerificationLink.NoteMessage)];
        }

        // R29: a receipt completes a link by first payment only; without one, a person says how they know.
        if (withReceipt && LinkMechanism != Enums.LinkMechanism.FirstPayment)
        {
            return [new DueDiligenceRefusal("Receipt", VerificationLink.ReceiptMechanismMessage)];
        }

        return !withReceipt && LinkMechanism == Enums.LinkMechanism.FirstPayment && PersonParticulars.Normalise(note) is null
            ? [new DueDiligenceRefusal("Note", VerificationLink.FirstPaymentNoteMessage)]
            : [];
    }

    /// <summary>Due-diligence-identity-checks R28, R29: completes the open link, with who and when. A completion is not
    /// undone or changed.</summary>
    public void CompleteLink(DateOnly completedOn, string? note, LinkReceipt? receipt, DueDiligenceActor by, DateTimeOffset at)
    {
        if (CompletionRefusalsOf(completedOn, note, receipt is not null, DateOnly.FromDateTime(at.UtcDateTime)).FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        LinkCompletedOn = completedOn;
        LinkCompletedByUserId = by.UserId;
        LinkCompletedByName = by.Name;
        LinkCompletedAt = at;
        LinkCompletionNote = PersonParticulars.Normalise(note);
        LinkReceiptTransactionId = receipt?.TransactionId;
        LinkReceiptValueDate = receipt?.ValueDate;
        LinkReceiptPayerName = receipt?.PayerName;
        LinkReceiptPayerAccount = receipt?.PayerAccount;
    }

    /// <summary>R27: withdraws the verification with who, when and why.</summary>
    public void Withdraw(int withdrawnByUserId, DateTimeOffset withdrawnAt, string? reason)
    {
        if (!IsInForce)
        {
            throw new DomainException(WithdrawnMessage);
        }

        if (PersonParticulars.Normalise(reason) is not { Length: <= ReasonMaxLength } trimmed)
        {
            throw new DomainException(ReasonMessage);
        }

        WithdrawnByUserId = withdrawnByUserId;
        WithdrawnAt = withdrawnAt;
        WithdrawalReason = trimmed;
    }

    /// <summary>R28; due-diligence-enhanced R25: in force, verifies <paramref name="particular"/>, and what it kept
    /// equals <paramref name="now"/> or, for a source, <paramref name="relationship"/>, character for character.</summary>
    public bool Covers(VerifiedParticular particular, PartyParticulars now, DueDiligenceRelationship? relationship = null) =>
        IsInForce && Verifies.Contains(particular) && Matches(particular, now, relationship);

    /// <summary>R28; due-diligence-enhanced R25: everything it verified equals what the record holds now.</summary>
    public bool MatchesParticulars(PartyParticulars now, DueDiligenceRelationship? relationship = null) =>
        Verifies.All(particular => Matches(particular, now, relationship));

    /// <summary>R28; due-diligence-enhanced R17: of what the level asks for (<paramref name="asksFor"/>, the name and
    /// the date of birth when null), the particulars that none of <paramref name="verifications"/> covers, in their
    /// order.</summary>
    public static IReadOnlyList<VerifiedParticular> Unverified(
        IEnumerable<IdentityVerification> verifications,
        PartyParticulars now,
        IReadOnlyList<VerifiedParticular>? asksFor = null,
        DueDiligenceRelationship? relationship = null)
    {
        var list = verifications.ToList();
        return (asksFor ?? [VerifiedParticular.Name, VerifiedParticular.DateOfBirth])
            .Where(particular => !list.Any(verification => verification.Covers(particular, now, relationship)))
            .ToList();
    }

    private bool Matches(VerifiedParticular particular, PartyParticulars party, DueDiligenceRelationship? relationship) =>
        (party.Entity, particular) switch
        {
            ({ } entity, VerifiedParticular.Name) => LegalName is not null
                                                     && string.Equals(LegalName, entity.LegalName, StringComparison.Ordinal)
                                                     && string.Equals(RegistrationNumber, entity.RegistrationNumber, StringComparison.Ordinal),
            ({ } entity, VerifiedParticular.Address) => VerifiedAddress is { } kept
                                                        && entity.Address is { } address
                                                        && string.Equals(kept.Country, address.Country, StringComparison.Ordinal)
                                                        && kept.Lines.SequenceEqual(address.Lines, StringComparer.Ordinal),
            ({ } entity, VerifiedParticular.Structure) => Structure is not null
                                                          && string.Equals(LegalForm, entity.LegalForm, StringComparison.Ordinal)
                                                          && string.Equals(Country, entity.Country, StringComparison.Ordinal)
                                                          && FormedOn == entity.FormedOn
                                                          && string.Equals(Structure, entity.Structure, StringComparison.Ordinal),
            ({ }, VerifiedParticular.DateOfBirth) => false,
            (_, VerifiedParticular.Authority) => Authority is not null
                                                 && string.Equals(Authority, party.Authority, StringComparison.Ordinal),
            (null, VerifiedParticular.Structure) => false,
            _ => Matches(particular, party.Person ?? PersonParticulars.Empty, relationship)
        };

    private bool Matches(VerifiedParticular particular, PersonParticulars now, DueDiligenceRelationship? relationship) =>
        particular switch
        {
            VerifiedParticular.Name => string.Equals(FirstName, now.FirstName, StringComparison.Ordinal)
                                       && string.Equals(MiddleNames, now.MiddleNames, StringComparison.Ordinal)
                                       && string.Equals(FamilyName, now.FamilyName, StringComparison.Ordinal),
            VerifiedParticular.DateOfBirth => DateOfBirth == now.DateOfBirth,
            VerifiedParticular.Address => VerifiedAddress is { } kept
                                          && now.Address is { } address
                                          && string.Equals(kept.Country, address.Country, StringComparison.Ordinal)
                                          && kept.Lines.SequenceEqual(address.Lines, StringComparer.Ordinal),
            VerifiedParticular.SourceOfWealth => SourceOfWealth is not null
                                                 && string.Equals(SourceOfWealth, relationship?.SourceOfWealth, StringComparison.Ordinal),
            VerifiedParticular.SourceOfFunds => SourceOfFunds is not null
                                                && string.Equals(SourceOfFunds, relationship?.SourceOfFunds, StringComparison.Ordinal),
            _ => false
        };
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

    /// <summary>Due-diligence-reliance R19: whether the document came with the verification records.</summary>
    public bool WithRecords { get; private set; }

    internal static IdentityVerificationDocument Create(int tenantId, int documentId) =>
        new() { TenantId = tenantId, DocumentId = documentId };

    /// <summary>Due-diligence-reliance R19: a document that came with the verification records.</summary>
    internal static IdentityVerificationDocument WithTheRecords(int tenantId, int documentId) =>
        new() { TenantId = tenantId, DocumentId = documentId, WithRecords = true };
}

/// <summary>Due-diligence-identity-checks R23: an identity check a verification rests on.</summary>
public class IdentityVerificationIdentityCheck
{
    private IdentityVerificationIdentityCheck()
    {
    }

    public int VerificationId { get; private set; }

    public int IdentityCheckId { get; private set; }

    public int TenantId { get; private set; }

    internal static IdentityVerificationIdentityCheck Create(int tenantId, int identityCheckId) =>
        new() { TenantId = tenantId, IdentityCheckId = identityCheckId };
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
    public static DocumentRead OfNumber(int tenantId, int documentId, int readByUserId, DateTimeOffset readAt) =>
        new()
        {
            TenantId = tenantId, DocumentId = documentId, Kind = DocumentReadKind.Number,
            ReadByUserId = readByUserId, ReadAt = readAt
        };

    /// <summary>R20: a copy was read.</summary>
    public static DocumentRead OfCopy(int tenantId, int documentId, int fileId, int readByUserId, DateTimeOffset readAt) =>
        new()
        {
            TenantId = tenantId, DocumentId = documentId, FileId = fileId, Kind = DocumentReadKind.Copy,
            ReadByUserId = readByUserId, ReadAt = readAt
        };
}
