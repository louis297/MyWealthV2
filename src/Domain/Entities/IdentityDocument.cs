using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-evidence R7 to R15, R19: a record of one document about a party of a due diligence record, as fields.
/// Written once: nothing changes its fields. It is removed while no verification rests on it, and the removal clears
/// its values and removes each copy; the row stays. Whether a verification rests on it is told by the caller. No domain
/// event (R37).
/// </summary>
public class IdentityDocument : BaseAuditableEntity
{
    public const int DescriptionMaxLength = 200;

    public const int NumberMaxLength = 50;

    /// <summary>R13: documents of a party that are not removed.</summary>
    public const int MaxPerParty = 20;

    /// <summary>R15: copies of a document that are not removed.</summary>
    public const int MaxFiles = 10;

    public const string TypeMessage = "Type must be one of the document types.";

    public const string DescriptionRequiredMessage = "Description is required for the type Other.";

    public const string DescriptionLengthMessage = "Description must be at most 200 characters.";

    public const string IssuingCountryRequiredMessage = "IssuingCountry is required for this type.";

    public const string IssuingCountryMessage = "IssuingCountry must be a country code of the list.";

    public const string NumberRequiredMessage = "Number is required for this type.";

    public const string NumberLengthMessage = "Number must be at most 50 characters.";

    public const string BankDocumentNumberMessage = "A bank document takes no number.";

    public const string SupportingNumberMessage = "A supporting document takes no number.";

    public const string SupportingDescriptionMessage = "Description is required for a supporting document.";

    /// <summary>Due-diligence-entities R28.</summary>
    public const string EntityNumberMessage = "An entity document takes no number.";

    /// <summary>Due-diligence-entities R28.</summary>
    public const string EntityDescriptionMessage = "Description is required for an entity document.";

    public const string ExpiryDateRequiredMessage = "ExpiryDate is required for this type.";

    public const string ExpiryDateMessage = "ExpiryDate must be a date from 1900-01-01 to 2200-12-31, not before IssueDate.";

    public const string IssueDateMessage = "IssueDate must be a date from 1900-01-01 to the day after the current UTC day.";

    public const string DocumentsMessage = "A party holds at most 20 documents.";

    public const string FilesMessage = "A document holds at most 10 copies.";

    private static readonly IdentityDocumentType[] NumberRequired =
    [
        IdentityDocumentType.Passport,
        IdentityDocumentType.TravelDocument,
        IdentityDocumentType.NationalIdentityCard,
        IdentityDocumentType.DriverLicence,
        IdentityDocumentType.FirearmsLicence
    ];

    private static readonly IdentityDocumentType[] ExpiryRequired =
    [
        IdentityDocumentType.Passport,
        IdentityDocumentType.TravelDocument,
        IdentityDocumentType.DriverLicence,
        IdentityDocumentType.FirearmsLicence
    ];

    private readonly List<IdentityDocumentFile> _files = [];

    private IdentityDocument()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The <see cref="DueDiligenceParty"/> the document is about.</summary>
    public int PartyId { get; private set; }

    public IdentityDocumentType Type { get; private set; }

    public string? Description { get; private set; }

    public string? IssuingCountry { get; private set; }

    public string? Number { get; private set; }

    /// <summary>R10: the letters and digits of <see cref="Number"/> in upper case, for the same-number match only.</summary>
    public string? NumberNormalized { get; private set; }

