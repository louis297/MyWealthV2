using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Fees.Income;

/// <summary>Fund-charges R32 (fee-income-report R45): the management fee of the managed funds of a Tenant over a period, before it is
/// valued. An expense of a fund is money the firm paid out and got back, and is in none of it.</summary>
internal sealed class ManagementFeeIncome
{
    private readonly List<FeeIncomeManagedFund> _funds = [];
    private readonly List<Row> _rows = [];
    private int _notAccrued;
    private int _incomplete;

    /// <summary>The base currencies of the funds with a figure other than 0.</summary>
    public IReadOnlyCollection<string> Currencies => _funds.Select(fund => fund.Currency).Distinct().ToList();

    public static async Task<ManagementFeeIncome> ReadAsync(
        IApplicationDbContext db, int tenantId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var income = new ManagementFeeIncome();
        var funds = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .Where(fund => fund.TenantId == tenantId)
            .Select(fund => new { fund.Id, fund.PublicId, fund.Name, fund.BaseCurrency, fund.ValuedThrough })
            .ToListAsync(cancellationToken);
        if (funds.Count == 0)
        {
            return income;
        }

        var (start, end) = (LedgerDay.End(from.AddDays(-1)), LedgerDay.End(to));
        var accrued = await db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.Kind == FundChargeKind.ManagementFee && row.Date >= from && row.Date <= to)
            .Select(row => new { row.ManagedFundId, row.Date, row.Amount, row.Complete })
            .ToListAsync(cancellationToken);
        var accruedToDate = await db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.Kind == FundChargeKind.ManagementFee && row.Date <= to)
            .GroupBy(row => row.ManagedFundId)
            .Select(group => new
            {
                FundId = group.Key,
                AtStart = group.Sum(row => row.Date < from ? row.Amount : 0m),
                AtEnd = group.Sum(row => row.Amount)
            })
            .ToDictionaryAsync(row => row.FundId, cancellationToken);

        // Fund-charges R18: the legs of the payments, a Reversal under the source of its payment too.
        var legs = await (
                from payment in db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
                join posting in db.Transactions.IgnoreQueryFilters()
                    on new { payment.TenantId, SourceKind = TransactionSourceKind.FundChargePayment, SourcePublicId = (Guid?)payment.PublicId }
                    equals new { posting.TenantId, posting.SourceKind, posting.SourcePublicId }
                join leg in db.TransactionCashLegs.IgnoreQueryFilters() on posting.Id equals leg.TransactionId
                where payment.TenantId == tenantId && payment.Kind == FundChargeKind.ManagementFee && posting.BookedAt < end
                select new { payment.ManagedFundId, posting.BookedAt, Amount = -leg.Amount })
            .ToListAsync(cancellationToken);
        var withRate = (await db.ManagementFeeRates.IgnoreQueryFilters()
                .Where(rate => rate.TenantId == tenantId && rate.EffectiveFrom <= to)
                .Select(rate => rate.ManagedFundId)
                .Distinct()
                .ToListAsync(cancellationToken))
            .ToHashSet();

        foreach (var fund in funds.OrderBy(fund => fund.Name, StringComparer.Ordinal).ThenBy(fund => fund.PublicId))
        {
            var currency = fund.BaseCurrency.Trim().ToUpperInvariant();
            var ofFund = accrued.Where(row => row.ManagedFundId == fund.Id).ToList();
            var paid = legs.Where(leg => leg.ManagedFundId == fund.Id).ToList();
            var paidInPeriod = paid.Where(leg => leg.BookedAt >= start).ToList();
            var toDate = accruedToDate.GetValueOrDefault(fund.Id);
            var entry = new FeeIncomeManagedFund(
                fund.PublicId,
                fund.Name,
                currency,
                (toDate?.AtStart ?? 0m) - paid.Where(leg => leg.BookedAt < start).Sum(leg => leg.Amount),
                ofFund.Sum(row => row.Amount),
                paidInPeriod.Sum(leg => leg.Amount),
                (toDate?.AtEnd ?? 0m) - paid.Sum(leg => leg.Amount));
            if (entry is not { PayableAtStart: 0m, Accrued: 0m, Paid: 0m, PayableAtEnd: 0m })
            {
                income._funds.Add(entry);
            }

            income._rows.AddRange(ofFund.Select(row => new Row(currency, row.Date, row.Amount, Paid: false)));
            income._rows.AddRange(paidInPeriod.Select(leg => new Row(currency, LedgerDay.Of(leg.BookedAt), leg.Amount, Paid: true)));
            income._incomplete += ofFund.Count(row => !row.Complete);
            income._notAccrued += withRate.Contains(fund.Id) && (fund.ValuedThrough is not { } through || through < to) ? 1 : 0;
        }

        return income;
    }

    /// <summary>R10: each accrual row and each leg at the line of its own day.</summary>
    public FeeIncomeManagedFunds ToRead(FoldedDayRange range) => new(
        Value(range, paid: false, FeeIncome.AccruedDecimalPlaces), Value(range, paid: true, range.DecimalPlaces), _funds, _notAccrued, _incomplete);

    private decimal? Value(FoldedDayRange range, bool paid, int decimalPlaces)
    {
        var sum = 0m;
        foreach (var row in _rows.Where(row => row.Paid == paid && row.Amount != 0m))
        {
            if (FxFold.ValueOf(row.Amount, range.LineOn(row.Day, row.Currency), decimalPlaces) is not { } value)
            {
                return null;
            }

            sum += value;
        }

        return sum;
    }

    /// <summary>A day's accrual, or what a day paid, in the base currency of its fund.</summary>
    private sealed record Row(string Currency, DateOnly Day, decimal Amount, bool Paid);
}
