using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Disclosure;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-records R6, R7: the record of one piece of advice that a person of the firm gave, or is preparing to give, to one
/// Customer. The platform recommends nothing: a person chose every portfolio, every action and every word (R5). A give
/// raises <see cref="AdviceRecordGiven"/>, and no other write raises an event (R47).
/// </summary>
public class AdviceRecord : BaseAuditableEntity
{
    public const string GivenOnMessage =
        "GivenOn is required and must be a date from the day the nature and scope was explained to the day after the current UTC day.";

    public const string ChannelMessage =
        "Channel is required and must be InPerson, Phone, VideoCall, Email, Post or Other.";

    public const int WithdrawalNoteMaxLength = 1000;

    public const string WithdrawalNoteMessage = "Note is required and must be at most 1000 characters.";

    private readonly List<AdviceRecommendation> _recommendations = [];
    private readonly List<AdviceProjection> _projections = [];
    private readonly List<AdviceDecision> _decisions = [];

    private AdviceRecord()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public AdviceRecordStatus Status { get; private set; }

    public string Title { get; private set; } = null!;

    public string? ScopeText { get; private set; }

    public string? ScopeLimits { get; private set; }

    /// <summary>R10: the day the person explained the nature and scope to the Customer.</summary>
    public DateOnly? ScopeExplainedOn { get; private set; }

    /// <summary>R16: the earlier record this one takes the place of.</summary>
    public int? ReplacesAdviceRecordId { get; private set; }

    public string? ChangeFromEarlier { get; private set; }

    public string? OtherAdvice { get; private set; }

    /// <summary>R15: the firm's note on its conflicts of interest, which the Customer does not read.</summary>
    public string? Conflicts { get; private set; }

    /// <summary>R15: the firm's note on what more it did for this Customer, which the Customer does not read.</summary>
    public string? ExtraCare { get; private set; }

    /// <summary>R25: the day the advice was given, as the person typed it. It and what follows, to <see cref="NetWorthJson"/>,
    /// are what a give keeps (R27): null before it and never changed after it (R31).</summary>
    public DateOnly? GivenOn { get; private set; }

    public AdviceChannel? GivenChannel { get; private set; }

    public DateTimeOffset? GivenAt { get; private set; }

    public int? GivenByUserId { get; private set; }

    public string? GivenByName { get; private set; }

    /// <summary>R27: the Adviser the give names, else the Adviser of the Customer at the give.</summary>
    public int? AdviserUserId { get; private set; }

    public string? AdviserName { get; private set; }

    /// <summary>R28: the version of the fact find it rests on, or null when the Customer had none.</summary>
    public int? FactFindVersionId { get; private set; }

    /// <summary>R29: the assessment it rests on, or null when the Customer had no current one.</summary>
    public int? AssessmentId { get; private set; }

    public string? ProfileName { get; private set; }

    public string? ProfileDescription { get; private set; }

    public string? NetWorthJson { get; private set; }

    /// <summary>Advice-disclosure R34: the state of the first stage of the Customer's disclosure on the day of the advice. Null
    /// while the record is in preparation, and on a record that was given before the platform kept it.</summary>
    public StageState? DisclosureState { get; private set; }

    /// <summary>R35: who said that the record was given by mistake, with the name as it was then; it and the next three are null
    /// until then.</summary>
    public int? WithdrawnByUserId { get; private set; }

