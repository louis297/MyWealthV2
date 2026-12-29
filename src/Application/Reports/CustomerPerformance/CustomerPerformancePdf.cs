using MyWealthV2.Application.Reports.Charts;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using MyWealthV2.Application.Reports.Tax.CustomerIncomeSummary;

namespace MyWealthV2.Application.Reports.CustomerPerformance;

/// <summary>
/// The PDF of a Performance Report (docs/features/performance-report.md §4.5, R29): A4 landscape with margins of 30
/// points, the header, the nine numbered sections, and a footer on every page with the Customer's name, the report and
/// its period, the page count and, when the report is not complete, its status. A chart is the SVG of
/// <see cref="ReportChart"/>, placed in a box of its size and never split from its title or across two pages. Layout
/// only: every word comes from <see cref="CustomerPerformanceReport.Build"/>. The tables are laid out as those of
/// <see cref="CustomerIncomeSummaryPdf"/>.
/// </summary>
public static class CustomerPerformancePdf
{
    private const float ChartGap = 20;

    /// <summary>The space that a heading needs with the first lines under it.</summary>
    private const float SpaceUnderHeadings = 70;

    public static byte[] Render(CustomerPerformanceContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Render(content.Title, content.Header, content.Sections, content.CustomerName, content.FooterTitle, content.FooterStatus);
    }

