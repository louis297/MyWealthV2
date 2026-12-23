using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// The PDF of a Customer Statement (docs/features/customer-statement.md §4.4): A4 landscape with margins of 30 points, the
/// firm block and the title, the header, the seven numbered sections, and a footer on every page with the Customer's name,
/// the statement and its period, the page count and, when it is incomplete, "Incomplete". Layout only: every word comes
/// from <see cref="CustomerStatementReport.Build"/>. The tables are laid out as those of the Performance Report.
/// </summary>
public static class CustomerStatementPdf
{
    private const float LineSpacing = 3;

    // The height that a title or a heading takes with the space around it, and that the start of a block takes: two lines of a
    // text, or the head and the first row of a table whose cells hold several lines.
    private const float TitleHeight = 28;
    private const float HeadingHeight = 22;
    private const float TextStart = 26;
    private const float TableStart = 75;

    public static byte[] Render(CustomerStatementContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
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
                    column.Spacing(LineSpacing);
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().AlignBottom().Text(content.Title).Bold().FontSize(16);
                        row.RelativeItem().AlignRight().Column(firm =>
                        {
                            for (var line = 0; line < content.FirmBlock.Count; line++)
                            {
                                if (line == 0)
                                    firm.Item().AlignRight().Text(content.FirmBlock[line]).Bold();
                                else
                                    firm.Item().AlignRight().Text(content.FirmBlock[line]);
                            }
                        });
                    });
                    column.Item().PaddingTop(4).Column(header =>
                    {
                        header.Spacing(1);
                        foreach (var line in content.Header)
                            header.Item().Text(line);
                    });

                    foreach (var section in content.Sections)
                        Section(column, section);
                });
                page.Footer().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text(content.CustomerName);
                    row.RelativeItem().AlignCenter().Text(content.FooterTitle);
                    row.RelativeItem().AlignRight().Text(text =>
                    {
                        text.Span("Page ");
                        text.CurrentPageNumber();
                        text.Span(" of ");
                        text.TotalPages();
                        if (content.FooterStatus is { } status)
                            text.Span($"   {status}").Bold();
                    });
                });
            });
        }).GeneratePdf();
    }

    /// <summary>Found on the page (§11): a title or a heading is never left alone at the foot of a page. It is one item with
    /// the block after it, which starts on the next page when the heading and the start of the block do not fit.</summary>
    private static void Section(ColumnDescriptor column, StatementSection section)
    {
        // A section without a block still prints its title.
        var first = 0;
        do
        {
            var last = first;
            while (last < section.Blocks.Count - 1 && section.Blocks[last] is StatementText { Heading: true })
                last++;

            var blocks = section.Blocks.Skip(first).Take(last - first + 1).ToList();
            var opens = first == 0;
            column.Item().EnsureSpace((opens ? TitleHeight : 0) + blocks.Sum(Start)).Column(group =>
            {
                group.Spacing(LineSpacing);
                if (opens)
                    group.Item().PaddingTop(10).Text(section.Title).Bold().FontSize(12);
                foreach (var block in blocks)
                    Block(group, block);
            });
            first = last + 1;
        }
        while (first < section.Blocks.Count);
    }

    private static float Start(StatementBlock block) => block switch
    {
        StatementText { Heading: true } => HeadingHeight,
        StatementTable => TableStart,
        _ => TextStart
    };

    private static void Block(ColumnDescriptor column, StatementBlock block)
    {
        switch (block)
        {
            case StatementText { Heading: true } heading:
                column.Item().PaddingTop(6).Text(heading.Text).Bold().FontSize(10);
                break;
            case StatementText text:
                column.Item().Text(text.Text);
                break;
            case StatementTable table:
                Table(column, table);
                break;
        }
    }

    private static void Table(ColumnDescriptor column, StatementTable table)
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
                    header.Cell().BorderBottom(0.5f).PaddingBottom(2).PaddingRight(8).Text(title).Bold();
            });
            foreach (var row in table.Rows)
            {
                for (var cell = 0; cell < table.Columns.Count; cell++)
                    layout.Cell().PaddingVertical(1).PaddingRight(8).Text(cell < row.Count ? row[cell] : "");
            }
        });
    }

    /// <summary>A column is as wide as its longest cell, within bounds, so that a long amount keeps to one line and a
    /// short column of figures does not touch the next one (found on the page, §11).</summary>
    private static IEnumerable<float> Widths(StatementTable table) =>
        table.Columns.Select((title, index) =>
        {
            var longest = table.Rows
                .Select(row => index < row.Count ? row[index].Split('\n').Max(part => part.Length) : 0)
                .DefaultIfEmpty(0)
                .Max();
            var titleWords = title.Split(' ').Max(word => word.Length);
            return (float)Math.Clamp(Math.Max(longest, titleWords), 8, 60);
        });
}
