using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-screening R24 to R31: a possible match between a party and an entry of a list, as an answer carried it
/// or as a person entered it in an own search. It belongs to the party: a hit of a provider is one per party,
/// connection and outside id; a hit of an own search is one per entry. Its content is that of its latest result. A
/// person decides it. Never deleted. No domain event (R56).
/// </summary>
public class ScreeningHit : BaseAuditableEntity
{
    public const int OutsideIdMaxLength = 100;

    public const string EntryChangedNote = "The list entry changed.";

    public const string ParticularsChangedNote = "The screened name or date of birth changed.";

    public const string FourEyesMessage =
        "A hit must be confirmed as not a match by someone other than the person who proposed it.";

    private readonly List<ScreeningResult> _results = [];

    private readonly List<ScreeningHitAction> _actions = [];

    private ScreeningHit()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int RecordId { get; private set; }

    public int PartyId { get; private set; }

    public ScreeningHitKind Kind { get; private set; }

    /// <summary>R24: the connection of a hit of a provider; null for a hit of an own search.</summary>
    public string? Connection { get; private set; }

    /// <summary>R20: the id of the entry of the provider's list; null for a hit of an own search.</summary>
    public string? OutsideId { get; private set; }

    public ScreeningHitStatus Status { get; private set; }

    public DateTimeOffset FirstSeenAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    /// <summary>The screening whose result the hit shows.</summary>
    public int LatestScreeningId { get; private set; }

    /// <summary>R36: the restriction a match on a sanctions list set, or null.</summary>
    public int? RestrictionId { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<ScreeningResult> Results => _results;

    /// <summary>R30: what was done to the hit, oldest first; never changed.</summary>
    public IReadOnlyList<ScreeningHitAction> Actions => _actions;

    /// <summary>R24: a hit of a provider or of an own search.</summary>
    public ScreeningKind Source => OutsideId is null ? ScreeningKind.OwnSearch : ScreeningKind.Provider;

    /// <summary>R24: the result of the latest screening.</summary>
    public ScreeningResult Latest =>
        _results.LastOrDefault(result => result.ScreeningId == LatestScreeningId) ?? _results[^1];

    /// <summary>R24: what the hit says, as its latest result gave it.</summary>
    public ScreeningEntry Content => Latest.Entry;

    /// <summary>R25: <c>NotAMatch</c> or <c>Match</c>.</summary>
    public bool IsDecided => Status is ScreeningHitStatus.NotAMatch or ScreeningHitStatus.Match;

    /// <summary>R26: a person says that the entry is the party. One person is enough.</summary>
    public void Match(DueDiligenceActor by, DateTimeOffset at, string? note)
    {
        Expect("matched", ScreeningHitStatus.Open, ScreeningHitStatus.NotAMatchProposed);
        Record(ScreeningHitActionKind.Matched, ScreeningHitStatus.Match, by, at, RequiredNote(note));
    }

    /// <summary>R36: the restriction a match on a sanctions list set.</summary>
    public void RecordRestriction(int restrictionId)
    {
        if (Kind != ScreeningHitKind.Sanctions || Status != ScreeningHitStatus.Match || RestrictionId is not null)
        {
            throw new DomainException("Only a hit on a sanctions list that is a match names the restriction it set, and once.");
        }

        RestrictionId = restrictionId;
    }

    /// <summary>R27: a person proposes that the entry is not the party, and writes why.</summary>
    public void Dismiss(DueDiligenceActor by, DateTimeOffset at, string? note)
    {
        Expect("dismissed", ScreeningHitStatus.Open);
        Record(ScreeningHitActionKind.Dismissed, ScreeningHitStatus.NotAMatchProposed, by, at, RequiredNote(note));
    }

    /// <summary>R28: a second person confirms that the entry is not the party. The person who proposed it does not
    /// (roadmap P7); the rule compares two person ids.</summary>
    public void Confirm(DueDiligenceActor by, DateTimeOffset at, string? note)
    {
        Expect("confirmed", ScreeningHitStatus.NotAMatchProposed);
        var proposed = _actions.Last(action => action.Action == ScreeningHitActionKind.Dismissed);
        if (proposed.ByUserId == by.UserId)
        {
            throw new DueDiligenceStatusException(FourEyesMessage);
        }

        var cleanNote = note is null
            ? null
            : DueDiligenceRecord.Text(note, ScreeningHitAction.NoteMaxLength)
              ?? throw new DomainException(DueDiligenceRecord.OptionalNoteMessage);
        Record(ScreeningHitActionKind.Confirmed, ScreeningHitStatus.NotAMatch, by, at, cleanNote);
    }

    /// <summary>R29: the hit is open again, and holds an approval again. One person is enough.</summary>
    public void Reopen(DueDiligenceActor by, DateTimeOffset at, string? note)
    {
        Expect("reopened", ScreeningHitStatus.NotAMatchProposed, ScreeningHitStatus.NotAMatch, ScreeningHitStatus.Match);
        Record(ScreeningHitActionKind.Reopened, ScreeningHitStatus.Open, by, at, RequiredNote(note));
    }

    /// <summary>R31: an answer of <paramref name="screening"/> returned the entry of the hit again.
    /// It gets the new result. It keeps its status when the content (everything but the score) and the screened name
    /// and date of birth are as they were with its result before (<paramref name="previous"/>); otherwise it becomes
    /// <c>Open</c> with a reopening that names no person. A hit that is <c>Open</c> already gets no action. A score that
    /// changed reopens nothing.</summary>
    public void SeenAgain(
        DueDiligenceScreening screening,
        ScreeningEntry entry,
        ScreenedParticulars previous,
        DateTimeOffset at)
    {
        if (screening.Kind != ScreeningKind.Provider || screening.Status != ScreeningStatus.Answered
            || screening.PartyId != PartyId || screening.Connection != Connection)
        {
            throw new DomainException("A hit is seen again by an answered screening of its party on its connection.");
        }

        if (!entry.IsValid)
        {
            throw new DomainException(ScreeningEntry.Message);
        }

        var note = !entry.SameContentAs(Content) ? EntryChangedNote
            : screening.Particulars != previous ? ParticularsChangedNote
            : null;
        _results.Add(ScreeningResult.Create(screening, OutsideId, entry));
        LatestScreeningId = screening.Id;
        LastSeenAt = at;

        // R36: a hit that set a restriction stays of the kind Sanctions.
        if (RestrictionId is null)
        {
            Kind = entry.Kind;
        }

        if (note is not null && Status != ScreeningHitStatus.Open)
        {
            Record(ScreeningHitActionKind.Reopened, ScreeningHitStatus.Open, null, at, note);
        }
    }

    /// <summary>
    /// R21, R24: a new hit of <paramref name="partyId"/>, <c>Open</c>, with the result <paramref name="screening"/>
    /// carried. <paramref name="connection"/> and <paramref name="outsideId"/> are both set for a provider and both
    /// null for an own search.
    /// </summary>
    public static ScreeningHit Open(
        DueDiligenceScreening screening,
        string? outsideId,
        ScreeningEntry entry,
        DateTimeOffset at,
        Guid? publicId = null)
    {
        if (screening.Status != ScreeningStatus.Answered)
        {
            throw new DomainException("A hit comes from a screening that is answered.");
        }

        if ((screening.Kind == ScreeningKind.Provider) != (outsideId is not null)
            || outsideId is { Length: 0 or > OutsideIdMaxLength })
        {
            throw new DomainException("A hit of a provider has an outside id of 1 to 100 characters; a hit of an own search has none.");
        }

        if (!entry.IsValid || (screening.Kind == ScreeningKind.OwnSearch && entry.Score is not null))
        {
            throw new DomainException(ScreeningEntry.Message);
        }

        var hit = new ScreeningHit
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = screening.TenantId,
            RecordId = screening.RecordId,
            PartyId = screening.PartyId,
            Kind = entry.Kind,
            Connection = screening.Connection,
            OutsideId = outsideId,
            Status = ScreeningHitStatus.Open,
            FirstSeenAt = at,
            LastSeenAt = at,
            LatestScreeningId = screening.Id
        };
        hit._results.Add(ScreeningResult.Create(screening, outsideId, entry));
        return hit;
    }

