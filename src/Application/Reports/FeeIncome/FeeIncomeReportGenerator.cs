using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>The Fee Income Report (docs/features/fee-income-report.md R27–R31).</summary>
public sealed class FeeIncomeReportGenerator : IReportGenerator
{
    public string Code => FeeIncomeBinder.Code;

    public Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken) => throw new NotImplementedException();
}
