namespace MyWealthV2.Application.Reports.FundTaxReturn;

/// <summary>The generator of the Fund Tax Return Report (docs/features/fund-tax-statements.md R41).</summary>
public static class FundTaxReturnReportGenerator
{
    public static byte[] Render(FundTaxReturnContent content) =>
        CustomerPerformance.CustomerPerformancePdf.Render("", ["", ""], [], "", "", footerStatus: null);
}
