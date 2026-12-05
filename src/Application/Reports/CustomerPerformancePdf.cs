using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Application.Reports;

/// <summary>The PDF of a Performance Report (docs/features/performance-report.md §4.5, R29).</summary>
public static class CustomerPerformancePdf
{
    public static byte[] Render(CustomerPerformanceContent content)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Content().Text("");
        })).GeneratePdf();
    }
}
