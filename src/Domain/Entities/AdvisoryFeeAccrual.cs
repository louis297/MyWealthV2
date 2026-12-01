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

    /// <summary>Advisory-fee-collection R4, R5: the charge that billed the row, once; null until then.</summary>
    public int? AdvisoryFeeChargeId { get; private set; }

    /// <summary>Advisory-fee-collection R4, R5: the row is billed by <paramref name="charge"/>, a charge of its own
    /// account whose period holds its day; once.</summary>
    public void MarkBilled(AdvisoryFeeCharge charge)
    {
        ArgumentNullException.ThrowIfNull(charge);
        if (AdvisoryFeeChargeId is not null)
        {
            throw new DomainException("An accrual row is billed once.");
        }

        if (charge.TenantId != TenantId || charge.AccountId != AccountId || Date < charge.PeriodFrom || Date > charge.PeriodTo)
        {
            throw new DomainException("An accrual row is billed by a charge of its own account whose period holds its day.");
        }

        AdvisoryFeeChargeId = charge.Id;
    }

    /// <summary>R14–R16: the accrual of <paramref name="account"/> for the day of <paramref name="valuation"/>, its stored
    /// valuation, at <paramref name="schedule"/>, the schedule that applies to the day, stored by the run
    /// <paramref name="runId"/>. None when the day accrues 0. The only way to build one.</summary>
    public static AdvisoryFeeAccrual? From(
        Account account, StoredValuation valuation, AdvisoryFeeSchedule schedule, int runId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(valuation);
        ArgumentNullException.ThrowIfNull(schedule);
        if (account.CustodyMode != CustodyMode.Custodial)
        {
            throw new DomainException("Only a Custodial account is accrued an advisory fee.");
        }

        if (valuation.TenantId != account.TenantId || valuation.AccountId != account.Id || valuation.Currency != account.Currency)
        {
            throw new DomainException("An advisory fee accrual reads the stored valuation of its own account.");
        }

        if (schedule.TenantId != account.TenantId || schedule.Currency != account.Currency || schedule.EffectiveFrom > valuation.Date)
        {
            throw new DomainException("An advisory fee accrual uses a schedule of its Tenant and currency in effect on its day.");
        }

        var day = schedule.AccrualFor(valuation.Total);
        if (day.Amount <= 0m)
        {
            return null;
        }

        return new AdvisoryFeeAccrual
        {
            TenantId = account.TenantId,
            AccountId = account.Id,
            Date = valuation.Date,
            StoredValuationId = valuation.Id,
            Value = valuation.Total,
            Complete = valuation.Complete,
            AdvisoryFeeScheduleId = schedule.Id,
            EffectiveRatePercent = day.EffectiveRatePercent,
            Amount = day.Amount,
            AdvisoryFeeRunId = runId,
            AccruedAt = at
        };
    }
}