    public DateOnly? IssueDate { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public string? CertifierName { get; private set; }

    public string? CertifierCapacity { get; private set; }

    public DateOnly? CertifiedOn { get; private set; }

    public int RecordedByUserId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public int? RemovedByUserId { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>Every copy, removed ones too.</summary>
    public IReadOnlyList<IdentityDocumentFile> Files => _files;

    public bool IsRemoved => RemovedAt is not null;

    /// <summary>Due-diligence-enhanced R20: worked out from the type.</summary>
    public DocumentGroup Group => GroupOf(Type);

    /// <summary>Due-diligence-enhanced R20: the eleven types of KY2 are identity documents, the seven that follow
    /// supporting documents. Due-diligence-entities R28: the last five are entity documents.</summary>
    public static DocumentGroup GroupOf(IdentityDocumentType type) => type switch
    {
        >= IdentityDocumentType.TrustDeed => DocumentGroup.Entity,
        >= IdentityDocumentType.InvestmentStatement => DocumentGroup.Supporting,
        _ => DocumentGroup.Identity
    };

    /// <summary>R12: the certification, or <c>null</c>.</summary>
    public DocumentCertification? Certification =>
        CertifierName is { } name && CertifierCapacity is { } capacity && CertifiedOn is { } on
            ? DocumentCertification.FromStored(name, capacity, on)
            : null;

    /// <summary>The refusals of R9 to R11 for the values as sent (the certification is R12's); empty when they can be
    /// stored. Due-diligence-enhanced R21: a supporting document needs a description and takes no number; its country
    /// may be left out. <paramref name="today"/> is the current UTC day.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        IdentityDocumentType type,
        string? description,
        string? issuingCountry,
        string? number,
        DateOnly? issueDate,
        DateOnly? expiryDate,
        DateOnly today)
    {
        var refusals = new List<DueDiligenceRefusal>();
        if (!Enum.IsDefined(type))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Type), TypeMessage));
            return refusals;
        }

        var group = GroupOf(type);
        var supporting = group != DocumentGroup.Identity;
        switch (PersonParticulars.Normalise(description))
        {
            case null when type == IdentityDocumentType.Other:
                refusals.Add(new DueDiligenceRefusal(nameof(Description), DescriptionRequiredMessage));
                break;
            case null when group == DocumentGroup.Entity:
                refusals.Add(new DueDiligenceRefusal(nameof(Description), EntityDescriptionMessage));
                break;
            case null when supporting:
                refusals.Add(new DueDiligenceRefusal(nameof(Description), SupportingDescriptionMessage));
                break;
            case { Length: > DescriptionMaxLength }:
                refusals.Add(new DueDiligenceRefusal(nameof(Description), DescriptionLengthMessage));
                break;
        }

        switch (PersonParticulars.Normalise(issuingCountry))
        {
            case null when type != IdentityDocumentType.Other && !supporting:
                refusals.Add(new DueDiligenceRefusal(nameof(IssuingCountry), IssuingCountryRequiredMessage));
                break;
            case { } code when !Instruments.Countries.All.Any(country => country.Code == code.ToUpperInvariant()):
                refusals.Add(new DueDiligenceRefusal(nameof(IssuingCountry), IssuingCountryMessage));
                break;
        }

        switch (PersonParticulars.Normalise(number))
        {
            case { } when type == IdentityDocumentType.BankDocument:
                refusals.Add(new DueDiligenceRefusal(nameof(Number), BankDocumentNumberMessage));
                break;
            case { } when group == DocumentGroup.Entity:
                refusals.Add(new DueDiligenceRefusal(nameof(Number), EntityNumberMessage));
                break;
            case { } when supporting:
                refusals.Add(new DueDiligenceRefusal(nameof(Number), SupportingNumberMessage));
                break;
            case null when NumberRequired.Contains(type):
                refusals.Add(new DueDiligenceRefusal(nameof(Number), NumberRequiredMessage));
                break;
            case { Length: > NumberMaxLength }:
                refusals.Add(new DueDiligenceRefusal(nameof(Number), NumberLengthMessage));
                break;
        }

        if (issueDate is { } issued && !EvidenceDays.IsTypedDay(issued, today))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(IssueDate), IssueDateMessage));
        }

        if (expiryDate is { } expires)
        {
            if (expires < EvidenceDays.Earliest || expires > EvidenceDays.LatestExpiry || expires < issueDate)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(ExpiryDate), ExpiryDateMessage));
            }
        }
        else if (ExpiryRequired.Contains(type))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(ExpiryDate), ExpiryDateRequiredMessage));
        }

        return refusals;
    }

    /// <summary>R7 to R12: records a document of <paramref name="partyId"/>, its texts trimmed and its country upper
    /// case. A refusal throws a <see cref="DomainException"/>.</summary>
    public static IdentityDocument Record(
        int tenantId,
        int partyId,
        IdentityDocumentType type,
        string? description,
        string? issuingCountry,
        string? number,
        DateOnly? issueDate,
        DateOnly? expiryDate,
        DocumentCertification? certification,
        int recordedByUserId,
        DateTimeOffset recordedAt,
        Guid? publicId = null)
    {
        var today = DateOnly.FromDateTime(recordedAt.UtcDateTime);
        if (RefusalsOf(type, description, issuingCountry, number, issueDate, expiryDate, today) is [var refusal, ..])
        {
            throw new DomainException(refusal.Message);
        }

        var trimmedNumber = PersonParticulars.Normalise(number);
        return new IdentityDocument
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            Type = type,
            Description = PersonParticulars.Normalise(description),
            IssuingCountry = PersonParticulars.Normalise(issuingCountry)?.ToUpperInvariant(),
            Number = trimmedNumber,
            NumberNormalized = trimmedNumber is null ? null : NormaliseNumber(trimmedNumber),
            IssueDate = issueDate,
            ExpiryDate = expiryDate,
            CertifierName = certification?.CertifierName,
            CertifierCapacity = certification?.Capacity,
            CertifiedOn = certification?.CertifiedOn,
            RecordedByUserId = recordedByUserId,
            RecordedAt = recordedAt
        };
    }

    /// <summary>R10: the letters and digits of a number, upper case.</summary>
    public static string NormaliseNumber(string number) =>
        new string(number.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    /// <summary>R10: the last four letters or digits as <c>****4321</c>, <c>****</c> for fewer than five, <c>null</c>
    /// with no number. The mask of deposit-matching R11.</summary>
    public string? MaskedNumber() => AccountNumberMask.Mask(Number);

    /// <summary>R11: <c>true</c> when the expiry date is before <paramref name="today"/>, <c>null</c> without one.</summary>
    public bool? IsExpired(DateOnly today) => ExpiryDate is { } expires ? expires < today : null;

    /// <summary>The copies that are not removed, oldest first.</summary>
    public IReadOnlyList<IdentityDocumentFile> Copies =>
        _files.Where(file => !file.IsRemoved).OrderBy(file => file.UploadedAt).ThenBy(file => file.Id).ToList();

    /// <summary>R15, R17: adds a copy. The eleventh copy that is not removed throws a
    /// <see cref="DomainException"/>.</summary>
    public IdentityDocumentFile AddFile(
        Guid publicId,
        string contentType,
        int sizeBytes,
        byte[] sha256,
        string storageKey,
        int uploadedByUserId,
        DateTimeOffset uploadedAt)
    {
        EnsureNotRemoved();
        if (_files.Count(file => !file.IsRemoved) >= MaxFiles)
        {
            throw new DomainException(FilesMessage);
        }

        var file = IdentityDocumentFile.Create(
            TenantId, publicId, contentType, sizeBytes, sha256, storageKey, uploadedByUserId, uploadedAt);
        _files.Add(file);
        return file;
    }

    /// <summary>R14: clears every value, removes each copy, and marks the document removed.</summary>
    public void Remove(bool inEvidence, int removedByUserId, DateTimeOffset removedAt)
    {
        EnsureNotRemoved();
        EnsureNotInEvidence(inEvidence);
        foreach (var file in _files.Where(file => !file.IsRemoved))
        {
            file.Remove(removedByUserId, removedAt);
        }

        Description = null;
        Number = null;
        NumberNormalized = null;
        IssueDate = null;
        ExpiryDate = null;
        CertifierName = null;
        CertifierCapacity = null;
        CertifiedOn = null;
        RemovedByUserId = removedByUserId;
        RemovedAt = removedAt;
    }

    /// <summary>R19: marks one copy removed.</summary>
    public void RemoveFile(Guid filePublicId, bool inEvidence, int removedByUserId, DateTimeOffset removedAt)
    {
        EnsureNotRemoved();
        var file = _files.SingleOrDefault(file => file.PublicId == filePublicId && !file.IsRemoved)
                   ?? throw new DomainException("The document holds no such copy.");
        EnsureNotInEvidence(inEvidence);
        file.Remove(removedByUserId, removedAt);
    }

    private void EnsureNotRemoved()
    {
        if (IsRemoved)
        {
            throw new DomainException("The document is removed.");
        }
    }

    private static void EnsureNotInEvidence(bool inEvidence)
    {
        if (inEvidence)
        {
            throw new DomainException("A verification rests on the document.");
        }
    }
}

