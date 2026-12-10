using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The PDF of a Custodian Reconciliation Report (docs/features/custodian-reconciliation-report.md §4.4): A4 landscape with
/// margins of 30 points, with the layout of the Funds Under Management Report: the header, the line of a run that is not
/// of the day under it (R12), the numbered sections, and a footer on every page with the Tenant's name, the report, its
/// account and its run, and the page count. Layout only: every word comes from
/// <see cref="CustodianReconciliationReport.Build"/>.
/// </summary>
public static class CustodianReconciliationPdf
{
    /// <summary>The widest an instrument's name is let be, in characters; a longer name wraps.</summary>
    private const int NameWidth = 30;

    public static byte[] Render(CustodianReconciliationContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var sections = content.Sections
            .Select(section => section with { Blocks = section.Blocks.Select(Sized).ToList() })
            .ToList();
        return CustomerPerformancePdf.Render(
            content.Title, content.Header, sections, content.TenantName, content.FooterTitle, footerStatus: null,
            notice: content.NotOfTheDay);
    }

    /// <summary>
    /// §10, found on the page: in a table of ten columns a column as wide as its longest cell leaves a symbol and a
    /// quantity no room beside a long name. Each column gets its longest cell and the room between columns; the name of
    /// an instrument wraps past <see cref="NameWidth"/> characters.
    /// </summary>
    private static PerformanceBlock Sized(PerformanceBlock block)
    {
        if (block is not PerformanceTable table)
            return block;

        var widths = table.Columns.Select((title, index) =>
        {
            var longest = table.Rows.Select(row => index < row.Count ? row[index].Length : 0).DefaultIfEmpty(0).Max();
            var titleWords = title.Split(' ').Max(word => word.Length);
            var width = Math.Max(longest, titleWords);
            return (float)(title == "Instrument" ? Math.Min(width, NameWidth) : width) + 2;
        }).ToList();
        return table with { Widths = widths };
    }
}
