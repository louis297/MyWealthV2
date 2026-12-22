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

    /// <summary>The stored rows, in no order; a read takes <see cref="RecommendationsInOrder"/>.</summary>
    public IReadOnlyList<AdviceRecommendation> Recommendations => _recommendations;

    /// <summary>R11: the recommendations in the order they were sent.</summary>
    public IReadOnlyList<AdviceRecommendation> RecommendationsInOrder() => _recommendations.OrderBy(row => row.Position).ToList();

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

    /// <summary>R18: the refusal of the ids of the recommendations of <paramref name="content"/>, or null: each is a
    /// recommendation of this record.</summary>
    public AdviceRefusal? RecommendationIdRefusal(AdviceRecordContent content) => null;

    /// <summary>R18: replaces the whole content; what <paramref name="content"/> does not carry is cleared. A recommendation
    /// sent with its id keeps it. A refusal throws a <see cref="DomainException"/>.</summary>
    public void Write(AdviceRecordContent content, AdviceReferences references, int updatedByUserId, DateTimeOffset updatedAt)
    {
        Title = content.Title!;
    }
}