    private void Expect(string verb, params ScreeningHitStatus[] from)
    {
        if (!from.Contains(Status))
        {
            throw new DueDiligenceStatusException($"The hit is {Status} and cannot be {verb}.");
        }
    }

    private void Record(
        ScreeningHitActionKind action,
        ScreeningHitStatus status,
        DueDiligenceActor? by,
        DateTimeOffset at,
        string? note)
    {
        _actions.Add(ScreeningHitAction.Create(TenantId, action, by, at, note));
        Status = status;
    }

    private static string RequiredNote(string? note) =>
        DueDiligenceRecord.Text(note, ScreeningHitAction.NoteMaxLength) ?? throw new DomainException(DueDiligenceRecord.NoteMessage);
}

/// <summary>
/// Due-diligence-screening R21: what one screening carried for a hit, as the provider or the person gave it. Written
/// once.
/// </summary>
public class ScreeningResult
{
    private ScreeningResult()
    {
    }

    public int ScreeningId { get; private set; }

    public int HitId { get; private set; }

    public int TenantId { get; private set; }

    public string? OutsideId { get; private set; }

    public ScreeningHitKind Kind { get; private set; }

    public string Name { get; private set; } = null!;

    public DateOnly? DateOfBirth { get; private set; }

    public string? Country { get; private set; }

    public string ListName { get; private set; } = null!;

    public string? Detail { get; private set; }

    public int? Score { get; private set; }

    public ScreeningEntry Entry => new(Kind, Name, DateOfBirth, Country, ListName, Detail, Score);

    internal static ScreeningResult Create(DueDiligenceScreening screening, string? outsideId, ScreeningEntry entry) => new()
    {
        ScreeningId = screening.Id,
        TenantId = screening.TenantId,
        OutsideId = outsideId,
        Kind = entry.Kind,
        Name = entry.Name,
        DateOfBirth = entry.DateOfBirth,
        Country = entry.Country,
        ListName = entry.ListName,
        Detail = entry.Detail,
        Score = entry.Score
    };
}

/// <summary>
/// Due-diligence-screening R30, R31: one action on a hit: what was done, who did it with the name as it was then (or
/// nobody, for a reopening by an answer), when, and the note. Written once.
/// </summary>
public class ScreeningHitAction
{
    public const int NoteMaxLength = 1000;

    private ScreeningHitAction()
    {
    }

    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public int HitId { get; private set; }

    public ScreeningHitActionKind Action { get; private set; }

    public int? ByUserId { get; private set; }

    public string? ByName { get; private set; }

    public DateTimeOffset At { get; private set; }

    public string? Note { get; private set; }

    internal static ScreeningHitAction Create(
        int tenantId,
        ScreeningHitActionKind action,
        DueDiligenceActor? by,
        DateTimeOffset at,
        string? note) => new()
    {
        TenantId = tenantId,
        Action = action,
        ByUserId = by?.UserId,
        ByName = by?.Name,
        At = at,
        Note = note
    };
}
