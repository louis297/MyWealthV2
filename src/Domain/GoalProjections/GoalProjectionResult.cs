using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.GoalProjections;

/// <summary>Goal-projections R11, R19, R23: what a projection reads of the goal: the amount it needs with its currency, or
/// neither, and the day.</summary>
public sealed record ProjectedGoal(decimal? Amount, string? Currency, DateOnly? TargetDate);

/// <summary>Goal-projections R13: an account that a projection counts, with <c>total</c> of its valuation for the day of the
/// projection. <paramref name="Complete"/> is false when the valuation left out a holding that it could not value.</summary>
public sealed record ProjectedAccount(bool IsOpen, decimal Value, bool Complete);

/// <summary>Goal-projections R29: a projection worked out, or the names of what stops it, in the order of
/// <see cref="ProjectionGap"/>. The one is there exactly when the other is empty.</summary>
public sealed record GoalProjectionOutcome(IReadOnlyList<ProjectionGap> Missing, GoalProjectionResult? Result);

/// <summary>
/// Goal-projections R19 to R23: the figures of a projection with everything they were worked out from beside the inputs.
/// <paramref name="Projected"/> is in the money of <paramref name="AsOf"/>. An estimate, and no claim that a goal will be reached
/// (R43).
/// </summary>
public sealed record GoalProjectionResult(
    DateOnly AsOf,
    int Years,
    decimal StartingAmount,
    bool StartingComplete,
    ProjectionAssumptionsVersion Assumptions,
    decimal ReturnPercent,
    decimal Projected,
    ProjectionComparison Comparison,
    decimal? Difference,
    decimal? Weekly);
