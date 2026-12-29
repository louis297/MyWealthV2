namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a requirement of a PIE reads on a quarter end, the best first (docs/features/fund-limits.md R22).</summary>
public enum PieRequirementState
{
    Met = 0,

    /// <summary>The firm says that the Act does not count the failure.</summary>
    Excepted = 1,
    NotChecked = 2,

    /// <summary>It fails in a quarter that starts within six months and a day of the first day as a PIE.</summary>
    Disregarded = 3,

    /// <summary>It fails, and has until the next quarter end to be put right.</summary>
    FirstQuarter = 4,

    /// <summary>It failed on the quarter end before too.</summary>
    NotRemedied = 5
}

/// <summary>A requirement on a quarter end: the line of the check of that day, or a breach that a person recorded
/// (docs/features/fund-limits.md R21).</summary>
public sealed record PieRequirementOfQuarter(FundLimitCheckLine? Line, FundLimitBreach? Breach, PieRequirementState State, DateOnly? RemedyBy)
{
    /// <summary>R22: the same requirement is the same kind, or the same recorded breach.</summary>
    internal (FundLimitKind? Kind, Guid? Recorded) Key => Line is null ? (null, Breach!.PublicId) : (Line.Kind, null);
}

/// <summary>A quarter end of a fund that is a multi-rate PIE (docs/features/fund-limits.md R20 to R22).</summary>
public sealed record PieQuarterEnd(
    DateOnly QuarterEnd, DateOnly QuarterStart, bool Disregarded, PieRequirementState State, IReadOnlyList<PieRequirementOfQuarter> Requirements);

/// <summary>
/// The quarter ends on which a multi-rate PIE is looked at (docs/features/fund-limits.md R20 to R23), worked out from the stored checks and
/// from what the firm says of the breaches now. A state changes nothing: whether the fund is still a PIE, the firm decides.
/// </summary>
public static class PieQuarterEnds
{
    /// <summary>The latest first. <paramref name="checks"/> has the check of each quarter end, its lines with their breaches, and
    /// <paramref name="recorded"/> the recorded breaches of the fund, all with their assessments.</summary>
    public static IReadOnlyList<PieQuarterEnd> Of(
        IEnumerable<FundLimitCheck> checks, IEnumerable<FundLimitBreach> recorded, DateOnly multiRatePieFrom, DateOnly? multiRatePieTo,
        DateOnly? limitsCheckedThrough)
    {
        return [];
    }

    /// <summary>R20: the quarter ends from the first day as a PIE through the last day that is checked, and not after the last PIE day, the
    /// earliest first.</summary>
    public static IEnumerable<DateOnly> DaysOf(DateOnly multiRatePieFrom, DateOnly? multiRatePieTo, DateOnly? limitsCheckedThrough) => [];
}
