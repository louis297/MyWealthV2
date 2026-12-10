using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The PDF of a Funds Under Management Report (docs/features/funds-under-management-report.md §4.11): A4 landscape with
/// margins of 30 points, as the Performance Report and with its layout, the header, the seven numbered sections, and a
/// footer on every page with the Tenant's name, the report and its period, the page count and, when the report is
/// incomplete, "Incomplete". Layout only: every word comes from <see cref="FundsUnderManagementReport.Build"/>.
/// </summary>
public static class FundsUnderManagementPdf
{
    public static byte[] Render(FundsUnderManagementContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return CustomerPerformancePdf.Render(
            content.Title, content.Header, content.Sections, content.TenantName, content.FooterTitle, content.FooterStatus);
    }
}
