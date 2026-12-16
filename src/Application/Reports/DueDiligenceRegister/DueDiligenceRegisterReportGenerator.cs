using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>
/// The Due Diligence Register (due-diligence-file-and-register R39, R42, R43): the stored snapshot bound again, the
/// register read once with the Tenant of the execution, the day <c>to</c> and the time it starts, then the content and the
/// PDF. It writes nothing but the result file the job stores, and succeeds whatever the register holds.
/// </summary>
public sealed class DueDiligenceRegisterReportGenerator(DueDiligenceRegisterReader reader, TimeProvider time) : IReportGenerator
{
    public string Code => DueDiligenceRegisterBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var binding = DueDiligenceRegisterBinder.BindSnapshot(parameters.RootElement);
        var read = await reader.ReadAsync(execution.TenantId, binding.To, time.GetUtcNow(), cancellationToken);
        return DueDiligenceRegisterPdf.Render(DueDiligenceRegisterReport.Build(read));
    }
}
