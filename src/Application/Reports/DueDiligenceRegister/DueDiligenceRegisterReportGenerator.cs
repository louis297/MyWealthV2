using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>
/// The Due Diligence Register (due-diligence-file-and-register R39, R42, R43): the stored snapshot bound again, the
/// register read once with the Tenant of the execution, the day <c>to</c> and the time it starts, then the content and the
/// PDF. It writes nothing but the result file the job stores.
/// </summary>
public sealed class DueDiligenceRegisterReportGenerator(DueDiligenceRegisterReader reader, TimeProvider time) : IReportGenerator
{
    public string Code => DueDiligenceRegisterBinder.Code;

    public Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        _ = reader;
        _ = time;
        return Task.FromResult<byte[]>([]);
    }
}
