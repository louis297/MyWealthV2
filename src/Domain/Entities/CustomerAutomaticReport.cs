namespace MyWealthV2.Domain.Entities;

/// <summary>
/// The stored choice whether the platform makes one report for one Customer without a person naming that Customer
/// (docs/features/report-batches.md R31): on or off. With no row the default holds (<see cref="Reports.AutomaticReports"/>).
/// </summary>
public class CustomerAutomaticReport : BaseAuditableEntity
{
    private CustomerAutomaticReport()
    {
    }

    public int TenantId { get; private set; }

    public int CustomerId { get; private set; }

    public int ReportId { get; private set; }

    public bool Enabled { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public static CustomerAutomaticReport Create(int tenantId, int customerId, int reportId, bool enabled) =>
        new() { TenantId = tenantId, CustomerId = customerId, ReportId = reportId, Enabled = enabled };

    public void Set(bool enabled) => Enabled = enabled;
}