/// <summary>
/// Due-diligence-evidence R15 to R19: a copy of an identity document. The bytes are in the document store under
/// <see cref="StorageKey"/>; the row keeps no file name.
/// </summary>
public class IdentityDocumentFile : BaseAuditableEntity
{
    public const string Jpeg = "image/jpeg";

    public const string Png = "image/png";

    public const string Pdf = "application/pdf";

    /// <summary>R16: the content types a copy may have, in the order the evidence read lists them.</summary>
    public static IReadOnlyList<string> ContentTypes { get; } = [Jpeg, Png, Pdf];

    private IdentityDocumentFile()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int DocumentId { get; private set; }

    public string ContentType { get; private set; } = null!;

    public int SizeBytes { get; private set; }

    public byte[] Sha256 { get; private set; } = null!;

    public string StorageKey { get; private set; } = null!;

    public int UploadedByUserId { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public int? RemovedByUserId { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    public bool IsRemoved => RemovedAt is not null;

    /// <summary>R20: the extension of the file name of a download.</summary>
    public static string ExtensionOf(string contentType) => contentType switch
    {
        Jpeg => ".jpg",
        Png => ".png",
        Pdf => ".pdf",
        _ => throw new DomainException("A copy is a JPEG, a PNG or a PDF.")
    };

    internal static IdentityDocumentFile Create(
        int tenantId,
        Guid publicId,
        string contentType,
        int sizeBytes,
        byte[] sha256,
        string storageKey,
        int uploadedByUserId,
        DateTimeOffset uploadedAt)
    {
        if (!ContentTypes.Contains(contentType))
        {
            throw new DomainException("A copy is a JPEG, a PNG or a PDF.");
        }

        if (sizeBytes <= 0 || sha256.Length != 32)
        {
            throw new DomainException("A copy has bytes and their SHA-256.");
        }

        return new IdentityDocumentFile
        {
            TenantId = tenantId,
            PublicId = publicId,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            Sha256 = sha256,
            StorageKey = storageKey,
            UploadedByUserId = uploadedByUserId,
            UploadedAt = uploadedAt
        };
    }

    internal void Remove(int removedByUserId, DateTimeOffset removedAt)
    {
        RemovedByUserId = removedByUserId;
        RemovedAt = removedAt;
    }
}
