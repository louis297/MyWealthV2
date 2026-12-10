using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.CustodianReconciliations;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The Custodian Reconciliation Report (docs/features/custodian-reconciliation-report.md R6–R9): the snapshot bound again
/// and its scope checked with the Tenant of the execution; the run it names, or the newest of the account when the PDF
/// is made, read as the run item of <c>GET /custodian-reconciliations/{id}</c>; the Tenant's name; then the content and
/// the PDF. An account with no run ends the execution as refused with the message of R7, and no file is written. It
/// never starts a run and writes nothing but the result file the job stores.
/// </summary>
public sealed class CustodianReconciliationReportGenerator(IApplicationDbContext db, TimeProvider time) : IReportGenerator
{
    public string Code => CustodianReconciliationBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var binding = CustodianReconciliationBinder.Bind(parameters.RootElement);
        var account = await CustodianReconciliationBinder.EnsureScopeAsync(db, execution.TenantId, binding, cancellationToken);
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
                         .SingleOrDefaultAsync(row => row.Id == execution.TenantId, cancellationToken)
                     ?? throw new InvalidOperationException("Tenant was not found.");

        // R6: the run named, or the newest of the account (in-kind-transfers R59), whatever its trigger and status.
        var runs = db.CustodianReconciliations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
            .Where(row => row.TenantId == execution.TenantId && row.SafekeepingAccountId == account.Id);
        if (binding.ReconciliationId is Guid runId)
            runs = runs.Where(row => row.PublicId == runId);

        var run = await runs.OrderByDescending(row => row.RanAt).ThenByDescending(row => row.Id).FirstOrDefaultAsync(cancellationToken)
                  ?? throw new ValidationException([
                      new ValidationFailure("safekeepingAccountId", CustodianReconciliationBinder.NoRunMessage)
                  ]);

        // R8: the fields the route gives.
        var item = await CustodianReconciliationReader.ToDtoAsync(db, run, cancellationToken);
        return CustodianReconciliationPdf.Render(CustodianReconciliationReport.Build(item, tenant.Name, binding, time.GetUtcNow()));
    }
}
