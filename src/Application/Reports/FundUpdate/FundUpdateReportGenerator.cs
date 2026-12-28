using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.FundUpdate;

/// <summary>The generator of the Fund Update (docs/features/fund-update.md R33): one read at SNAPSHOT, then the words and the PDF. It forms
/// no figure.</summary>
public sealed class FundUpdateReportGenerator(FundUpdateSourceReader sources, TimeProvider time) : IReportGenerator
{
    public string Code => FundUpdateBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var (managedFundId, quarterEnd) = FundUpdateBinder.Bind(parameters.RootElement);
        var read = await sources.ReadAsync(execution.TenantId, managedFundId, quarterEnd, cancellationToken);
        return FundUpdatePdf.Render(FundUpdateReport.Build(read, time.GetUtcNow()));
    }
}
