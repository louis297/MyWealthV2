using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>
/// The PDF of a trade confirmation, a trade cancellation notice, a unit confirmation or a notice of a pricing error (trade-confirmation
/// §4.5, fund-dealing R39, fund-pricing-errors R38): A4 portrait with margins of
/// 30 points, a letter of one page. The firm block and the title, the header, the blocks in their order, and a footer on
/// every page with the Customer's name, the title with the reference, and the page count. Layout only: every word comes
/// from <see cref="TradeConfirmationReport.Build"/>.
/// </summary>
public static class TradeConfirmationPdf
{
    /// <summary>Two headings, the titles of a table and its first row, in points.</summary>
    private const float SpaceUnderHeadings = 110;

    public static byte[] Render(TradeConfirmationContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        QuestPDF.Settings.License = LicenseType.Community;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(style => ReportFonts.Apply(style).FontSize(10));
                page.Content().Column(column =>
                {
                    column.Spacing(4);
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().AlignBottom().Text(content.Title).Bold().FontSize(18);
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
                    column.Item().PaddingTop(8).Column(header =>
                    {
                        header.Spacing(1);
                        foreach (var line in content.Header)
                            header.Item().Text(line);
                    });

                    // A sentence or a table right under the header (the break, on a notice) stands apart from it.
                    if (content.Blocks.Count > 0 && !IsHeading(content.Blocks[0]))
                        column.Item().PaddingTop(8);

                    for (var index = 0; index < content.Blocks.Count; index++)
                    {
                        if (!IsHeading(content.Blocks[index]))
                        {
                            Block(column, content.Blocks[index]);
                            continue;
                        }

                        // A heading is one item with what it heads, and goes to the next page with it when little of it would fit.
                        var first = index;
                        while (index + 1 < content.Blocks.Count && IsHeading(content.Blocks[index]))
                            index++;
                        var last = index;
                        column.Item().EnsureSpace(SpaceUnderHeadings).Column(part =>
                        {
                            part.Spacing(4);
                            for (var block = first; block <= last; block++)
                                Block(part, content.Blocks[block]);
                        });
                    }
                });
                page.Footer().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text(content.CustomerName).FontSize(8.5f);
                    row.RelativeItem().AlignCenter().Text(content.FooterTitle).FontSize(8.5f);
                    row.RelativeItem().AlignRight().Text(text =>
                    {
                        text.DefaultTextStyle(style => style.FontSize(8.5f));
                        text.Span("Page ");
                        text.CurrentPageNumber();
                        text.Span(" of ");
                        text.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    private static bool IsHeading(TradeConfirmationBlock block) => block is TradeConfirmationHeading or TradeConfirmationSubheading;

    private static void Block(ColumnDescriptor column, TradeConfirmationBlock block)
    {
        switch (block)
        {
            case TradeConfirmationHeading heading:
                column.Item().PaddingTop(12).Text(heading.Text).Bold().FontSize(12);
                break;
            case TradeConfirmationSubheading heading:
                column.Item().PaddingTop(6).Text(heading.Text).Bold();
                break;
            case TradeConfirmationText text:
                column.Item().Text(text.Text);
                break;
            case TradeConfirmationLines lines:
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(190);
                        columns.RelativeColumn();
                    });
                    foreach (var line in lines.Lines)
                    {
                        table.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).Text(line.Label);
                        table.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).Text(line.Value);
                    }
                });
                break;
            case TradeConfirmationTable rows:
                column.Item().PaddingVertical(4).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        foreach (var width in rows.Widths)
                            columns.RelativeColumn(width);
                    });
                    table.Header(header =>
                    {
                        foreach (var title in rows.Columns)
                            header.Cell().BorderBottom(0.75f).BorderColor(Colors.Grey.Medium).PaddingVertical(3).PaddingRight(4).Text(title).Bold().FontSize(8.5f);
                    });
                    foreach (var cell in rows.Rows.SelectMany(row => row))
                        table.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).PaddingRight(4).Text(cell).FontSize(8.5f);
                });
                break;
        }
    }
}
