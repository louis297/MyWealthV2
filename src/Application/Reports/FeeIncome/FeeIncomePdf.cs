using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>
/// The PDF of a Fee Income Report (docs/features/fee-income-report.md §4.11): A4 landscape with margins of 30 points, with
/// the layout of the Funds Under Management Report, the header, the seven numbered sections, and a footer on every page
/// with the Tenant's name, the report and its period, the page count and, when the report is incomplete, "Incomplete".
/// Layout only: every word comes from <see cref="FeeIncomeReport.Build"/>.
/// </summary>
public static class FeeIncomePdf
{
    public static byte[] Render(FeeIncomeContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return CustomerPerformancePdf.Render(
            content.Title, content.Header, content.Sections, content.TenantName, content.FooterTitle, content.FooterStatus);
    }
}
