namespace MyWealthV2.Domain.Entities;

/// <summary>
/// One execution of the advisory fee work for one Tenant and one through date (advisory-fee-accrual R21): the trigger,
/// the person (none for the daily job), the Account of a closure run, start and end, and the counts. Each accrual names the run that stored it. It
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

    /// <summary>Advisory-fee-at-closure R6: the Account of a run with trigger <c>AccountClosure</c>; none on any other.</summary>
    public int? AccountId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public int AccountsProcessed { get; private set; }

    public int AccountsFailed { get; private set; }

    public int DaysAccrued { get; private set; }

    public int DaysIncomplete { get; private set; }

    /// <summary>Advisory-fee-collection R23: the charges the run wrote.</summary>
    public int ChargesCreated { get; private set; }

    /// <summary>Advisory-fee-collection R23: the <c>Fee</c> Transactions the run posted.</summary>
    public int CollectionsPosted { get; private set; }

    public static AdvisoryFeeRun Start(
        int tenantId,
        DateOnly throughDate,
        AdvisoryFeeRunTrigger trigger,
        int? ranByUserId,
        DateTimeOffset startedAt,
        Guid? publicId = null,
        int? accountId = null)
    {
        if (!Enum.IsDefined(trigger))
        {
            throw new DomainException("Unknown advisory fee run trigger.");
        }

        if ((trigger == AdvisoryFeeRunTrigger.Scheduled) != (ranByUserId is null))
        {
            throw new DomainException("A scheduled run has no person; a manual run names the person who started it.");
        }

        // Advisory-fee-at-closure R6: the fee step of a closure names its Account; no other run does.
        if ((trigger == AdvisoryFeeRunTrigger.AccountClosure) != (accountId is not null))
        {
            throw new DomainException("A closure run names its account; no other advisory fee run does.");
        }

        return new AdvisoryFeeRun
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            ThroughDate = throughDate,
            Trigger = trigger,
            RanByUserId = ranByUserId,
            AccountId = accountId,
            StartedAt = startedAt
        };
    }

    /// <summary>R21: the run ended with these counts; once.</summary>
    public void Complete(
        int accountsProcessed,
        int accountsFailed,
        int daysAccrued,
        int daysIncomplete,
        DateTimeOffset completedAt,
        int chargesCreated = 0,
        int collectionsPosted = 0)
    {
        if (CompletedAt is not null)
        {
            throw new DomainException("An advisory fee run ends once.");
        }

        if (accountsProcessed < 0 || accountsFailed < 0 || daysAccrued < 0 || daysIncomplete < 0
            || accountsFailed > accountsProcessed || daysIncomplete > daysAccrued
            || chargesCreated < 0 || collectionsPosted < 0)
        {
            throw new DomainException("The counts of an advisory fee run are not valid.");
        }

        AccountsProcessed = accountsProcessed;
        AccountsFailed = accountsFailed;
        DaysAccrued = daysAccrued;
        DaysIncomplete = daysIncomplete;
        ChargesCreated = chargesCreated;
        CollectionsPosted = collectionsPosted;
        CompletedAt = completedAt;
    }
}
