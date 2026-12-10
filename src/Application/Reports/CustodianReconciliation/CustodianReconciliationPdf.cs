using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The PDF of a Custodian Reconciliation Report (docs/features/custodian-reconciliation-report.md §4.4): A4 landscape with
/// margins of 30 points, with the layout of the Funds Under Management Report: the header, the line of a run that is not
/// of the day under it (R12), the numbered sections, and a footer on every page with the Tenant's name, the report, its
/// account and its run, and the page count. Layout only: every word comes from
/// <see cref="CustodianReconciliationReport.Build"/>.
/// </summary>
public static class CustodianReconciliationPdf
{
    public static byte[] Render(CustodianReconciliationContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return CustomerPerformancePdf.Render(
            content.Title, content.Header, content.Sections, content.TenantName, content.FooterTitle, footerStatus: null,
            notice: content.NotOfTheDay);
    }
}