    public string? WithdrawnByName { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public string? WithdrawalNote { get; private set; }

    /// <summary>R37: who last wrote the record while it was in preparation.</summary>
    public int UpdatedByUserId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R19: the refusal of <paramref name="action"/> on a record that is not <paramref name="needed"/>, or
    /// null.</summary>
    public AdviceRefusal? StatusRefusal(AdviceRecordStatus needed, string action) => Status == needed
        ? null
        : new AdviceRefusal(nameof(Status), $"The advice record is {Word(Status)} and cannot be {action}.");

    /// <summary>The status in a message.</summary>
    private static string Word(AdviceRecordStatus status) =>
        status == AdviceRecordStatus.InPreparation ? "in preparation" : status.ToString().ToLowerInvariant();

    /// <summary>The stored rows, in no order; a read takes <see cref="RecommendationsInOrder"/>.</summary>
    public IReadOnlyList<AdviceRecommendation> Recommendations => _recommendations;

    /// <summary>The stored rows, in no order; a read takes <see cref="ProjectionsInOrder"/>.</summary>
    public IReadOnlyList<AdviceProjection> Projections => _projections;

    /// <summary>The stored lines, in no order; a read takes <see cref="DecisionsLatestFirst"/>.</summary>
    public IReadOnlyList<AdviceDecision> Decisions => _decisions;

    /// <summary>R33: the decisions with the one recorded last first, which is the decision of the record.</summary>
    public IReadOnlyList<AdviceDecision> DecisionsLatestFirst() =>
        _decisions.OrderByDescending(line => line.RecordedAt).ThenByDescending(line => line.Id).ToList();

    /// <summary>R11: the recommendations in the order they were sent.</summary>
    public IReadOnlyList<AdviceRecommendation> RecommendationsInOrder() => _recommendations.OrderBy(row => row.Position).ToList();

    /// <summary>Goal-projections R27: the projections in the order they were sent.</summary>
    public IReadOnlyList<AdviceProjection> ProjectionsInOrder() => _projections.OrderBy(row => row.Position).ToList();

    /// <summary>R21: what the record itself still needs, in the order of <see cref="AdviceGap"/>. What a recommendation needs is
    /// <see cref="AdviceRecommendation.Needs"/>.</summary>
    public IReadOnlyList<AdviceNeed> Needs(AdviceBasis basis)
    {
        var needs = new List<AdviceNeed>();
        AddIf(ScopeText is null, AdviceGap.Scope, "Scope", AdviceNeed.ScopeMessage);
        AddIf(ScopeExplainedOn is null, AdviceGap.ScopeExplainedOn, "Scope", AdviceNeed.ScopeExplainedOnMessage);
        AddIf(_recommendations.Count == 0 && OtherAdvice is null, AdviceGap.Content, "Content", AdviceNeed.ContentMessage);
        AddIf(
            ReplacesAdviceRecordId is not null && ChangeFromEarlier is null,
            AdviceGap.ChangeFromEarlier,
            nameof(ChangeFromEarlier),
            AdviceNeed.ChangeFromEarlierMessage);
        AddIf(
            ReplacesAdviceRecordId is not null && !basis.ReplacedStands, AdviceGap.Replaces, "Replaces", AdviceNeed.ReplacesMessage);
        AddIf(
            basis.AdviceNeedsDisclosure && basis.Disclosure == StageState.Incomplete,
            AdviceGap.Disclosure,
            "Disclosure",
            AdviceNeed.DisclosureMessage);
        return needs;

        void AddIf(bool missing, AdviceGap gap, string field, string message)
        {
            if (missing)
            {
                needs.Add(new AdviceNeed(gap, new AdviceRefusal(field, message)));
            }
        }
    }

    /// <summary>R19, R21, R25, R26 and goal-projections R30: why the record cannot be given on <paramref name="givenOn"/>, each
    /// reason once; empty when it can. <see cref="AdviceGap.Disclosure"/> is not one of them: the disclosure is that of <paramref name="givenOn"/> and not of
    /// the moment, and <see cref="DisclosureGate"/> says what fails (advice-disclosure R32).</summary>
    public IReadOnlyList<AdviceRefusal> GiveRefusals(AdviceBasis basis, DateOnly givenOn)
    {
        if (StatusRefusal(AdviceRecordStatus.InPreparation, "given") is { } status)
        {
            return [status];
        }

        var refusals = Needs(basis)
            .Where(need => need.Gap != AdviceGap.Disclosure)
            .Concat(RecommendationsInOrder().SelectMany(row => row.Needs(basis)))
            .Select(need => need.Refusal)
            .Concat(_projections
                .Where(row => basis.Projections[row.GoalId].Outcome.Missing.Count > 0)
                .Select(_ => new AdviceRefusal(nameof(Projections), AdviceNeed.ProjectionMessage)));
        return (givenOn < ScopeExplainedOn ? refusals.Prepend(new AdviceRefusal(nameof(GivenOn), GivenOnMessage)) : refusals)
            .Distinct()
            .ToList();
    }

    /// <summary>R25 to R27: gives the record: it keeps what it rests on as <paramref name="basis"/> holds it. What
    /// <see cref="GiveRefusals"/> refuses throws a <see cref="DomainException"/> and changes nothing.</summary>
    public void Give(
        AdviceBasis basis, DateOnly givenOn, AdviceChannel channel, AdvicePerson by, AdvicePerson adviser, DateTimeOffset givenAt)
    {
        if (GiveRefusals(basis, givenOn).FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        Status = AdviceRecordStatus.Given;
        GivenOn = givenOn;
        GivenChannel = channel;
        GivenAt = givenAt;
        GivenByUserId = by.Id;
        GivenByName = by.Name;
        AdviserUserId = adviser.Id;
        AdviserName = adviser.Name;
        FactFindVersionId = basis.FactFindVersionId;
        AssessmentId = basis.Profile?.AssessmentId;
        ProfileName = basis.Profile?.Name;
        ProfileDescription = basis.Profile?.Description;
        NetWorthJson = basis.NetWorthJson;
        DisclosureState = basis.DisclosureOnTheDay;
        foreach (var recommendation in _recommendations)
        {
            recommendation.Keep(basis);
        }

        foreach (var projection in _projections)
        {
            projection.Keep(basis.Projections[projection.GoalId]);
        }

        AddDomainEvent(new AdviceRecordGiven(TenantId, PublicId, givenAt));
    }

    /// <summary>R19, R32: why no decision of <paramref name="decidedOn"/> can be recorded, or null.</summary>
    public AdviceRefusal? DecisionRefusal(DateOnly decidedOn) =>
        StatusRefusal(AdviceRecordStatus.Given, "decided on")
        ?? (decidedOn < GivenOn ? new AdviceRefusal(nameof(AdviceDecision.DecidedOn), AdviceDecision.DecidedOnMessage) : null);

    /// <summary>R32, R33: adds what the Customer decided. A refusal throws a <see cref="DomainException"/>.</summary>
    public void Decide(
        AdviceOutcome outcome,
        DateOnly decidedOn,
        AdviceChannel channel,
        string? understanding,
        string? note,
        AdvicePerson by,
        DateTimeOffset recordedAt)
    {
        if ((DecisionRefusal(decidedOn) ?? AdviceDecision.TextRefusals(outcome, understanding, note).FirstOrDefault()) is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        _decisions.Add(AdviceDecision.Create(TenantId, outcome, decidedOn, channel, understanding, note, by, recordedAt));
    }

    /// <summary>R35: marks a given record as given by mistake. It keeps everything it holds. A refusal throws a
    /// <see cref="DomainException"/>.</summary>
    public void Withdraw(AdvicePerson by, DateTimeOffset at, string? note)
    {
        if (StatusRefusal(AdviceRecordStatus.Given, "withdrawn") is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        if (AdviceRecordContent.Normalise(note) is not { Length: <= WithdrawalNoteMaxLength } trimmed)
        {
            throw new DomainException(WithdrawalNoteMessage);
        }

        Status = AdviceRecordStatus.Withdrawn;
        WithdrawnByUserId = by.Id;
        WithdrawnByName = by.Name;
        WithdrawnAt = at;
        WithdrawalNote = trimmed;
    }

    /// <summary>R17: a record in preparation with what <paramref name="content"/> says.</summary>
    public static AdviceRecord Open(
        int tenantId,
        int customerId,
        AdviceRecordContent content,
        AdviceReferences references,
        int updatedByUserId,
        DateTimeOffset updatedAt)
    {
        var record = new AdviceRecord { PublicId = Guid.NewGuid(), TenantId = tenantId, CustomerId = customerId };
        record.Write(content, references, updatedByUserId, updatedAt);
        return record;
    }

    /// <summary>R17: the same for a record that is not stored yet, which has no recommendation to name.</summary>
    public static AdviceRefusal? NewRecordIdRefusal(AdviceRecordContent content) =>
        content.Recommendations.Any(entry => entry.Id is not null)
            ? new AdviceRefusal(nameof(Recommendations), AdviceRecordContent.RecommendationIdMessage)
            : null;

    /// <summary>R18: the refusal of the ids of the recommendations of <paramref name="content"/>, or null: each is a
    /// recommendation of this record.</summary>
    public AdviceRefusal? RecommendationIdRefusal(AdviceRecordContent content) =>
        content.Recommendations.Any(entry => entry.Id is { } id && _recommendations.All(row => row.PublicId != id))
            ? new AdviceRefusal(nameof(Recommendations), AdviceRecordContent.RecommendationIdMessage)
            : null;

    /// <summary>R18: replaces the whole content; what <paramref name="content"/> does not carry is cleared. A recommendation
    /// sent with its id keeps it. A refusal throws a <see cref="DomainException"/>.</summary>
    public void Write(AdviceRecordContent content, AdviceReferences references, int updatedByUserId, DateTimeOffset updatedAt)
    {
        if ((StatusRefusal(AdviceRecordStatus.InPreparation, "saved")
             ?? content.Refusals().FirstOrDefault()
             ?? RecommendationIdRefusal(content)) is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        Title = AdviceRecordContent.Normalise(content.Title)!;
        ScopeText = AdviceRecordContent.Normalise(content.Scope?.Text);
        ScopeLimits = AdviceRecordContent.Normalise(content.Scope?.Limits);
        ScopeExplainedOn = content.Scope?.ExplainedOn;
        ReplacesAdviceRecordId = content.Replaces is null ? null : references.ReplacesId;
        ChangeFromEarlier = AdviceRecordContent.Normalise(content.ChangeFromEarlier);
        OtherAdvice = AdviceRecordContent.Normalise(content.OtherAdvice);
        Conflicts = AdviceRecordContent.Normalise(content.Conduct?.Conflicts);
        ExtraCare = AdviceRecordContent.Normalise(content.Conduct?.ExtraCare);
        UpdatedByUserId = updatedByUserId;
        UpdatedAt = updatedAt;

        // New rows each time: a place, an account and the goal of a projection are unique in a record, and rows changed one at a
        // time could pass through a state where two of them hold the same.
        var rows = content.Recommendations
            .Select((entry, position) => AdviceRecommendation.Create(TenantId, position, entry, references))
            .ToList();
        var projections = content.Projections
            .Select((inputs, position) => AdviceProjection.Create(this, position, inputs, references.Projections!))
            .ToList();
        _recommendations.Clear();
        _recommendations.AddRange(rows);
        _projections.Clear();
        _projections.AddRange(projections);
    }
}
