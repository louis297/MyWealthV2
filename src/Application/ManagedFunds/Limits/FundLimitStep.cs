using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>Fund-limits R13: the limit step of one managed fund, the last one a valuation run takes for it.</summary>
public interface ICheckFundLimits
{
    /// <summary>Stores the check of every day of <paramref name="fund"/> through the last day it is dealt for, with what the check does to the
    /// breaches of the fund, for <paramref name="run"/>. A failure is returned, not thrown.</summary>
    Task<FundLimitDays> CheckAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken);
}

/// <summary>What <see cref="ICheckFundLimits"/> did for one fund.</summary>
/// <param name="Checks">The checks it stored.</param>
/// <param name="Opened">The breaches that they opened.</param>
/// <param name="Ended">The breaches that they ended.</param>
/// <param name="FailedDay">The day that failed with <paramref name="Failure"/>.</param>
/// <param name="Failure">What stopped the step, if anything did.</param>
public sealed record FundLimitDays(int Checks, int Opened = 0, int Ended = 0, DateOnly? FailedDay = null, Exception? Failure = null)
{
    public static readonly FundLimitDays None = new(0);
}

/// <summary>
/// Fund-limits R8 to R16: checks the limits of one managed fund for each day in order. Each day is stored with its lines and its breaches in
/// its own database transaction under the lock on the fund row, which also reads the limits-checked-through date again, so a day is never
/// stored twice. A failure rolls that day back and stops the step; the next run starts there. It stops nothing else (R14). Reads ignore the
/// tenant filter and name the Tenant themselves.
/// </summary>
public class FundLimitStep(IApplicationDbContext db, ICurrencyCatalog currencies, TimeProvider time) : ICheckFundLimits
{
    private readonly FundLimitCheckReader _reader = new(db, currencies);

    public async Task<FundLimitDays> CheckAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken)
    {
        var (fundId, tenantId) = (fund.Id, fund.TenantId);

        // The run has just dealt the fund, so it is read again. A fund with no unit has no day that is dealt.
        var current = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, cancellationToken);
        var done = FundLimitDays.None;
        for (var day = current.NextDayToCheckLimits; day <= current.DealtThrough; day = day.AddDays(1))
        {
            FundLimitBreachChanges? changes = null;
            try
            {
                await db.ExecuteInTransactionAsync(async token =>
                {
                    // A retried transaction starts from the database, not from what the failed one left tracked.
                    db.ClearTrackedChanges();
                    changes = null;
                    await db.LockManagedFundAsync(fundId, token);
                    var locked = await db.ManagedFunds.IgnoreQueryFilters()
                        .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, token);

                    // R13: a day that another run stored in the meantime is left as it is.
                    if (locked.NextDayToCheckLimits != day)
                    {
                        return;
                    }

                    var now = time.GetUtcNow();
                    var (check, netAssetValue) = await _reader.ReadAsync(locked, day, run.Id, now, token);
                    var open = await db.FundLimitBreaches.IgnoreQueryFilters()
                        .Where(row => row.TenantId == tenantId && row.ManagedFundId == fundId
                                      && row.Source == LimitBreachSource.Measured && row.Status == LimitBreachStatus.Open)
                        .ToListAsync(token);
                    var followed = FundLimitBreach.Follow(check, open, netAssetValue, now);
                    db.FundLimitChecks.Add(check);
                    db.FundLimitBreaches.AddRange(followed.Opened);
                    locked.MarkLimitsChecked(day);
                    await db.SaveChangesAsync(token);
                    changes = followed;
                }, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                db.ClearTrackedChanges();
                return done with { FailedDay = day, Failure = exception };
            }

            if (changes is not null)
            {
                done = done with
                {
                    Checks = done.Checks + 1, Opened = done.Opened + changes.Opened.Count, Ended = done.Ended + changes.Ended.Count
                };
            }
        }

        db.ClearTrackedChanges();
        return done;
    }
}
