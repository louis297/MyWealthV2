namespace MyWealthV2.Domain.Entities;

/// <summary>Due-diligence-review R19, R22: when the platform last checked a record. One row per record, in a table of
/// its own so that a check does not change the row version of the record.</summary>
public class DueDiligenceReviewCheck
{
    private DueDiligenceReviewCheck()
    {
    }

    public int RecordId { get; private set; }

    public int TenantId { get; private set; }

    public DateTimeOffset CheckedAt { get; private set; }

    public static DueDiligenceReviewCheck Start(int tenantId, int recordId, DateTimeOffset at) =>
        new() { TenantId = tenantId, RecordId = recordId, CheckedAt = at };

    public void Checked(DateTimeOffset at) => CheckedAt = at;
}
