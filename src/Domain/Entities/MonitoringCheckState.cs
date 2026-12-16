namespace MyWealthV2.Domain.Entities;

/// <summary>Account-monitoring R17, R19: the time through which the facts of a Tenant were checked. One row per Tenant,
/// in a table of its own so that a run does not change the row version of the Tenant.</summary>
public class MonitoringCheckState
{
    private MonitoringCheckState()
    {
    }

    public int TenantId { get; private set; }

    public DateTimeOffset CheckedThrough { get; private set; }

    public static MonitoringCheckState Create(int tenantId, DateTimeOffset checkedThrough) =>
        new() { TenantId = tenantId, CheckedThrough = checkedThrough };

    /// <summary>R17: when every Customer was written, the time the check started.</summary>
    public void Advance(DateTimeOffset startedAt) => CheckedThrough = startedAt;
}
