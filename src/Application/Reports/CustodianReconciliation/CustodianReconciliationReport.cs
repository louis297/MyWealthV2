using MyWealthV2.Application.CustodianReconciliations;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The content of the Custodian Reconciliation Report from one stored run (docs/features/custodian-reconciliation-report.md
/// R10–R15). No I/O. The one place the words of the report are chosen.
/// </summary>
public static class CustodianReconciliationReport
{
    public const string Title = "Custodian Reconciliation Report";

    public static CustodianReconciliationContent Build(
        CustodianReconciliationDto run, string tenantName, CustodianReconciliationBinding snapshot, DateTimeOffset generatedAt) =>
        new(Title, [], null, [], "", "");
}
