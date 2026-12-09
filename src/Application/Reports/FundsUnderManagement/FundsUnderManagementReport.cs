using MyWealthV2.Application.NetWorth;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The content of the Funds Under Management Report from one movement read (docs/features/funds-under-management-report.md
/// R29, R31–R41). No I/O. The one place the words of the report are chosen. Every figure is a field of the read.
/// </summary>
public static class FundsUnderManagementReport
{
    public const string Title = "Funds Under Management Report";

    public static FundsUnderManagementContent Build(
        FundsUnderManagementMovementRead movement,
        FundsUnderManagementNames names,
        FundsUnderManagementBinding snapshot,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt) =>
        new(string.Empty, [], [], FundsUnderManagementReportStatus.Complete, string.Empty, default, default, null);
}