    /// <summary>
    /// The layout of a report in the blocks of the Performance Report: the title, the header in two columns, the numbered
    /// sections, and a footer on every page with <paramref name="footerName"/>, <paramref name="footerTitle"/>, the page
    /// count and <paramref name="footerStatus"/>, when there is one. The Funds Under Management Report shares it
    /// (funds-under-management-report §4.11). A <paramref name="notice"/>, when there is one, is a line in bold under the
    /// header (custodian-reconciliation-report R12). With <paramref name="keepHeadings"/> no page ends between the heading of a section and
    /// what it is of (fund-limits R29).
    /// </summary>
    internal static byte[] Render(
        string title,
        IReadOnlyList<string> header,
        IReadOnlyList<PerformanceSection> sections,
        string footerName,
        string footerTitle,
        string? footerStatus,
        string? notice = null,
        bool keepHeadings = false)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(30);
                page.DefaultTextStyle(style => ReportFonts.Apply(style).FontSize(8.5f));
                page.Content().Column(column =>
                {
                    column.Spacing(3);
                    column.Item().Text(title).Bold().FontSize(16);
                    Header(column, header);
                    if (notice is not null)
                        column.Item().PaddingTop(4).Text(notice).Bold();

                    foreach (var section in sections)
                    {
                        if (!keepHeadings)
                        {
                            column.Item().PaddingTop(10).Text(section.Title).Bold().FontSize(12);
                            Section(column, section);
                            continue;
                        }

                        column.Item().EnsureSpace(SpaceUnderHeadings).Column(part =>
                        {
                            part.Spacing(3);
                            part.Item().PaddingTop(10).Text(section.Title).Bold().FontSize(12);
                            Section(part, section);
                        });
                    }
                });
                page.Footer().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text(footerName);
                    // The title of the report and what it is of keeps to one line (custodian-reconciliation-report §4.4).
                    row.RelativeItem(2).AlignCenter().Text(footerTitle);
                    row.RelativeItem().AlignRight().Text(text =>
                    {
                        text.Span("Page ");
                        text.CurrentPageNumber();
                        text.Span(" of ");
                        text.TotalPages();
                        if (footerStatus is { } status)
                            text.Span($"   {status}").Bold();
                    });
                });
            });
        }).GeneratePdf();
    }

    /// <summary>The header in two columns: who and which period at the left, when, in what and how complete at the right,
    /// so that the first page holds the summary and its three charts (§1.1, "Found on the page").</summary>
    private static void Header(ColumnDescriptor column, IReadOnlyList<string> header)
    {
        var half = (header.Count + 1) / 2;
        column.Item().Row(row =>
        {
            foreach (var lines in new[] { header.Take(half), header.Skip(half) })
            {
                row.RelativeItem().PaddingRight(12).Column(side =>
                {
                    side.Spacing(1);
                    foreach (var line in lines)
                        side.Item().Text(line);
                });
            }
        });
    }

    /// <summary>
    /// A section's blocks in order. In a section with charts, the blocks before the first chart are set in two columns:
    /// the first table and the lines that follow it at the left, the rest at the right.
    /// </summary>
    private static void Section(ColumnDescriptor column, PerformanceSection section)
    {
        var firstChart = section.Blocks.ToList().FindIndex(block => block is PerformanceCharts);
        var tables = section.Blocks.Take(Math.Max(firstChart, 0)).Count(block => block is PerformanceTable);
        if (firstChart <= 0 || tables < 2)
        {
            foreach (var block in section.Blocks)
                Block(column, block);
            return;
        }

        var before = section.Blocks.Take(firstChart).ToList();
        var second = before.FindIndex(1, block => block is PerformanceTable);
        column.Item().Row(row =>
        {
            row.RelativeItem().PaddingRight(20).Column(left =>
            {
                foreach (var block in before.Take(second))
                    Block(left, block);
            });
            row.RelativeItem().Column(right =>
            {
                foreach (var block in before.Skip(second))
                    Block(right, block);
            });
        });
        foreach (var block in section.Blocks.Skip(firstChart))
            Block(column, block);
    }

    private static void Block(ColumnDescriptor column, PerformanceBlock block)
    {
        switch (block)
        {
            case PerformanceText { Heading: true } heading:
                column.Item().PaddingTop(6).Text(heading.Text).Bold().FontSize(10);
                break;
            case PerformanceText text:
                column.Item().Text(text.Text);
                break;
            case PerformanceTable table:
                Table(column, table);
                break;
            case PerformanceCharts charts:
                // R29: a row of charts is kept whole, each chart with its title.
                column.Item().PaddingTop(4).ShowEntire().Row(row =>
                {
                    for (var i = 0; i < charts.Charts.Count; i++)
                    {
                        if (i > 0)
                            row.ConstantItem(ChartGap);

                        var chart = charts.Charts[i];
                        row.ConstantItem((float)chart.Width).Column(item =>
                        {
                            item.Item().PaddingBottom(2).Text(chart.Title).Bold().FontSize(10);
                            item.Item().Width((float)chart.Width).Height((float)chart.Height).Svg(Svg(chart));
                        });
                    }
                });
                break;
        }
    }

    private static string Svg(PerformanceChart chart) => chart switch
    {
        PerformanceLineChart line => ReportChart.Line(line.Chart),
        PerformanceBarChart bars => ReportChart.Bars(bars.Chart),
        _ => throw new ArgumentOutOfRangeException(nameof(chart))
    };

    private static void Table(ColumnDescriptor column, PerformanceTable table)
    {
        column.Item().PaddingVertical(2).Table(layout =>
        {
            layout.ColumnsDefinition(columns =>
            {
                foreach (var width in Widths(table))
                    columns.RelativeColumn(width);
            });
            layout.Header(header =>
            {
                foreach (var title in table.Columns)
                    header.Cell().BorderBottom(0.5f).PaddingBottom(2).Text(title).Bold();
            });
            foreach (var row in table.Rows)
            {
                for (var cell = 0; cell < table.Columns.Count; cell++)
                    layout.Cell().PaddingVertical(1).PaddingRight(4).Text(cell < row.Count ? row[cell] : "");
            }
        });
    }

    /// <summary>A column is as wide as its longest cell, within bounds, so that a long amount keeps to one line; or as
    /// wide as the table says.</summary>
    private static IEnumerable<float> Widths(PerformanceTable table) =>
        (IEnumerable<float>?)table.Widths ?? table.Columns.Select((title, index) =>
        {
            var longest = table.Rows.Select(row => index < row.Count ? row[index].Length : 0).DefaultIfEmpty(0).Max();
            var titleWords = title.Split(' ').Max(word => word.Length);
            return (float)Math.Clamp(Math.Max(longest, titleWords), 3, 50);
        });
}
