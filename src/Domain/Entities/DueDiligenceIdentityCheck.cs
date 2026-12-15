using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-identity-checks R9 to R22: one question to the Tenant's identity check provider about one person of a
/// due diligence record. A person asks for it with a stated consent; the worker sends it and stores the answer. It
/// keeps the name and the date of birth it checked, as a submission held them, and the id of a document, never its
/// number. Never changed after its answer and never deleted. No domain event (R45).
/// </summary>
public class DueDiligenceIdentityCheck : BaseAuditableEntity
{
    public const int ConnectionMaxLength = 50;
    public const int ReferenceMaxLength = 100;
    public const int NameMaxLength = 200;

    /// <summary>R13: the checks of a party that are not cancelled.</summary>
    public const int MaxPerParty = 20;

    /// <summary>R20: the results of an answer.</summary>
    public const int MaxResults = 10;

    public const string NoParticularsMessage = "The party has no name and date of birth to check.";

    public const string ReferenceMessage = "A reference of an identity check is 1 to 100 characters.";

    public const string ResultsMessage =
        "An answer has at most 10 results, each of a source named once, and no document result without a document.";

    public const string NotPendingMessage = "Only an identity check that waits for its answer is sent or answered.";

    private readonly List<IdentityCheckResult> _results = [];

    private DueDiligenceIdentityCheck()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int RecordId { get; private set; }

    public int PartyId { get; private set; }

    /// <summary>R10: the submission the particulars were read from.</summary>
    public int SubmissionId { get; private set; }

    public IdentityCheckStatus Status { get; private set; }

    public string? FirstName { get; private set; }

    public string? MiddleNames { get; private set; }

    public string FamilyName { get; private set; } = null!;

    public DateOnly DateOfBirth { get; private set; }

    /// <summary>R11: the document it names, or none. Never its number.</summary>
    public int? DocumentId { get; private set; }

    public DateOnly ConsentGivenOn { get; private set; }

    public string ConsentHow { get; private set; } = null!;

    public string Connection { get; private set; } = null!;

    /// <summary>R10: the country the connection's configuration gave on the day it was asked for.</summary>
    public string ProviderCountry { get; private set; } = null!;

    public int RequestedByUserId { get; private set; }

    public string RequestedByName { get; private set; } = null!;

