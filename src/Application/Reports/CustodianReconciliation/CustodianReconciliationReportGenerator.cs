using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The Custodian Reconciliation Report (docs/features/custodian-reconciliation-report.md R6–R9): the run named by the
/// snapshot or the newest of the account when the PDF is made, read as the run item of the route, then the content and
/// the PDF. It never starts a run.
/// </summary>
public sealed class CustodianReconciliationReportGenerator(IApplicationDbContext db, TimeProvider time) : IReportGenerator
{
    public string Code => CustodianReconciliationBinder.Code;

    public Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    private (IApplicationDbContext, TimeProvider) Dependencies => (db, time);
}
