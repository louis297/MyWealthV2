using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.FundPricingError;

/// <summary>The PDF of a Pricing Error Report (docs/features/fund-pricing-errors.md R40): A4 landscape, with the layout of the reports of
/// the firm. The firm block comes before the lines of the header. Layout only: every word comes from
/// <see cref="PricingErrorReport.Build"/>.</summary>
public static class PricingErrorReportPdf
{
    public static byte[] Render(PricingErrorReportContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return CustomerPerformancePdf.Render(
            content.Title, [.. Side(content.FirmBlock, content), .. Side(content.Header, content)], content.Sections, content.FirmName,
            content.FooterTitle, footerStatus: null);
    }

    /// <summary>The header is set in two columns of the same number of lines: the firm at the left, the error at the right.</summary>
    private static IEnumerable<string> Side(IReadOnlyList<string> lines, PricingErrorReportContent content) =>
        lines.Concat(Enumerable.Repeat("", Math.Max(content.FirmBlock.Count, content.Header.Count) - lines.Count));
}
