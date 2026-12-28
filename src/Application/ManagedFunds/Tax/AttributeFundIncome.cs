using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax R36: the attribution step of one managed fund, taken by a valuation run after the income of the fund.</summary>
public interface IAttributeFundIncome
{
    /// <summary>Attributes every day of <paramref name="fund"/> through its income-through date for <paramref name="run"/>. A failure is
    /// returned, not thrown.</summary>
    Task<FundAttributionDays> AttributeAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken);
}

/// <summary>What <see cref="IAttributeFundIncome"/> did for one fund.</summary>
/// <param name="Stored">The fund attributions it stored.</param>
/// <param name="FailedDay">R26: the day that failed with <paramref name="Failure"/>.</param>
/// <param name="Failure">What stopped the step, if anything did.</param>
public sealed record FundAttributionDays(int Stored, DateOnly? FailedDay = null, Exception? Failure = null)
{
    public static readonly FundAttributionDays None = new(0);
}

/// <summary>
/// Fund-tax R9 to R12: shares the income of each day of one managed fund among the Accounts that held units at the end of the day
/// before. Each day is stored with its lines in its own database transaction under the lock on the fund row, which also reads the
/// attributed-through date again, so a day is never stored twice. A failure rolls that day back and stops the step. Reads ignore the
/// tenant filter and name the Tenant themselves.
/// </summary>
public class AttributeFundIncome(IApplicationDbContext db, TimeProvider time) : IAttributeFundIncome
{
    public async Task<FundAttributionDays> AttributeAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken)
    {
        var (fundId, tenantId) = (fund.Id, fund.TenantId);
        if (await FundTaxSettingsReader.Of(db, fund).SingleOrDefaultAsync(cancellationToken) is not { } settings)
        {
            return FundAttributionDays.None;
        }

        // The run has just worked out the income of the fund, so it is read again.
        var current = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, cancellationToken);
        var done = FundAttributionDays.None;
        for (var day = current.NextDayToAttribute(settings); day <= current.IncomeThrough; day = day.AddDays(1))
        {
            var stored = false;
            try
            {
                await db.ExecuteInTransactionAsync(async token =>
                {
                    // A retried transaction starts from the database, not from what the failed one left tracked.
                    db.ClearTrackedChanges();
                    stored = false;
                    await db.LockManagedFundAsync(fundId, token);
                    var locked = await db.ManagedFunds.IgnoreQueryFilters()
                        .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, token);

                    // R36: a day that another run stored in the meantime is left as it is.
                    if (locked.NextDayToAttribute(settings) != day)
                    {
                        return;
                    }

                    var income = await db.FundIncomes.IgnoreQueryFilters().AsNoTracking()
                        .SingleAsync(row => row.TenantId == tenantId && row.ManagedFundId == fundId && row.Date == day, token);
                    db.FundAttributions.Add(FundAttribution.From(income, await UnitsBeforeAsync(locked, day, token), run.Id, time.GetUtcNow()));
                    locked.MarkAttributed(settings, day);
                    await db.SaveChangesAsync(token);
                    stored = true;
                }, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                db.ClearTrackedChanges();
                return done with { FailedDay = day, Failure = exception };
            }

            done = done with { Stored = done.Stored + (stored ? 1 : 0) };
        }

        db.ClearTrackedChanges();
        return done;
    }

    /// <summary>R10: the units of each Account at the end of the day before <paramref name="day"/>.</summary>
    private async Task<IReadOnlyDictionary<int, decimal>> UnitsBeforeAsync(ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var before = day.AddDays(-1);
        var lines = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date <= before)
            .ToListAsync(cancellationToken);
        return UnitRegister.UnitsOn(lines, before);
    }
}
