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
        ArgumentNullException.ThrowIfNull(checks);
        ArgumentNullException.ThrowIfNull(recorded);
        var byDay = checks.ToDictionary(check => check.Date);
        var requirements = recorded
            .Where(row => row.Source == LimitBreachSource.Recorded && row.Group == FundLimitGroup.PieRequirement)
            .OrderBy(row => row.FirstDay).ThenBy(row => row.Id)
            .ToList();
        var ends = new List<PieQuarterEnd>();
        foreach (var quarterEnd in DaysOf(multiRatePieFrom, multiRatePieTo, limitsCheckedThrough))
        {
            var start = FundTaxRules.QuarterOf(quarterEnd).From;
            var disregarded = PieRequirements.IsDisregarded(start, multiRatePieFrom);
            var before = ends.Count == 0
                ? []
                : ends[^1].Requirements.Where(row => row.State is PieRequirementState.FirstQuarter or PieRequirementState.NotRemedied)
                    .Select(row => row.Key).ToHashSet();
            var lines = byDay.TryGetValue(quarterEnd, out var check) ? check.Lines.Where(line => line.Group == FundLimitGroup.PieRequirement) : [];
            List<PieRequirementOfQuarter> found =
            [
                .. lines.OrderBy(line => line.Kind).Select(line => Read(line, line.Breach)),
                .. requirements.Where(row => row.WasOutsideIn(quarterEnd, quarterEnd)).Select(row => Read(null, row))
            ];
            ends.Add(new PieQuarterEnd(
                quarterEnd, start, disregarded, found.Select(row => row.State).DefaultIfEmpty(PieRequirementState.Met).Max(), found));

            PieRequirementOfQuarter Read(FundLimitCheckLine? line, FundLimitBreach? breach)
            {
                var requirement = new PieRequirementOfQuarter(line, breach, PieRequirementState.Met, null);
                return line?.Status switch
                {
                    FundLimitStatus.NotChecked => requirement with { State = PieRequirementState.NotChecked },
                    FundLimitStatus.Inside => requirement,
                    _ when breach?.CurrentAssessment?.Outcome == LimitBreachOutcome.ExceptionApplies => requirement with { State = PieRequirementState.Excepted },
                    _ when disregarded => requirement with { State = PieRequirementState.Disregarded },
                    _ when before.Contains(requirement.Key) => requirement with { State = PieRequirementState.NotRemedied },
                    _ => requirement with { State = PieRequirementState.FirstQuarter, RemedyBy = EndAfter(quarterEnd) }
                };
            }
        }

        ends.Reverse();
        return ends;
    }

    /// <summary>R20: the quarter ends from the first day as a PIE through the last day that is checked, and not after the last PIE day, the
    /// earliest first.</summary>
    public static IEnumerable<DateOnly> DaysOf(DateOnly multiRatePieFrom, DateOnly? multiRatePieTo, DateOnly? limitsCheckedThrough)
    {
        for (var day = FundTaxRules.QuarterOf(multiRatePieFrom).To; day <= limitsCheckedThrough && !(day > multiRatePieTo); day = EndAfter(day))
        {
            yield return day;
        }
    }

    private static DateOnly EndAfter(DateOnly quarterEnd) => FundTaxRules.QuarterOf(quarterEnd.AddDays(1)).To;
}
