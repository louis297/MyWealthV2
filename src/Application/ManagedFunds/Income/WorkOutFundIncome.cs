using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R22, R26: the income of one managed fund, worked out by a valuation run after the days, the dealing and the
/// payment of the fund.</summary>
public interface IWorkOutFundIncome
{
    /// <summary>Works out every day of income of <paramref name="fund"/> through its valued-through date for
    /// <paramref name="run"/>. A failure is returned, not thrown.</summary>
    Task<FundIncomeDays> WorkOutAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken);
}

/// <summary>What <see cref="IWorkOutFundIncome"/> did for one fund.</summary>
/// <param name="Stored">The fund incomes it stored.</param>
/// <param name="Incomplete">Of those, the ones that are not complete (R20).</param>
/// <param name="WaitsAt">R21: the day at which the income waits, for the Instruments of <paramref name="WaitsFor"/>.</param>
/// <param name="WaitsFor">The PublicIds of the Instruments that nobody has classified.</param>
/// <param name="FailedDay">R25: the day that failed with <paramref name="Failure"/>.</param>
/// <param name="Failure">What stopped the income of the fund, if anything did.</param>
public sealed record FundIncomeDays(
    int Stored,
    int Incomplete,
    DateOnly? WaitsAt = null,
    IReadOnlyList<Guid>? WaitsFor = null,
    DateOnly? FailedDay = null,
    Exception? Failure = null)
{
    public static readonly FundIncomeDays None = new(0, 0);
}

/// <summary>
/// Fund-income R7 to R25: the income of one managed fund for each day from the day of its tax settings, or the day after its
/// income-through date, through its valued-through date. Each day is worked out from stored rows and stored with its lines in its
/// own database transaction under the lock on the fund row, which also reads the income-through date again, so a day is never stored
/// twice. When an Instrument of a day is not classified for its tax year, the income waits there and nothing else does. A failure
/// rolls that day back and stops the income of the fund. Reads ignore the tenant filter and name the Tenant themselves.
/// </summary>
public class WorkOutFundIncome(IApplicationDbContext db, IFxRate fxRates, TimeProvider time) : IWorkOutFundIncome
{
    public async Task<FundIncomeDays> WorkOutAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken)
    {
        var (fundId, tenantId) = (fund.Id, fund.TenantId);
        if (await FundTaxSettingsReader.Of(db, fund).SingleOrDefaultAsync(cancellationToken) is not { } settings)
        {
            return FundIncomeDays.None;
        }

        // The run has just stored days of the fund, so it is read again.
        var current = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, cancellationToken);
        var done = FundIncomeDays.None;
        for (var day = current.NextDayOfIncome(settings); day <= current.ValuedThrough && settings.IsTaxedOn(day); day = day.AddDays(1))
        {
            FundIncome? stored = null;
            List<Guid> waitsFor = [];
            try
            {
                await db.ExecuteInTransactionAsync(async token =>
                {
                    // A retried transaction starts from the database, not from what the failed one left tracked.
                    db.ClearTrackedChanges();
                    stored = null;
                    waitsFor = [];
                    await db.LockManagedFundAsync(fundId, token);
                    var locked = await db.ManagedFunds.IgnoreQueryFilters()
                        .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, token);

                    // R22: a day that another run stored in the meantime is left as it is.
                    if (locked.NextDayOfIncome(settings) != day)
                    {
                        return;
                    }

                    var sources = await FundIncomeSources.ReadAsync(db, locked, settings, day, token);
                    waitsFor = [.. sources.Unclassified.Select(row => row.PublicId)];
                    if (waitsFor.Count > 0)
                    {
                        return;
                    }

                    if (sources.Before is null && day > locked.StartDate)
                    {
                        throw new InvalidOperationException($"The managed fund has no fund valuation of the day before {day:yyyy-MM-dd}.");
                    }

                    var rates = await FundDayRates.OfAsync(db, fxRates, locked, day, token);
                    var income = FundIncome.From(sources.Valuation, await LinesAsync(sources, rates, token), run.Id, time.GetUtcNow());
                    db.FundIncomes.Add(income);
                    locked.MarkIncomeWorkedOut(settings, day);
                    await db.SaveChangesAsync(token);
                    stored = income;
                }, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                db.ClearTrackedChanges();
                return done with { FailedDay = day, Failure = exception };
            }

            if (waitsFor.Count > 0)
            {
                db.ClearTrackedChanges();
                return done with { WaitsAt = day, WaitsFor = waitsFor };
            }

            if (stored is not null)
            {
                done = done with { Stored = done.Stored + 1, Incomplete = done.Incomplete + (stored.Complete ? 0 : 1) };
            }
        }

        db.ClearTrackedChanges();
        return done;
    }

    /// <summary>R10 to R17: the lines of the day. A holding is folded at the rate row that the fund valuation of the day before stored,
    /// and everything else at the row of the day.</summary>
    private static async Task<List<FundIncomeLine>> LinesAsync(FundIncomeSources sources, FundDayRates rates, CancellationToken cancellationToken)
    {
        async Task<FundIncomeRate> RateAsync(string currency) =>
            new(currency, await rates.ReadAsync(currency, cancellationToken), sources.Valuation.Date);

        var lines = sources.Holdings
            .Select(row => FundIncomeLine.ForHolding(row.Account, row.Valuation, row.Holding, sources.TreatmentOf(row.Holding.InstrumentId)))
            .OfType<FundIncomeLine>()
            .ToList();
        foreach (var row in sources.Dividends)
        {
            lines.Add(FundIncomeLine.ForDividend(
                row.Entitlement, row.Dividend, sources.TreatmentOf(row.Dividend.InstrumentId), await RateAsync(row.Currency)));
        }

        foreach (var row in sources.Transactions)
        {
            var rate = await RateAsync(row.CashLegs.Single(leg => leg.Role == CashLegRole.Principal).Currency);
            lines.Add(row.Type == TransactionType.Interest
                ? FundIncomeLine.ForInterest(row, rate)
                : FundIncomeLine.ForDisposal(row, sources.TreatmentOf(row.SecurityLegs.Single().InstrumentId), rate));
        }

        lines.AddRange(sources.Charges.Select(FundIncomeLine.ForCharge));
        return lines;
    }
}
