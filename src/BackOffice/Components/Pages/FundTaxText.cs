namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-fund-tax: the wording of what a SystemAdmin reads of the pricing errors, the income, the tax, the fund
/// updates and the limits of a managed fund.</summary>
public static class FundTaxText
{
    /// <summary>BO-T2: the lines that the dealing step adds to "Dealt", each only above 0.</summary>
    public static IReadOnlyList<string> Dealt(ValuationRunItem run) =>
        AboveZero(("Pricing errors applied", run.PricingErrorsApplied), ("Tax lines applied", run.FundTaxLinesApplied));

    /// <summary>BO-T1: under "Days attributed", each only above 0.</summary>
    public static IReadOnlyList<string> Attributed(ValuationRunItem run) =>
        AboveZero(("Quarters worked out", run.FundTaxQuartersWorkedOut), ("Quarters held", run.FundTaxQuartersHeld));

    /// <summary>BO-T1: under "Limit checks", each only above 0.</summary>
    public static IReadOnlyList<string> LimitChecks(ValuationRunItem run) =>
        AboveZero(("Breaches opened", run.FundLimitBreachesOpened), ("Breaches ended", run.FundLimitBreachesEnded));

    /// <summary>BO-T3: the sentence under the runs, newest first, or null when no income waited in the newest.</summary>
    public static string? IncomeWaited(IReadOnlyList<ValuationRunItem> runs) =>
        runs is [{ FundsIncomeWaiting: > 0 and var waiting }, ..]
            ? "Funds whose income waited in the newest run for an Instrument that has no FIF treatment for the tax year of the day: "
              + $"{waiting}. The page of a fund, under Managed funds, names the Instruments."
            : null;

    private static IReadOnlyList<string> AboveZero(params (string Label, int Count)[] counts) =>
        [.. counts.Where(line => line.Count > 0).Select(line => $"{line.Label}: {line.Count}")];
}
