using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.LimitBreach;

/// <summary>The PDF of a Limit Breach Report (docs/features/fund-limits.md R29): A4 landscape, with the layout of the reports of the firm.
/// Layout only: every word comes from <see cref="LimitBreachReport.Build"/>.</summary>
public static class LimitBreachPdf
{
    public static byte[] Render(LimitBreachReportContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return CustomerPerformancePdf.Render(
            content.Title, [.. Side(content.FirmBlock, content), .. Side(content.Header, content)], content.Sections, content.FirmName,
            content.FooterTitle, footerStatus: null, keepHeadings: true);
    }

    /// <summary>The header is set in two columns of the same number of lines: the firm at the left, the fund at the right.</summary>
    private static IEnumerable<string> Side(IReadOnlyList<string> lines, LimitBreachReportContent content) =>
        lines.Concat(Enumerable.Repeat("", Math.Max(content.FirmBlock.Count, content.Header.Count) - lines.Count));
}
