using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-screening R9 to R21: one check of one party of a due diligence record against lists of politically
/// exposed persons and of sanctions. A provider screening is asked for, sent by the worker and answered; an own search
/// is the statement of a person of the firm, answered from the start. It keeps the name and the date of birth it
/// screened, as a submission held them. Never changed after its answer and never deleted. No domain event (R56).
/// </summary>
public class DueDiligenceScreening : BaseAuditableEntity
{
    public const int ConnectionMaxLength = 50;
    public const int ReferenceMaxLength = 100;
    public const int SearchedMaxLength = 1000;
    public const int NameMaxLength = 200;

    public const string NoParticularsMessage = "The party has no name and date of birth to screen.";

    public const string SearchedMessage = "Searched is required and must be at most 1,000 characters.";

    public const string SearchedOnMessage =
        "SearchedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    public const string ReferenceMessage = "A reference of a screening is 1 to 100 characters.";

    public const string AnsweredMessage = "The screening is answered already.";

    public const string NotSentMessage = "Only a provider screening that waits for its answer is sent.";

    private DueDiligenceScreening()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int RecordId { get; private set; }

    public int PartyId { get; private set; }

    public ScreeningKind Kind { get; private set; }

    public ScreeningStatus Status { get; private set; }

    public string? FirstName { get; private set; }

    public string? MiddleNames { get; private set; }

    public string FamilyName { get; private set; } = null!;

    public DateOnly DateOfBirth { get; private set; }

    /// <summary>R10: the submission the particulars were read from.</summary>
    public int SubmissionId { get; private set; }

    public ScreeningTrigger? Trigger { get; private set; }

    public string? Connection { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>R10, R15: who asked (a request) or who searched (an own search), with the name as it was then.</summary>
    public int? RequestedByUserId { get; private set; }

    public string? RequestedByName { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    public ScreeningFailure? LastFailure { get; private set; }

    public DateTimeOffset? AnsweredAt { get; private set; }

    public string? Reference { get; private set; }

    /// <summary>R20: the provider had more hits than it returned.</summary>
    public bool MoreHits { get; private set; }

    /// <summary>R15: what an own search searched, in words.</summary>
    public string? Searched { get; private set; }

    public DateOnly? SearchedOn { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R10: the name and the date of birth screened.</summary>
    public ScreenedParticulars Particulars => new(FirstName, MiddleNames, FamilyName, DateOfBirth);

    /// <summary>
    /// R10 to R13: a provider screening of <paramref name="particulars"/> of a submission, waiting for its answer.
    /// <paramref name="by"/> is who asked, for the trigger <c>Request</c> only. A party with no family name or no date
    /// of birth is not screened.
    /// </summary>
    public static DueDiligenceScreening Request(
        int tenantId,
        int recordId,
        int partyId,
        int submissionId,
        PersonParticulars particulars,
        ScreeningTrigger trigger,
        string connection,
        DueDiligenceActor? by,
        DateTimeOffset at,
        Guid? publicId = null)
    {
        var screened = ScreenedParticulars.Of(particulars) ?? throw new DomainException(NoParticularsMessage);
        if (!Enum.IsDefined(trigger) || (trigger == ScreeningTrigger.Request) != (by is not null))
        {
            throw new DomainException("A request names who asked, and a screening of a submission or a repeat names nobody.");
        }

        if (!ValueObjects.BankConnectionName.IsValid(connection))
        {
            throw new DomainException("A screening connection name is 1 to 50 characters: a lower-case letter, then lower-case letters, digits and hyphens.");
        }

        return new DueDiligenceScreening
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            RecordId = recordId,
            PartyId = partyId,
            SubmissionId = submissionId,
            Kind = ScreeningKind.Provider,
            Status = ScreeningStatus.Pending,
            FirstName = screened.FirstName,
            MiddleNames = screened.MiddleNames,
            FamilyName = screened.FamilyName,
            DateOfBirth = screened.DateOfBirth,
            Trigger = trigger,
            Connection = connection,
            RequestedAt = at,
            RequestedByUserId = by?.UserId,
            RequestedByName = by?.Name
        };
    }

    /// <summary>
    /// R15: the statement of <paramref name="by"/> that they searched for the party themselves, answered at once.
    /// <paramref name="searched"/> is trimmed; <paramref name="searchedOn"/> is a day from 1900-01-01 to the day after the
    /// day of <paramref name="at"/>.
    /// </summary>
    public static DueDiligenceScreening OwnSearch(
        int tenantId,
        int recordId,
        int partyId,
        int submissionId,
        PersonParticulars particulars,
        string? searched,
        DateOnly searchedOn,
        DueDiligenceActor by,
        DateTimeOffset at,
        Guid? publicId = null)
    {
        var screened = ScreenedParticulars.Of(particulars) ?? throw new DomainException(NoParticularsMessage);
        var text = DueDiligenceRecord.Text(searched, SearchedMaxLength) ?? throw new DomainException(SearchedMessage);
        if (!EvidenceDays.IsTypedDay(searchedOn, DateOnly.FromDateTime(at.UtcDateTime)))
        {
            throw new DomainException(SearchedOnMessage);
        }

        return new DueDiligenceScreening
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            RecordId = recordId,
            PartyId = partyId,
            SubmissionId = submissionId,
            Kind = ScreeningKind.OwnSearch,
            Status = ScreeningStatus.Answered,
            FirstName = screened.FirstName,
            MiddleNames = screened.MiddleNames,
            FamilyName = screened.FamilyName,
            DateOfBirth = screened.DateOfBirth,
            RequestedAt = at,
            RequestedByUserId = by.UserId,
            RequestedByName = by.Name,
            AnsweredAt = at,
            Searched = text,
            SearchedOn = searchedOn
        };
    }

    /// <summary>R18: an attempt to send it, before the call.</summary>
    public void RecordAttempt(DateTimeOffset at)
    {
        EnsureWaiting();
        Attempts++;
        LastAttemptAt = at;
    }

    /// <summary>R19: the send failed; it waits for the next run.</summary>
    public void Fail(ScreeningFailure failure)
    {
        EnsureWaiting();
        LastFailure = failure;
    }

    /// <summary>R21: the answer of the provider. A screening is answered once.</summary>
    public void Answer(string reference, bool moreHits, DateTimeOffset at)
    {
        if (Status == ScreeningStatus.Answered)
        {
            throw new DomainException(AnsweredMessage);
        }

        if (string.IsNullOrEmpty(reference) || reference.Length > ReferenceMaxLength)
        {
            throw new DomainException(ReferenceMessage);
        }

        Status = ScreeningStatus.Answered;
        AnsweredAt = at;
        Reference = reference;
        MoreHits = moreHits;
    }

    /// <summary>R16: answered, of the same name and date of birth as <paramref name="current"/>.</summary>
    public bool Covers(PersonParticulars current) =>
        Status == ScreeningStatus.Answered && Particulars == ScreenedParticulars.Of(current);

    /// <summary>R11, R12: waiting for its answer, of the same name and date of birth as <paramref name="current"/>.</summary>
    public bool WaitsFor(PersonParticulars current) =>
        Status == ScreeningStatus.Pending && Particulars == ScreenedParticulars.Of(current);

    private void EnsureWaiting()
    {
        if (Kind != ScreeningKind.Provider || Status != ScreeningStatus.Pending)
        {
            throw new DomainException(NotSentMessage);
        }
    }
}
