using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Application.Reports.FundUpdate;

/// <summary>
/// The PDF of a Fund Update (docs/features/fund-update.md R34 to R39): A4 portrait with margins of 30 points, for an investor to read. The
/// title and the firm block, the header, the ten sections in their order, and a footer on every page. Layout only: every word and every
/// drawing comes from <see cref="FundUpdateReport.Build"/>.
/// </summary>
public static class FundUpdatePdf
{
    /// <summary>A heading and a few lines of the text under it, in points.</summary>
    private const float SpaceUnderHeadings = 70;

    public static byte[] Render(FundUpdateContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        QuestPDF.Settings.License = LicenseType.Community;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(style => ReportFonts.Apply(style).FontSize(9).LineHeight(1.15f));
                page.Content().Column(column =>
                {
                    column.Spacing(4);
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Column(header =>
                        {
                            header.Item().PaddingBottom(4).Text(FundUpdateReport.Title).Bold().FontSize(20);
                            Lines(header, content.Header);
                        });
                        row.RelativeItem().AlignRight().Column(firm => Lines(firm, content.FirmBlock, right: true));
                    });
                    foreach (var section in content.Sections)
                    {
                        Section(column, section);
                    }
                });
                page.Footer().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem(3).Text(content.FooterTitle).FontSize(8);
                    row.RelativeItem().AlignRight().Text(text =>
                    {
                        text.DefaultTextStyle(style => style.FontSize(8));
                        text.Span("Page ");
                        text.CurrentPageNumber();
                        text.Span(" of ");
                        text.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    private static void Lines(ColumnDescriptor column, IReadOnlyList<string> lines, bool right = false)
    {
        for (var line = 0; line < lines.Count; line++)
        {
            var item = right ? column.Item().AlignRight() : column.Item();
            var text = item.Text(lines[line]);
            if (line == 0)
            {
                text.Bold();
            }
        }
    }

    /// <summary>A heading is one item with what it heads, so that none ends a page, and so is a piece with the one it stays with. A drawing or
    /// a table of figures is kept whole with them, and a text needs room for a few lines.</summary>
    private static void Section(ColumnDescriptor column, FundUpdateSection section)
    {
        var parts = new List<Action<ColumnDescriptor>>
        {
            item => item.Item().PaddingTop(8).BorderBottom(0.75f).BorderColor(Colors.Grey.Medium).PaddingBottom(2).Text(section.Title).Bold().FontSize(12.5f)
        };
        var whole = false;
        foreach (var block in section.Blocks)
        {
            parts.Add(item => Block(item, block));
            whole |= block is FundUpdateDrawing or FundUpdateTable { FigureColumns: > 0 };
            if (block is FundUpdateSubheading || block.WithNext)
            {
                continue;
            }

            var together = parts;
            var container = whole ? column.Item().ShowEntire() : together.Count > 1 ? column.Item().EnsureSpace(SpaceUnderHeadings) : column.Item();
            container.Column(item =>
            {
                item.Spacing(4);
                together.ForEach(part => part(item));
            });
            (parts, whole) = ([], false);
        }
    }

    private static void Block(ColumnDescriptor column, FundUpdateBlock block)
    {
        switch (block)
        {
            case FundUpdateSubheading subheading:
                column.Item().PaddingTop(5).Text(subheading.Text).Bold().FontSize(10.5f);
                break;
            case FundUpdateText text:
                column.Item().Text(text.Text);
                break;
            case FundUpdateDrawing drawing:
                column.Item().PaddingVertical(4).Width((float)drawing.Width).Height((float)drawing.Height).Svg(drawing.Svg);
                break;
            case FundUpdateTable table:
                Table(column, table);
                break;
        }
    }

    private static void Table(ColumnDescriptor column, FundUpdateTable content)
    {
        column.Item().PaddingVertical(2).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                foreach (var width in content.Widths)
                {
                    columns.RelativeColumn(width);
                }
            });
            if (content.Columns is { } titles)
            {
                table.Header(header =>
                {
                    for (var index = 0; index < titles.Count; index++)
                    {
                        Side(header.Cell().BorderBottom(0.75f).BorderColor(Colors.Grey.Medium).PaddingVertical(2).PaddingRight(4), content, index)
                            .Text(titles[index]).Bold().FontSize(8.5f);
                    }
                });
            }

            foreach (var row in content.Rows)
            {
                for (var index = 0; index < row.Count; index++)
                {
                    Side(table.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).PaddingRight(4), content, index)
                        .Text(row[index]);
                }
            }
        });
    }

    /// <summary>The figures of a table stand at the right.</summary>
    private static IContainer Side(IContainer cell, FundUpdateTable content, int index) => index >= content.Widths.Count - content.FigureColumns ? cell.AlignRight() : cell;
}
