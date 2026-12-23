using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.GoalProjections;

/// <summary>
/// Goal-projections R19 to R24: works a projection out by the formulas of clauses 6 and 7 of Schedule 7A of the Financial Markets
/// Conduct Regulations 2014. The preview, the read of an advice record in preparation and the give call it, so that the three
/// never disagree. A pure function: no clock and no store.
/// </summary>
public static class GoalProjection
{
    public const int MinYears = 1;

    public const int MaxYears = 100;

    /// <summary>R19: the whole months from <paramref name="asOf"/> to <paramref name="targetDate"/>, rounded to whole years, a
    /// half rounded up.</summary>
    public static int Years(DateOnly asOf, DateOnly targetDate) => 0;

    /// <summary>R19 to R23, R29: the figures, or what stops them. <paramref name="goal"/> is null when the working version of the
    /// fact find does not name it.</summary>
    public static GoalProjectionOutcome WorkOut(
        GoalProjectionInputs inputs,
        ProjectedGoal? goal,
        IReadOnlyList<ProjectedAccount> accounts,
        ProjectionAssumptionsVersion assumptions,
        DateOnly asOf) => new([], null);
}
