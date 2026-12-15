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

    /// <summary>R10 to R12: a check of <paramref name="particulars"/> of a submission, waiting for its answer.</summary>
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
        Guid? publicId = null) =>
        throw new NotImplementedException();

    /// <summary>R18: an attempt to send it, before the call.</summary>
    public void RecordAttempt(DateTimeOffset at) => throw new NotImplementedException();

    /// <summary>R19: the send failed; it waits for the next run.</summary>
    public void Fail(IdentityCheckFailure failure) => throw new NotImplementedException();

    /// <summary>R20, R21: the answer of the provider, with its results in their order.</summary>
    public void Answer(string reference, IReadOnlyList<IdentityCheckFinding> results, DateTimeOffset at) =>
        throw new NotImplementedException();

    /// <summary>R14: cancels a check that waits, with who and when.</summary>
    public void Cancel(DueDiligenceActor by, DateTimeOffset at) => throw new NotImplementedException();

    /// <summary>R15: the name fields and the date of birth it kept equal <paramref name="now"/>'s.</summary>
    public bool IsOf(PersonParticulars now) => throw new NotImplementedException();

    /// <summary>R13: waits for its answer, of the particulars of <paramref name="now"/> and of
    /// <paramref name="documentId"/>, or of no document like it.</summary>
    public bool WaitsFor(PersonParticulars now, int? documentId) => throw new NotImplementedException();
}

/// <summary>Due-diligence-identity-checks R20, R21: one result of an answer, written once.</summary>
public class IdentityCheckResult
{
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
