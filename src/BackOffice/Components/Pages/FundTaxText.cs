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

    /// <summary>BO-T4: over the section State of the page of a fund.</summary>
    public const string State =
        "What the platform has worked out for this fund, and what waits for the firm. A TenantAdmin does this work in the Adviser Portal. Nothing can be changed here.";

    /// <summary>BO-T4, BO-T11: what the firm states, and not what the fund is.</summary>
    public static string TaxSettings(ManagedFundItem fund) => (fund.MultiRatePieFrom, fund.MultiRatePieTo) switch
    {
        (null, _) => "None",
        ({ } from, null) => $"The firm states a multi-rate PIE from {LedgerText.Date(from)}",
        ({ } from, { } to) => $"The firm states a multi-rate PIE from {LedgerText.Date(from)} through {LedgerText.Date(to)}"
    };

    /// <summary>BO-T5: the settings of a fund whose last PIE day has passed still answer <c>InEffect</c>.</summary>
    public static string TaxState(FundTaxSettingsItem settings) => settings switch
    {
        { Ended: true } => "Ended: the last PIE day has passed",
        { State: "Pending" } => "Pending: the first day has not come",
        { State: "InEffect" } => "In effect",
        _ => settings.State
    };

    /// <summary>BO-T6: over the Instruments that the income of a fund waits for.</summary>
    public static string IncomeWaits(FundIncomeWaitItem waiting) =>
        $"The income of this fund waits at {LedgerText.Date(waiting.Date)}. These Instruments have no FIF treatment for the tax year of that day. "
        + "The platform works out no income of that day or of a later day until each has one. The fund is valued, priced and dealt in as before.";

    /// <summary>BO-T6: under them. The firm says which treatment applies (BO-I10).</summary>
    public const string IncomeWaitsForATreatment =
        "Open an Instrument and add a line under \"FIF treatment\" for that tax year. The firm says which treatment applies; this page suggests none. The next valuation run takes the income up from that day.";

    public static string IncomeThrough(ManagedFundItem fund) =>
        fund.IncomeThrough is { } day ? LedgerText.Date(day) : "No income worked out yet";

    public static string AttributedThrough(ManagedFundItem fund) =>
        fund.AttributedThrough is { } day ? LedgerText.Date(day) : "Not attributed yet";

    public static string LimitsCheckedThrough(ManagedFundItem fund) =>
        fund.LimitsCheckedThrough is { } day ? LedgerText.Date(day) : "Not checked yet";

    public static string LatestFundUpdate(ManagedFundItem fund) =>
        fund.LatestFundUpdate is { } day ? $"Quarter end {LedgerText.Date(day)}" : "None released";

    /// <summary>BO-T8: under the report grants of a tenant with a managed fund, or null when every report of a fund is granted.</summary>
    public static string? NotGranted(IReadOnlyList<ReportGrantItem> reports)
    {
        var names = reports.Where(report => report.IsActive && !report.Granted && FundReports.Contains(report.Code)).Select(report => report.Name).ToList();
        return names.Count == 0
            ? null
            : $"This firm has a managed fund and is not granted: {string.Join(", ", names)}. The platform makes a Unit Confirmation, a Pricing Error "
              + "Notice and a Fund Exit Notice only while that report is granted. The firm can ask for the others only while they are granted.";
    }

    /// <summary>The codes of the reports of a managed fund: the Unit Confirmation of MF4, and the seven of MF7 to MF12.</summary>
    private static readonly HashSet<string> FundReports =
    [
        "customer-unit-confirmation", "customer-pricing-error-notice", "pricing-error-report", "customer-fund-tax-statement",
        "customer-fund-exit-notice", "fund-tax-return-report", "fund-update", "limit-breach-report"
    ];

    private static IReadOnlyList<string> AboveZero(params (string Label, int Count)[] counts) =>
        [.. counts.Where(line => line.Count > 0).Select(line => $"{line.Label}: {line.Count}")];
}
