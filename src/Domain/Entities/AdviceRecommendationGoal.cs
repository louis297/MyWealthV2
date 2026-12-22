namespace MyWealthV2.Domain.Entities;

/// <summary>Advice-records R13: a goal of the Customer's fact find that a recommendation serves.</summary>
public class AdviceRecommendationGoal
{
    private AdviceRecommendationGoal()
    {
    }

    public int RecommendationId { get; private set; }

    public int GoalId { get; private set; }

    public int TenantId { get; private set; }

    internal static AdviceRecommendationGoal Create(int tenantId, int goalId) => new() { TenantId = tenantId, GoalId = goalId };
}
