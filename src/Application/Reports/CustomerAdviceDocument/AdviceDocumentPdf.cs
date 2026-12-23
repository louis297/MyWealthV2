using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>
/// The PDF of an advice document (advice-document §4.4): A4 portrait with margins of 30 points, a document of several pages. The
/// firm block and the title, the header, the parts in their order, and a footer on every page with the Customer's name, the
/// title with the reference, and the page count. Layout only: every word comes from <see cref="AdviceDocumentReport.Build"/>.
/// </summary>
public static class AdviceDocumentPdf
{
    public static byte[] Render(AdviceDocumentContent content)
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
                    column.Item().PaddingTop(8).Text(content.Subject).Bold().FontSize(12);
                    column.Item().Column(header =>
                    {
                        header.Spacing(1);
                        foreach (var line in content.Header)
                            header.Item().Text(line);
                    });

                    foreach (var part in content.Parts)
                    {
                        // R27: every part has a heading of the same size, the firm's disclosure too.
                        column.Item().PaddingTop(14).EnsureSpace(60).BorderBottom(0.75f).BorderColor(Colors.Grey.Medium).PaddingBottom(3)
                            .Text(part.Heading).Bold().FontSize(14);
                        foreach (var block in part.Blocks)
                            Block(column, block);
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

    private static void Block(ColumnDescriptor column, AdviceDocumentBlock block)
    {
        switch (block)
        {
            case AdviceDocumentHeading heading:
                column.Item().PaddingTop(8).EnsureSpace(40).Text(heading.Text).Bold().FontSize(12);
                break;
            case AdviceDocumentLabel label:
                column.Item().PaddingTop(4).EnsureSpace(30).Text(label.Text).Bold();
                break;
            case AdviceDocumentText text:
                column.Item().PaddingTop(text.Apart ? 8 : 0).Text(text.Text);
                break;
            case AdviceDocumentTable table:
                column.Item().PaddingVertical(2).Table(descriptor => Table(descriptor, table));
                break;
        }
    }

    private static void Table(TableDescriptor descriptor, AdviceDocumentTable table)
    {
        descriptor.ColumnsDefinition(columns =>
        {
            foreach (var column in table.Columns)
                columns.RelativeColumn(column.Width);
        });
        descriptor.Header(header =>
        {
            foreach (var column in table.Columns)
                Cell(header.Cell().BorderBottom(0.75f).BorderColor(Colors.Grey.Medium), column).Text(column.Title).Bold().FontSize(9);
        });
        foreach (var row in table.Rows)
        {
            for (var index = 0; index < table.Columns.Count; index++)
                Cell(descriptor.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten2), table.Columns[index]).Text(row[index]);
        }
    }

    private static IContainer Cell(IContainer cell, AdviceDocumentColumn column)
    {
        var padded = cell.PaddingVertical(3).PaddingRight(column.Figures ? 0 : 6);
        return column.Figures ? padded.AlignRight() : padded;
    }
}
