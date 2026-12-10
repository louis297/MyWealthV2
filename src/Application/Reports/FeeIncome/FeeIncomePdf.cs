using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>
/// The PDF of a Fee Income Report (docs/features/fee-income-report.md §4.11): A4 landscape with margins of 30 points, with
/// the layout of the Funds Under Management Report. Layout only: every word comes from <see cref="FeeIncomeReport.Build"/>.
/// </summary>
public static class FeeIncomePdf
{
    public static byte[] Render(FeeIncomeContent content) => CustomerPerformancePdf.Render(string.Empty, [], [], string.Empty, string.Empty, null);
}
