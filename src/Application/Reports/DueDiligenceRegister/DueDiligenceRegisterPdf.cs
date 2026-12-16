using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>
/// The PDF of a Due Diligence Register (due-diligence-file-and-register §4.7): A4 landscape with margins of 30 points, with
/// the layout and the fonts of the Funds Under Management Report, the header, the four numbered sections, and a footer on
/// every page with the Tenant's name, the report and its time, and the page count. No chart. Layout only.
/// </summary>
public static class DueDiligenceRegisterPdf
{
    public static byte[] Render(DueDiligenceRegisterContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return CustomerPerformancePdf.Render(content.Title, content.Header, content.Sections, content.TenantName, content.FooterTitle, null);
    }
}
