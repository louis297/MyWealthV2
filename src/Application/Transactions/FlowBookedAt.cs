using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Transactions;

/// <summary>R44: why a late record was booked at the platform time. Logged only.</summary>
public enum FlowBookingReason
{
    DayNotOpen,
    Cash,
    Holding,
    FxRate,
    CorporateAction,
    ClosedPeriod
}

/// <summary>The security leg a flow is about to post: its Instrument, its type, its signed quantity and, for a leg that
/// adds cost, that cost in the quote currency.</summary>
public sealed record FlowSecurityLeg(int InstrumentId, TransactionType Type, decimal Quantity, decimal Cost = 0m);

/// <summary>
/// The Transaction a flow is about to post (outside-date booking R4): the Account, read after its lock; the outside
/// date of the record and its PublicId for the log; the cash step on the Account for an FX rate (1 when the record is
/// in the Account's currency); the security leg, if any; and the quote currency when it differs from the Account's
/// (R21).
/// </summary>
public sealed record FlowEntry(
    Account Account,
    DateOnly OutsideDate,
    Guid RecordPublicId,
    Func<decimal, decimal> CashAt,
    FlowSecurityLeg? Security = null,
    string? QuoteCurrency = null);

/// <summary>
/// The instant a flow books at, and what the flow needs to post there. <see cref="Now"/> is the platform time, read
/// once after the Account lock, for every other time the flow stamps. On the outside date, <see cref="Holding"/> holds
/// the position at the place (a release takes its quantity and cost, R19) and <see cref="FxRate"/> the rate of that
/// day (R21).
/// </summary>
public sealed record FlowBooking(
    DateTimeOffset Now,
    DateTimeOffset BookedAt,
    bool OnOutsideDate,
    HoldingFit? Holding = null,
    decimal? FxRate = null);

/// <summary>
/// Outside-date booking R11: decides the <c>bookedAt</c> of a deposit, a payout, an order fill or an in-kind transfer
/// of a Custodial account. The caller has locked the Account row in the database transaction that posts (R9, R15).
/// Nothing is refused or held (R14): when a late record does not fit on its day, the platform time is returned.
/// </summary>
public sealed class FlowBookedAt(
    IApplicationDbContext db,
    TimeProvider time,
    IFxRate fxRates,
    ILogger<FlowBookedAt> logger)
{
    public async Task<FlowBooking> DecideAsync(FlowEntry entry, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var platform = new FlowBooking(now, now, false);
        if (!OutsideDateBooking.IsLate(entry.OutsideDate, now))
        {
            return platform;
        }

        var account = entry.Account;
        var candidate = OutsideDateBooking.Candidate(entry.OutsideDate, now, await FirstOpenDayAsync(account, now, cancellationToken));
        if (candidate is not { } at)
        {
            return Platform(FlowBookingReason.DayNotOpen);
        }

        // R21: a record in another currency than the Account's is converted at the rate of its outside date.
        var fxRate = 1m;
        if (entry.QuoteCurrency is { } quote
            && !string.Equals(quote.Trim(), account.Currency.Trim(), StringComparison.Ordinal))
        {
            try
            {
                var reading = await fxRates.GetRateDetailAsync(quote.Trim(), account.Currency.Trim(), at, cancellationToken);
                if (FxConversionPricing.IsStale(reading.AsOfDate, at))
                {
                    return Platform(FlowBookingReason.FxRate);
                }

                fxRate = reading.Rate;
            }
            catch (FxRateNotFoundException)
            {
                return Platform(FlowBookingReason.FxRate);
            }
        }

        // R16, R17: an entry that takes cash leaves no step below 0 from its own on, as booked.
        var cash = entry.CashAt(fxRate);
        if (cash < 0m)
        {
            var legs = await EntryCashCheck.ReadAsync(
                db, account.TenantId, account.Id, leaveReversedPairOut: false, cancellationToken);
            if (!OutsideDateBooking.FitsCash(legs, at, cash))
            {
                return Platform(FlowBookingReason.Cash);
            }
        }

        HoldingFit? holding = null;
        if (entry.Security is { } security)
        {
            // R19, R20: the walk of the holding with the leg in its place.
            var legs = await HoldingPositions.ReadLegsAsync(
                db, account.TenantId, account.Id, security.InstrumentId, cancellationToken);
            holding = OutsideDateBooking.FitsHolding(legs, at, security.Type, security.Quantity, security.Cost);
            if (!holding.Fits)
            {
                return Platform(FlowBookingReason.Holding);
            }

            // R29: an entitlement fixed after the candidate did not count the leg.
            var fixedLater = await db.CorporateActions.IgnoreQueryFilters().AsNoTracking().AnyAsync(
                action => action.TenantId == account.TenantId
                          && action.InstrumentId == security.InstrumentId
                          && (action.Status == CorporateActionStatus.Effective || action.Status == CorporateActionStatus.Applied)
                          && action.EffectiveAt > at,
                cancellationToken);
            if (fixedLater)
            {
                return Platform(FlowBookingReason.CorporateAction);
            }
        }

        // R30: on the dated path the close date is read under the shared lock on the Tenant row, after the Account lock.
        if (ClosedPeriod.Contains(await ClosedPeriodGuard.ReadAsync(db, account.TenantId, cancellationToken), at))
        {
            return Platform(FlowBookingReason.ClosedPeriod);
        }

        return new FlowBooking(now, at, true, holding, fxRate);

        FlowBooking Platform(FlowBookingReason reason)
        {
            logger.LogInformation(
                "Late record {RecordId} of {OutsideDate} is booked at the platform time: {Reason}.",
                entry.RecordPublicId, entry.OutsideDate, reason);
            return platform;
        }
    }

    /// <summary>R6: the first open day of the Account at <paramref name="now"/>.</summary>
    private async Task<DateOnly> FirstOpenDayAsync(Account account, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var completedAt = await db.AccountClosures.IgnoreQueryFilters().AsNoTracking()
            .Where(closure => closure.TenantId == account.TenantId
                              && closure.AccountId == account.Id
                              && closure.Status == AccountClosureStatus.Completed)
            .MaxAsync(closure => closure.CompletedAt, cancellationToken);
        return OpenDays.First(
            ValuationRules.LastFinalDay(LedgerDay.Of(now)),
            account.ValuedThrough,
            account.InterestAccruedThrough,
            account.AdvisoryFeeAccruedThrough,
            completedAt is { } completed ? LedgerDay.Of(completed) : null,
            LedgerDay.Of(account.Created));
    }
}
