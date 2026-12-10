using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The parameters of report <c>custodian-reconciliation</c> (docs/features/custodian-reconciliation-report.md R3–R5): a
/// safekeeping account and, on a request, an optional run; and their scope check.
/// </summary>
public static class CustodianReconciliationBinder
{
    public const string Code = "custodian-reconciliation";

    public const string NoRunMessage = "No custodian reconciliation has been run for this account.";

    /// <summary>R3: the parameters of a request, or a stored snapshot.</summary>
    public static CustodianReconciliationBinding Bind(JsonElement parameters) => new(Guid.Empty, null, "");

    /// <summary>R5: the parameters of a schedule, which prints the newest run and names none.</summary>
    public static CustodianReconciliationBinding BindSchedule(JsonElement parameters) => throw new NotImplementedException();

    /// <summary>
    /// R4: the safekeeping account is the Tenant's, active or not, and the run, when named, is one of it; else 404.
    /// </summary>
    public static Task<SafekeepingAccount> EnsureScopeAsync(
        IApplicationDbContext db,
        int tenantId,
        CustodianReconciliationBinding binding,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>The bound parameters of the report and the snapshot an execution stores.</summary>
public sealed record CustodianReconciliationBinding(Guid SafekeepingAccountId, Guid? ReconciliationId, string SnapshotJson);
