using MyWealthV2.Application.Fees.Income;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>
/// The content of the Fee Income Report from one read of fee income (docs/features/fee-income-report.md R29, R31–R40).
/// No I/O. The one place the words of the report are chosen. Every figure is a field of the read: the report adds
/// nothing up, converts nothing and counts nothing.
/// </summary>
public static class FeeIncomeReport
{
    public const string Title = "Fee Income Report";

    public const string NotAvailable = "not available";

    public static FeeIncomeContent Build(
        FeeIncomeRead income, FeeIncomeNames names, FirmPeriodBinding snapshot, DateTimeOffset generatedAt, DateTimeOffset readAt) =>
        new(string.Empty, [], [], FeeIncomeReportStatus.Complete, string.Empty, default, default, null);
}