    public DateTimeOffset RequestedAt { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    public IdentityCheckFailure? LastFailure { get; private set; }

    public DateTimeOffset? AnsweredAt { get; private set; }

    public string? Reference { get; private set; }

    public int? CancelledByUserId { get; private set; }

    public string? CancelledByName { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R20: the results of the answer, in its order.</summary>
    public IReadOnlyList<IdentityCheckResult> Results => _results;

    /// <summary>R10: the name and the date of birth checked.</summary>
    public ScreenedParticulars Particulars => new(FirstName, MiddleNames, FamilyName, DateOfBirth);

    public IdentityCheckConsent Consent => new(ConsentGivenOn, ConsentHow);

    /// <summary>R10 to R12: a check of <paramref name="particulars"/> of a submission, waiting for its answer. A party
    /// with no family name or no date of birth is not checked.</summary>
    public static DueDiligenceIdentityCheck Ask(
        int tenantId,
        int recordId,
        int partyId,
        int submissionId,
        PersonParticulars particulars,
        int? documentId,
        IdentityCheckConsent consent,
        string connection,
        string providerCountry,
        DueDiligenceActor by,
        DateTimeOffset at,
        Guid? publicId = null)
    {
        var checkedParticulars = ScreenedParticulars.Of(particulars) ?? throw new DomainException(NoParticularsMessage);
        if (!ValueObjects.BankConnectionName.IsValid(connection))
        {
            throw new DomainException("An identity check connection name is 1 to 50 characters: a lower-case letter, then lower-case letters, digits and hyphens.");
        }

        if (!Instruments.Countries.IsKnown(providerCountry))
        {
            throw new DomainException("The country of an identity check provider is a country code.");
        }

        return new DueDiligenceIdentityCheck
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            RecordId = recordId,
            PartyId = partyId,
            SubmissionId = submissionId,
            Status = IdentityCheckStatus.Pending,
            FirstName = checkedParticulars.FirstName,
            MiddleNames = checkedParticulars.MiddleNames,
            FamilyName = checkedParticulars.FamilyName,
            DateOfBirth = checkedParticulars.DateOfBirth,
            DocumentId = documentId,
            ConsentGivenOn = consent.GivenOn,
            ConsentHow = consent.How,
            Connection = connection,
            ProviderCountry = providerCountry,
            RequestedByUserId = by.UserId,
            RequestedByName = by.Name,
            RequestedAt = at
        };
    }

    /// <summary>The message of R14 for a check in <paramref name="status"/>.</summary>
    public static string NotCancellableMessage(IdentityCheckStatus status) =>
        $"The identity check is {status} and cannot be cancelled.";

    /// <summary>R18: an attempt to send it, before the call.</summary>
    public void RecordAttempt(DateTimeOffset at)
    {
        EnsurePending();
        Attempts++;
        LastAttemptAt = at;
    }

    /// <summary>R19: the send failed; it waits for the next run.</summary>
    public void Fail(IdentityCheckFailure failure)
    {
        EnsurePending();
        LastFailure = failure;
    }

    /// <summary>R20, R21: the answer of the provider, with its results in their order. An answer that cannot be
    /// stored changes nothing.</summary>
    public void Answer(string reference, IReadOnlyList<IdentityCheckFinding> results, DateTimeOffset at)
    {
        EnsurePending();
        if (string.IsNullOrEmpty(reference) || reference.Length > ReferenceMaxLength)
        {
            throw new DomainException(ReferenceMessage);
        }

        if (!IsStorable(results, DocumentId is not null))
        {
            throw new DomainException(ResultsMessage);
        }

        Status = IdentityCheckStatus.Answered;
        AnsweredAt = at;
        Reference = reference;
        for (var position = 0; position < results.Count; position++)
        {
            _results.Add(IdentityCheckResult.Create(TenantId, position, results[position]));
        }
    }

    /// <summary>R20: at most 10 results, each of a source of 1 to 200 characters named once, with known outcomes and a
    /// detail of at most 500 characters; every document outcome <c>NotChecked</c> when no document was sent.</summary>
    public static bool IsStorable(IReadOnlyList<IdentityCheckFinding> results, bool withDocument) =>
        results.Count <= MaxResults
        && results.All(result => result.Source is { Length: >= 1 and <= NameMaxLength }
                                 && Enum.IsDefined(result.Name)
                                 && Enum.IsDefined(result.DateOfBirth)
                                 && Enum.IsDefined(result.Document)
                                 && result.Detail is null or { Length: >= 1 and <= IdentityCheckResult.DetailMaxLength }
                                 && (withDocument || result.Document == IdentityCheckOutcome.NotChecked))
        && results.Select(result => result.Source).Distinct(StringComparer.Ordinal).Count() == results.Count;

    /// <summary>R14: cancels a check that waits, with who and when.</summary>
    public void Cancel(DueDiligenceActor by, DateTimeOffset at)
    {
        if (Status != IdentityCheckStatus.Pending)
        {
            throw new DomainException(NotCancellableMessage(Status));
        }

        Status = IdentityCheckStatus.Cancelled;
        CancelledByUserId = by.UserId;
        CancelledByName = by.Name;
        CancelledAt = at;
    }

    /// <summary>R15: the three name fields and the date of birth it kept equal <paramref name="now"/>'s, character for
    /// character, a missing field equal to a missing one.</summary>
    public bool IsOf(PersonParticulars now) => Particulars == ScreenedParticulars.Of(now);

    /// <summary>R13: waits for its answer, of the particulars of <paramref name="now"/> and of
    /// <paramref name="documentId"/>, or of no document like it.</summary>
    public bool WaitsFor(PersonParticulars now, int? documentId) =>
        Status == IdentityCheckStatus.Pending && IsOf(now) && DocumentId == documentId;

    private void EnsurePending()
    {
        if (Status != IdentityCheckStatus.Pending)
        {
            throw new DomainException(NotPendingMessage);
        }
    }
}

/// <summary>Due-diligence-identity-checks R20, R21: one result of an answer, written once.</summary>
public class IdentityCheckResult
{
    public const int DetailMaxLength = 500;

    private IdentityCheckResult()
    {
    }

    public int IdentityCheckId { get; private set; }

    public int Position { get; private set; }

    public int TenantId { get; private set; }

    public string Source { get; private set; } = null!;

    public IdentityCheckOutcome Name { get; private set; }

    public IdentityCheckOutcome DateOfBirth { get; private set; }

    public IdentityCheckOutcome Document { get; private set; }

    public string? Detail { get; private set; }

    public IdentityCheckFinding Finding => new(Source, Name, DateOfBirth, Document, Detail);

    internal static IdentityCheckResult Create(int tenantId, int position, IdentityCheckFinding finding) => new()
    {
        TenantId = tenantId,
        Position = position,
        Source = finding.Source,
        Name = finding.Name,
        DateOfBirth = finding.DateOfBirth,
        Document = finding.Document,
        Detail = finding.Detail
    };
}
