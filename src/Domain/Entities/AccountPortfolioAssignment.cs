using MyWealthV2.Domain.AdviceRecords;

namespace MyWealthV2.Domain.Entities;

public class AccountPortfolioAssignment : BaseAuditableEntity
{
    private readonly List<AssignmentAdviceLink> _adviceLines = [];

    private AccountPortfolioAssignment()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int AccountId { get; private set; }

    public int PortfolioId { get; private set; }

    public AssignmentStatus Status { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public string AssignedBy { get; private set; } = string.Empty;

    /// <summary>Advice-assignments R16: when the assignment ended. Null while it is Active, and for one that was removed before
    /// that was kept (R17), as the next two.</summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    /// <summary>The caller who ended it, as <see cref="AssignedBy"/>.</summary>
    public string? RemovedBy { get; private set; }

    public AssignmentRemovalKind? RemovalKind { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>The stored lines, in no order; a read takes <see cref="AdviceLinesLatestFirst"/>.</summary>
    public IReadOnlyList<AssignmentAdviceLink> AdviceLines => _adviceLines;

    /// <summary>Advice-assignments R4: the lines with the one added last first, which is the advice link of the
    /// assignment.</summary>
    public IReadOnlyList<AssignmentAdviceLink> AdviceLinesLatestFirst() =>
        _adviceLines.OrderByDescending(line => line.LinkedAt).ThenByDescending(line => line.Id).ToList();

    /// <summary>Advice-assignments R10: the status of the advice link. <paramref name="recommendation"/> is the recommendation its
    /// last line names as it is at the read, or null when the line names none.</summary>
    public AdviceLinkStatus AdviceStatus(RecommendationState? recommendation) => recommendation switch
    {
        null => AdviceLinkStatus.NoAdvice,
        { InForce: false } => AdviceLinkStatus.NotInForce,
        _ => recommendation.Names(PortfolioId) ? AdviceLinkStatus.Follows : AdviceLinkStatus.Differs
    };

    public static AccountPortfolioAssignment Assign(
        AccountPortfolioAssignment? current,
        int tenantId,
        int accountId,
        int portfolioId,
        string assignedBy,
        DateTimeOffset assignedAt,
        Guid? publicId = null,
        AdviceLinkEntry? advice = null)
    {
        if (string.IsNullOrWhiteSpace(assignedBy))
        {
            throw new DomainException("AssignedBy is required.");
        }

        if (current is not null && current.AccountId != accountId)
        {
            throw new DomainException("Assignment is for a different account.");
        }

        if (current is { Status: AssignmentStatus.Active } && current.PortfolioId == portfolioId)
        {
            throw new DomainException("Account already has this portfolio assigned.");
        }

        if (current is { Status: AssignmentStatus.Active })
        {
            current.Remove(AssignmentRemovalKind.Replaced, assignedBy, assignedAt);
        }

        var assignment = new AccountPortfolioAssignment
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            AccountId = accountId,
            PortfolioId = portfolioId,
            Status = AssignmentStatus.Active,
            AssignedAt = assignedAt,
            AssignedBy = assignedBy.Trim()
        };
        if (advice is not null)
        {
            assignment.LinkAdvice(advice, assignedAt);
        }

        assignment.AddDomainEvent(new PortfolioAssigned(assignment));
        return assignment;
    }

    /// <summary>Advice-assignments R9: adds a line to an Active assignment. It raises no event (R25).</summary>
    public void LinkAdvice(AdviceLinkEntry entry, DateTimeOffset at)
    {
        if (Status != AssignmentStatus.Active)
        {
            throw new DomainException("Only an active assignment takes an advice link.");
        }

        _adviceLines.Add(AssignmentAdviceLink.Create(TenantId, entry, at));
    }

    /// <summary>Advice-assignments R16: ends the assignment and keeps how, by whom and when. A second removal changes
    /// nothing.</summary>
    public void Remove(AssignmentRemovalKind kind, string removedBy, DateTimeOffset removedAt)
    {
        if (Status == AssignmentStatus.Removed)
        {
            return;
        }

        Status = AssignmentStatus.Removed;
        RemovalKind = kind;
        RemovedBy = removedBy.Trim();
        RemovedAt = removedAt;
        AddDomainEvent(new PortfolioUnassigned(this));
    }
}
