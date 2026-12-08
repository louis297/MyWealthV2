namespace MyWealthV2.Application.Reports;

/// <summary>
/// The Customers of a report batch (docs/features/report-batches.md R7): every Customer of the Tenant, whatever their
/// status, for whom the report is on as an automatic report (R31), and who has a Custodial account expected on at least
/// one day from <c>from</c> to <c>to</c> (valuation-history R6), in the order the Customers were created. It names the
/// Tenant itself, so that a <c>worker</c> job can call it.
/// </summary>
public sealed class BatchCustomers
{
    public Task<IReadOnlyList<BatchCustomer>> ForAsync(
        int tenantId, int reportId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>A Customer of a batch: the internal id and the PublicId.</summary>
public sealed record BatchCustomer(int Id, Guid PublicId);
