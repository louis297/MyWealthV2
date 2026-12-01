namespace MyWealthV2.Domain.Entities;

/// <summary>
/// One execution of the advisory fee work for one Tenant and one through date (advisory-fee-accrual R21): the trigger,
/// the person (none for the daily job), start and end, and the counts. Each accrual names the run that stored it. It
/// never changes after it ends.
/// </summary>
public class AdvisoryFeeRun : BaseAuditableEntity
{
    private AdvisoryFeeRun()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public DateOnly ThroughDate { get; private set; }

    public AdvisoryFeeRunTrigger Trigger { get; private set; }

    public int? RanByUserId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public int AccountsProcessed { get; private set; }

    public int AccountsFailed { get; private set; }

    public int DaysAccrued { get; private set; }

    public int DaysIncomplete { get; private set; }

    public static AdvisoryFeeRun Start(
        int tenantId,
        DateOnly throughDate,
        AdvisoryFeeRunTrigger trigger,
        int? ranByUserId,
        DateTimeOffset startedAt,
        Guid? publicId = null) => throw new NotImplementedException();

    public void Complete(int accountsProcessed, int accountsFailed, int daysAccrued, int daysIncomplete, DateTimeOffset completedAt) =>
        throw new NotImplementedException();
}
