using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// The advisory fee one Custodial account earned on one UTC day (advisory-fee-accrual R13–R16): the stored valuation it
/// read, that valuation's total and mark, the schedule, the effective annual rate and the amount (8 decimals). Written
/// once and never changed.
/// </summary>
public class AdvisoryFeeAccrual
{
    private AdvisoryFeeAccrual()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int AccountId { get; private set; }

    public DateOnly Date { get; private set; }

    public long StoredValuationId { get; private set; }

    public decimal Value { get; private set; }

    public bool Complete { get; private set; }

    public int AdvisoryFeeScheduleId { get; private set; }

    public decimal EffectiveRatePercent { get; private set; }

    public decimal Amount { get; private set; }

    public int AdvisoryFeeRunId { get; private set; }

    public DateTimeOffset AccruedAt { get; private set; }

    public static AdvisoryFeeAccrual? From(
        Account account, StoredValuation valuation, AdvisoryFeeSchedule schedule, int runId, DateTimeOffset at) =>
        throw new NotImplementedException();
}
