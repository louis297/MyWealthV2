using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Valuations;

/// <summary>
/// Fund valuation R5 to R21: one managed fund through a date. Each day after the valued-through date, or from the start
/// day, is worked out from the stored valuations of the fund's accounts of that day and stored in its own database
/// transaction under the lock on the fund row, which also reads the valued-through date again, so a day is never stored
/// twice. When an account that is expected on the day has no stored valuation of it, the fund waits there. The charges of the
/// day are accrued in the same transaction, on the assets of the day and before its totals (fund-charges R12). For a fund with a
/// unit it also settles the price of the day (fund-units R34), and the fund also waits while the price of the day
/// before is held (fund-units R35). The instructions of the day are dealt right after that transaction, before the next day is
/// taken (fund-dealing R13). A failure rolls that day back and stops the fund. Reads ignore the tenant filter and name
/// the Tenant themselves.
/// </summary>
public class StoreFundValuations(
    IApplicationDbContext db, IFxRate fxRates, ICurrencyCatalog currencies, IPriceFundDay pricing, IDealFundDay dealing, TimeProvider time)
    : IStoreFundValuations
{
    public async Task<StoredFundDays> ValueThroughAsync(
        ManagedFund fund, DateOnly throughDate, ValuationRun run, CancellationToken cancellationToken)
    {
        var (fundId, tenantId) = (fund.Id, fund.TenantId);
        var first = NextDay(fund);
        if (first > throughDate && !fund.WaitsForDealing)
        {
            return StoredFundDays.None;
        }

        // What the days stored so far add up to.
        var done = new StoredFundDays(true, 0, 0);
        var day = first;
        while (true)
        {
            // Fund-dealing R13: what was dealt at the price of a day counts in the next one, so it is dealt first.
            var dealt = await dealing.DealAsync(tenantId, fundId, run.Id, cancellationToken);
            done = done with
            {
                InstructionsDealt = done.InstructionsDealt + dealt.Dealt,
                InstructionsRejected = done.InstructionsRejected + dealt.Rejected,
                PricingErrorsApplied = done.PricingErrorsApplied + dealt.PricingErrorsApplied,
                TaxLinesApplied = done.TaxLinesApplied + dealt.TaxLinesApplied
            };
            if (dealt.Failure is not null)
            {
                return done with { FailedDay = dealt.FailedDay, Failure = dealt.Failure };
            }

            if (day > throughDate)
            {
                break;
            }

            FundValuation? stored = null;
            UnitPrice? price = null;
            var waits = false;
            var priceIsHeld = false;
            var again = false;
            try
            {
                // Fund-units R18: the register check has a SNAPSHOT transaction of its own, so it is read just before the day.
                var registerDiffers = await pricing.RegisterDiffersAsync(tenantId, fundId, day, cancellationToken);
                await db.ExecuteInTransactionAsync(async token =>
                {
                    // A retried transaction starts from the database, not from what the failed one left tracked.
                    db.ClearTrackedChanges();
                    stored = null;
                    price = null;
                    waits = false;
                    priceIsHeld = false;
                    again = false;
                    await db.LockManagedFundAsync(fundId, token);
                    var locked = await db.ManagedFunds.IgnoreQueryFilters()
                        .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, token);

                    // R17: only the day after the valued-through date; a day already stored is left as it is.
                    if (NextDay(locked) != day)
                    {
                        return;
                    }

                    // Another run settled the price of the day before in the meantime: it is dealt first.
                    if (locked.WaitsForDealing)
                    {
                        again = true;
                        return;
                    }

                    // Fund-units R35: the value of a day counts what was dealt at the price of the day before.
                    if (locked.WaitsForPrice)
                    {
                        waits = true;
                        priceIsHeld = true;
                        return;
                    }

                    if (await StoredValuationsAsync(locked, day, token) is not { } valuations)
                    {
                        waits = true;
                        return;
                    }

                    // The units were set up after the check was read: the day is taken again, with the check.
                    if (registerDiffers is null && await pricing.IsPricingDayAsync(locked, day, token))
                    {
                        again = true;
                        return;
                    }

                    var builder = await FundDayLines.OfAsync(db, fxRates, currencies, locked, day, token);
                    List<FundValuationLine> lines =
                    [
                        .. await builder.OfAccountsAsync(valuations, token),
                        .. await builder.OfDividendsAsync(token),
                        .. await builder.OfSettlementsAsync(token),
                        .. await builder.OfPricingErrorsAsync(token),
                        .. await builder.OfTaxAsync(token)
                    ];

                    var charges = await AccrueFundCharges.ReadAsync(
                        db, locked, day, FundValuation.AssetsOf(lines), builder.DecimalPlaces, token);
                    lines.AddRange(charges.Lines);

                    var at = time.GetUtcNow();
                    var row = FundValuation.From(locked, day, lines, run.Id, at);
                    db.FundValuations.Add(row);
                    locked.MarkValued(day);
                    await db.SaveChangesAsync(token);

                    // Each row names the fund valuation, which has its id now.
                    db.FundChargeAccruals.AddRange(charges.Rows(row, at));
                    await db.SaveChangesAsync(token);
                    if (locked.HasUnit)
                    {
                        price = await pricing.PriceAsync(locked, row, registerDiffers ?? false, at, token);
                    }

                    stored = row;
                }, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                db.ClearTrackedChanges();
                return done with { FailedDay = day, Failure = exception };
            }

            if (waits)
            {
                db.ClearTrackedChanges();
                return done with { WaitsAt = day, PriceIsHeld = priceIsHeld };
            }

            if (again)
            {
                continue;
            }

            if (stored is not null)
            {
                done = done with
                {
                    Valued = done.Valued + 1,
                    Incomplete = done.Incomplete + (stored.Complete ? 0 : 1),
                    PricesPublished = done.PricesPublished + (price?.Status == UnitPriceStatus.Published ? 1 : 0),
                    PricesHeld = done.PricesHeld + (price?.Status == UnitPriceStatus.Held ? 1 : 0)
                };
            }

            day = day.AddDays(1);
        }

        db.ClearTrackedChanges();
        return done;
    }

    /// <summary>R5, R6: the day after the valued-through date, or the start day.</summary>
    private static DateOnly NextDay(ManagedFund fund) => fund.ValuedThrough?.AddDays(1) ?? fund.StartDate;

    /// <summary>R7, R8, R16: the stored valuation of <paramref name="day"/> of each account that is expected on it, by
    /// account; none when one of them has no stored valuation yet.</summary>
    private async Task<List<StoredValuation>?> StoredValuationsAsync(ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var expected = (await FundDayLines.ExpectedAccountsAsync(db, fund, day, cancellationToken)).Select(account => account.Id).ToList();
        var valuations = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && expected.Contains(row.AccountId) && row.Date == day)
            .OrderBy(row => row.AccountId)
            .ToListAsync(cancellationToken);
        return valuations.Count == expected.Count ? valuations : null;
    }
}
