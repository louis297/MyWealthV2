namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The PDF of a Custodian Reconciliation Report (docs/features/custodian-reconciliation-report.md §4.4): A4 landscape with
/// margins of 30 points, with the layout of the Funds Under Management Report. Layout only: every word comes from
/// <see cref="CustodianReconciliationReport.Build"/>.
/// </summary>
public static class CustodianReconciliationPdf
{
    public static byte[] Render(CustodianReconciliationContent content) => throw new NotImplementedException();
}
