namespace MyWealthV2.Domain.Ledger;

/// <summary>A quantity and a cost of one holding: the sum of its legs, its <c>Holdings</c> row (ledger-check R18).</summary>
public sealed record HoldingFigure(decimal Quantity, decimal Cost);

/// <summary>The statuses of a holding, in the order they are tested (R19).</summary>
public enum HoldingCheckStatus
{
    Agrees = 0,
    CostDiffers = 1,
    Fault = 2
}

/// <summary>
/// The check of one holding (ledger-check R18–R20): its walk; <see cref="Legs"/>, the sum of every security leg, a
/// reversed pair included; <see cref="Projection"/>, the <c>Holdings</c> row or none; the status; the cost difference
/// (what the stored cost is too high by, <c>null</c> on a fault); and whether the row agrees with the legs.
/// </summary>
public sealed record HoldingCheck(
    HoldingWalkResult Walk,
    HoldingFigure Legs,
    HoldingFigure? Projection,
    HoldingCheckStatus Status,
    decimal? CostDifference,
    int DifferingLegs,
    bool ProjectionAgrees)
{
    public static HoldingCheck Compute(IReadOnlyCollection<HoldingLeg> legs, HoldingFigure? projection)
    {
        var walk = HoldingWalk.Walk(legs);

        // R18: what HoldingProjection builds the row from, a reversed pair included.
        var sum = new HoldingFigure(legs.Sum(leg => leg.Quantity), legs.Sum(leg => leg.Cost));

        // R19: the first status that applies.
        var status = walk.Fault is not null ? HoldingCheckStatus.Fault
            : walk.DifferingLegs > 0 || sum.Cost != walk.Cost ? HoldingCheckStatus.CostDiffers
            : HoldingCheckStatus.Agrees;
        var difference = walk.Cost is { } cost ? sum.Cost - cost : (decimal?)null;

        // R20: apart from the status.
        var projectionAgrees = projection is null
            ? sum.Quantity == 0m
            : projection.Quantity == sum.Quantity && projection.Cost == sum.Cost;

        return new HoldingCheck(walk, sum, projection, status, difference, walk.DifferingLegs, projectionAgrees);
    }
}
