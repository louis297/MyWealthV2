using MyWealthV2.Domain.AdviceRecords;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-records R6, R7: the record of one piece of advice that a person of the firm gave, or is preparing to give, to one
/// Customer. The platform recommends nothing: a person chose every portfolio, every action and every word (R5). No domain event
/// (R47).
/// </summary>
public class AdviceRecord : BaseAuditableEntity
{
    private readonly List<AdviceRecommendation> _recommendations = [];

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

    /// <summary>R11: the recommendations in the order they were sent.</summary>
    public IReadOnlyList<AdviceRecommendation> RecommendationsInOrder() => _recommendations.OrderBy(row => row.Position).ToList();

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
        return needs;

        void AddIf(bool missing, AdviceGap gap, string field, string message)
        {
            if (missing)
            {
                needs.Add(new AdviceNeed(gap, new AdviceRefusal(field, message)));
            }
        }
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
        if ((content.Refusals().FirstOrDefault() ?? RecommendationIdRefusal(content)) is { } refusal)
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

        // New rows each time: a place and an account are unique in a record, and rows changed one at a time could pass
        // through a state where two of them hold the same.
        var rows = content.Recommendations
            .Select((entry, position) => AdviceRecommendation.Create(TenantId, position, entry, references))
            .ToList();
        _recommendations.Clear();
        _recommendations.AddRange(rows);
    }
}
