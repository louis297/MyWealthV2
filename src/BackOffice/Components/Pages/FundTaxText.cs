namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-fund-tax: the wording of what a SystemAdmin reads of the pricing errors, the income, the tax, the fund
/// updates and the limits of a managed fund.</summary>
public static class FundTaxText
{
    /// <summary>BO-T2: the lines that the dealing step adds to "Dealt", each only above 0.</summary>
    public static IReadOnlyList<string> Dealt(ValuationRunItem run) => [];

    /// <summary>BO-T1: under "Days attributed", each only above 0.</summary>
    public static IReadOnlyList<string> Attributed(ValuationRunItem run) => [];

    /// <summary>BO-T1: under "Limit checks", each only above 0.</summary>
    public static IReadOnlyList<string> LimitChecks(ValuationRunItem run) => [];

    /// <summary>BO-T3: the sentence under the runs, newest first, or null when no income waited in the newest.</summary>
    public static string? IncomeWaited(IReadOnlyList<ValuationRunItem> runs) => null;
}
