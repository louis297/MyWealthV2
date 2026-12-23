using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>The PDF of an advice document (advice-document §4.4).</summary>
public static class AdviceDocumentPdf
{
    public static byte[] Render(AdviceDocumentContent content)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(container => container.Page(page => page.Content().Text(""))).GeneratePdf();
    }
}
