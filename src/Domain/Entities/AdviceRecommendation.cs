using MyWealthV2.Domain.AdviceRecords;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-records R11, R12: what a person recommends for one Custodial account of the Customer, or for a new one. Its PublicId
/// stays from its first write (R43). A save writes the rows of a record again, so the internal id does not stay while the
/// record is in preparation, and nothing names it before the give.
/// </summary>
public class AdviceRecommendation : BaseAuditableEntity
{
    private readonly List<AdviceRecommendationGoal> _goals = [];

    private AdviceRecommendation()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int AdviceRecordId { get; private set; }

    /// <summary>R11: the place in the order sent, from 0.</summary>
    public int Position { get; private set; }

    /// <summary>The account, or null for a new account that the Customer does not have yet.</summary>
    public int? AccountId { get; private set; }

    public AdviceAction Action { get; private set; }

    /// <summary>The portfolio of an Assign or a Change.</summary>
    public int? PortfolioId { get; private set; }

    public string? Reasons { get; private set; }

    public string? Benefits { get; private set; }

    public string? Risks { get; private set; }

    public string? Alternatives { get; private set; }

    public string? WhatChanges { get; private set; }

    public string? DepartureReason { get; private set; }

    /// <summary>R13: the goals it serves, in no order.</summary>
    public IReadOnlyList<AdviceRecommendationGoal> Goals => _goals;

    internal static AdviceRecommendation Create(
        int tenantId, int position, AdviceRecommendationEntry entry, AdviceReferences references)
    {
        var recommendation = new AdviceRecommendation
        {
            PublicId = entry.Id ?? Guid.NewGuid(),
            TenantId = tenantId,
            Position = position,
            AccountId = entry.AccountId is { } account ? references.Accounts[account] : null,
            Action = entry.Action!.Value,
            PortfolioId = entry.PortfolioId is { } portfolio ? references.Portfolios[portfolio] : null,
            Reasons = AdviceRecordContent.Normalise(entry.Reasons),
            Benefits = AdviceRecordContent.Normalise(entry.Benefits),
            Risks = AdviceRecordContent.Normalise(entry.Risks),
            Alternatives = AdviceRecordContent.Normalise(entry.Alternatives),
            WhatChanges = AdviceRecordContent.Normalise(entry.WhatChanges),
            DepartureReason = AdviceRecordContent.Normalise(entry.DepartureReason)
        };
        recommendation._goals.AddRange(
            entry.GoalIds.Select(goal => AdviceRecommendationGoal.Create(tenantId, references.Goals[goal])));
        return recommendation;
    }
}
