using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R37: a unit holder of a tax year as the certificates name them.</summary>
public sealed record InvestorCertificate(string Reference, UnitHolderTaxSummary Summary, UnitHolderParticulars Holder);

/// <summary>The three files of a multi-rate PIE in the layout of Inland Revenue (docs/features/fund-tax-statements.md R34 to
/// R38).</summary>
public static class InlandRevenueFileLayout
{
    private static readonly string NoFields = new(',', 36);

    public static string PeriodicReturn(string fundName, IrdNumber fundNumber, QuarterReturnFigures figures) => NoFields;

    public static string AnnualReconciliation(string fundName, IrdNumber fundNumber, FundTaxYear year) => NoFields;

    public static string InvestorCertificates(
        string fundName, IrdNumber fundNumber, DateOnly periodEnd, IReadOnlyCollection<InvestorCertificate> certificates) => NoFields;

    public static string FileName(InlandRevenueFileKind kind, string symbol, DateOnly periodEnd) => "";

    public static string Clean(string text, int size) => "";
}
