using MyWealthV2.Application.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>
/// Due-diligence-file-and-register §4.5: the PDF of a due diligence file, A4 portrait with margins of 36 points and the
/// fonts of every report. The title and the header, the nine numbered sections, and a footer on every page with the name
/// of the firm, the footer text and the page count. Layout only: every word comes from <see cref="DueDiligenceFile.Build"/>.
/// </summary>
public static class DueDiligenceFilePdf
{
    private const float IndentPoints = 12;

    public static byte[] Render(DueDiligenceFileContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        QuestPDF.Settings.License = LicenseType.Community;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(style => ReportFonts.Apply(style).FontSize(9));
                page.Content().Column(column =>
                {
                    column.Spacing(2);
                    column.Item().Text(content.Title).Bold().FontSize(18);
                    column.Item().PaddingTop(6).Column(header =>
                    {
                        header.Spacing(1);
                        foreach (var line in content.Header)
                        {
                            header.Item().Text(line);
                        }
                    });

                    foreach (var section in content.Sections)
                    {
                        column.Item().PaddingTop(12).Text($"{section.Number}. {section.Title}").Bold().FontSize(13);
                        foreach (var line in section.Lines)
                        {
                            Line(column, line);
                        }
                    }
                });
                page.Footer().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text(content.FirmName).FontSize(7.5f);
                    // The footer text keeps to one line: the id of a Customer and the time are long.
                    row.RelativeItem(4).AlignCenter().Text(content.FooterText).FontSize(7.5f);
                    row.RelativeItem().AlignRight().Text(text =>
                    {
                        text.DefaultTextStyle(style => style.FontSize(7.5f));
                        text.Span("Page ");
                        text.CurrentPageNumber();
                        text.Span(" of ");
                        text.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    private static void Line(ColumnDescriptor column, FileLine line)
    {
        var item = column.Item().PaddingLeft(line.Indent * IndentPoints);
        switch (line.Kind)
        {
            case FileLineKind.Heading:
                item.PaddingTop(4).Text(line.Text).Bold();
                break;
            case FileLineKind.Field:
                item.Row(row =>
                {
                    row.ConstantItem(150).Text(line.Text).FontColor(Colors.Grey.Darken2);
                    row.RelativeItem().Text(line.Value ?? string.Empty);
                });
                break;
            default:
                item.Text(line.Text);
                break;
        }
    }
}
