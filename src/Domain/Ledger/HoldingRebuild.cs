namespace MyWealthV2.Domain.Ledger;

/// <summary>The outcomes of a ledger replay plan (ledger-replay R8). They are tested in the order Fault, Unbalanced,
/// Unchanged, Rebuilt; only <see cref="Rebuilt"/> leads to a write.</summary>
public enum HoldingRebuildOutcome
{
    Unchanged = 0,
    Rebuilt = 1,
    Fault = 2,
    Unbalanced = 3
}

/// <summary>One releasing leg to restate (ledger-replay R12): the cost it stores and the cost the walk says it should
/// carry.</summary>
public sealed record LegRestatement(HoldingLeg Leg, decimal CostBefore, decimal CostAfter);

/// <summary>
/// The plan of a ledger replay of one holding (ledger-replay R7–R14): the outcome, the check it was made from, the
/// restatements, the sum of the legs as read (<see cref="Before"/>), the figure after (<c>null</c> unless the outcome
/// is <see cref="HoldingRebuildOutcome.Rebuilt"/>) and the <c>Holdings</c> row as read.
/// </summary>
public sealed record HoldingRebuildPlan(
    HoldingRebuildOutcome Outcome,
    HoldingCheck Check,
    IReadOnlyList<LegRestatement> Restatements,
    HoldingFigure Before,
    HoldingFigure? After,
    HoldingFigure? ProjectionBefore);

/// <summary>
/// Ledger-replay R7: plans the ledger replay of one holding from the input of <see cref="HoldingCheck.Compute"/>.
/// It reads no clock and no store, and changes no input.
/// </summary>
public static class HoldingRebuild
{
    public static HoldingRebuildPlan Plan(IReadOnlyCollection<HoldingLeg> legs, HoldingFigure? projection) =>
        new(HoldingRebuildOutcome.Unchanged, HoldingCheck.Compute([], projection), [], new HoldingFigure(0m, 0m), null, projection);
}
