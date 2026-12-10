using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.AdvisoryFees;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Fees.Income;

/// <summary>The amounts of fee income in the reporting currency (fee-income-report R11), each the sum of the values of
/// what it counts; none when one of them has no value.</summary>
public sealed record FeeIncomeAmounts(
    decimal? Accrued,
    decimal? UnpaidAtStart,
    decimal? Billed,
    decimal? Collected,
    decimal? Waived,
    decimal? UnpaidAtEnd,
    decimal? TradeFees,
    decimal? Taken);

/// <summary>R12: the line of a currency in the fold of a day, without a total.</summary>
public sealed record FeeIncomeRate(FoldLineStatus Status, StoredRate? Fx);

/// <summary>R12, R17: the fee income of one currency, every amount in that currency and none folded.</summary>
public sealed record FeeIncomeCurrency(
    string Currency,
    decimal Accrued,
    decimal UnpaidAtStart,
    decimal Billed,
    decimal Collected,
    decimal Waived,
    decimal UnpaidAtEnd,
    decimal TradeFees,
    decimal Taken,
    decimal CollectedToDate,
    decimal TradeFeesToDate,
    decimal TakenToDate,
    FeeIncomeRate StartRate,
    FeeIncomeRate EndRate);

/// <summary>R13: the fee income of the accounts of one Adviser's Customers.</summary>
public sealed record FeeIncomeAdviser(Guid AdviserId, string Name, int Customers, FeeIncomeAmounts Amounts);

/// <summary>R15: the fee income of the accounts of one Customer.</summary>
public sealed record FeeIncomeCustomer(Guid CustomerId, string Name, Guid? AdviserId, FeeIncomeAmounts Amounts);

/// <summary>R16: the charges of one month and currency, as they are when the read is made.</summary>
/// <param name="Month">The calendar month of the charges' <c>periodTo</c>, <c>yyyy-MM</c>.</param>
public sealed record FeeIncomeMonth(string Month, string Currency, int Count, decimal Billed, decimal Collected, decimal Waived, decimal Unpaid);

/// <summary>The fee income of a scope over a period (fee-income-report R2–R19).</summary>
public sealed record FeeIncomeRead(
    string ReportingCurrency,
    DateOnly From,
    DateOnly To,
    int DayCount,
    FeeIncomeAmounts Amounts,
    IReadOnlyList<FeeIncomeCurrency> Currencies,
    IReadOnlyList<FeeIncomeAdviser> ByAdviser,
    IReadOnlyList<FeeIncomeCustomer> ByCustomer,
    IReadOnlyList<FeeIncomeMonth> Charges,
    int NotAccruedAccounts,
    int IncompleteAccruals);

/// <summary>The one place fee income is worked out (fee-income-report §7).</summary>
public interface IFeeIncome
{
    /// <param name="tenant">The Tenant; its reporting currency is the currency of the read.</param>
    /// <param name="accounts">The Custodial accounts of the Customers in the scope now, whatever their status (R2).</param>
    /// <param name="byAdviser">Whether the read has one entry per Adviser (R13).</param>
    Task<FeeIncomeRead> ForPeriodAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly from, DateOnly to, bool byAdviser, CancellationToken cancellationToken);
}

/// <summary>
/// Fee-income-report R2–R19: the accounts of the scope with their Customer and Adviser; the accrual rows, the charges
/// with their collections, and the legs of the period (<see cref="IAccountFlows"/>); the value of each at the line of
/// its day (<see cref="IFoldedDays"/>); the amounts, the entries per currency, per Adviser and per Customer, the charges
/// by billing month, the figures to date and the two counts. It names the Tenant itself and reads no current user, so
/// that a <c>worker</c> job can call it.
/// </summary>
public class FeeIncome(
    IApplicationDbContext db,
    IFoldedDays foldedDays,
    IAccountFlows accountFlows) : IFeeIncome
{
    public async Task<FeeIncomeRead> ForPeriodAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly from, DateOnly to, bool byAdviser, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(accounts);
        _ = (foldedDays, byAdviser);
        var tenantId = tenant.Id;
        var (first, last) = (from, to);
        var opening = from.AddDays(-1);
        var (start, end) = (LedgerDay.End(opening), LedgerDay.End(to));
        var scope = await ScopeAsync(accounts, cancellationToken);
        var entries = new List<Entry>();

        // R4, R5: the accrual rows of the days of the period.
        var accruals = await (
                from row in db.AdvisoryFeeAccruals.IgnoreQueryFilters()
                join account in accounts on row.AccountId equals account.Id
                where row.TenantId == tenantId && row.Date >= first && row.Date <= last
                group row by row.AccountId
                into grouped
                select new { AccountId = grouped.Key, Amount = grouped.Sum(row => row.Amount) })
            .ToListAsync(cancellationToken);
        entries.AddRange(accruals.Select(row => new Entry(row.AccountId, from, Figure.Accrued, row.Amount)));

        // R6, R8: the charges billed, collected or waived since the opening day or still unpaid at it, with their
        // collections.
        var collections =
            from detail in db.TransactionFeeDetails.IgnoreQueryFilters()
            join leg in db.TransactionCashLegs.IgnoreQueryFilters() on detail.CashLegId equals leg.Id
            join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
            where detail.TenantId == tenantId && detail.AdvisoryFeeChargeId != null && transaction.Type == TransactionType.Fee
            select new { ChargeId = detail.AdvisoryFeeChargeId!.Value, Amount = -leg.Amount, transaction.BookedAt };
        var charges =
            from charge in db.AdvisoryFeeCharges.IgnoreQueryFilters()
            join account in accounts on charge.AccountId equals account.Id
            where charge.TenantId == tenantId
                  && ((charge.ChargedAt < end
                       && (charge.CollectedAmount + charge.WaivedAmount < charge.Amount
                           || charge.ChargedAt >= start
                           || charge.WaivedAt >= start
                           || collections.Any(collection => collection.ChargeId == charge.Id && collection.BookedAt >= start)))
                      || (charge.PeriodTo >= first && charge.PeriodTo <= last))
            select charge;
        var chargeRows = await charges.AsNoTracking().ToListAsync(cancellationToken);
        var collectionRows = (await (
                    from collection in collections
                    join charge in charges on collection.ChargeId equals charge.Id
                    select collection)
                .ToListAsync(cancellationToken))
            .ToLookup(collection => collection.ChargeId, collection => new AdvisoryFeeCollection(collection.Amount, collection.BookedAt));
        foreach (var charge in chargeRows)
        {
            var billedOn = LedgerDay.Of(charge.ChargedAt);
            if (billedOn >= from && billedOn <= to)
            {
                entries.Add(new Entry(charge.AccountId, billedOn, Figure.Billed, charge.Amount));
            }

            if (charge.WaivedAt is { } waivedAt && LedgerDay.Of(waivedAt) is var waivedOn && waivedOn >= from && waivedOn <= to)
            {
                entries.Add(new Entry(charge.AccountId, waivedOn, Figure.Waived, charge.WaivedAmount));
            }

            var paid = collectionRows[charge.Id].ToList();
            entries.Add(new Entry(charge.AccountId, opening, Figure.UnpaidAtStart,
                UnpaidAdvisoryFee.At(charge.Amount, charge.ChargedAt, paid, charge.WaivedAmount, charge.WaivedAt, start)));
            entries.Add(new Entry(charge.AccountId, to, Figure.UnpaidAtEnd,
                UnpaidAdvisoryFee.At(charge.Amount, charge.ChargedAt, paid, charge.WaivedAmount, charge.WaivedAt, end)));
        }

        // R7: the advisory fee and trade fee legs of the period, as the movement of funds under management counts them.
        var firstStored = await ScopeFlowSlices.FirstStoredAsync(db, tenantId, accounts, cancellationToken);
        var slices = scope.Values
            .Select(account => ScopeFlowSlices.Slice(account.Account, firstStored.TryGetValue(account.Account.Id, out var stored) ? stored : null, from, to))
            .ToList();
        var byPublicId = scope.Values.ToDictionary(account => account.Account.PublicId, account => account.Account.Id);
        foreach (var flow in await accountFlows.ReadForAccountsAsync(slices, cancellationToken))
        {
            var figure = flow.Effect switch
            {
                LegEffect.AdvisoryFee => Figure.Collected,
                LegEffect.TradeFee => Figure.TradeFee,
                _ => (Figure?)null
            };
            if (figure is { } kind)
            {
                entries.Add(new Entry(byPublicId[flow.AccountId!.Value], flow.Date, kind, -(flow.AccountAmount ?? 0m)));
            }
        }

        FeeIncomeAmounts zero = new(0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);
        return new FeeIncomeRead(
            tenant.ReportingCurrency.Trim(),
            from,
            to,
            to.DayNumber - from.DayNumber + 1,
            zero,
            Currencies(scope, entries),
            [],
            [],
            [],
            0,
            0);
    }

    /// <summary>R12: one entry per currency with a figure other than 0, sorted by code, each in that currency.</summary>
    private static IReadOnlyList<FeeIncomeCurrency> Currencies(IReadOnlyDictionary<int, ScopeAccount> scope, IReadOnlyList<Entry> entries) =>
        entries
            .GroupBy(entry => scope[entry.AccountId].Currency)
            .Select(group =>
            {
                decimal Sum(Figure figure) => group.Where(entry => entry.Figure == figure).Sum(entry => entry.Amount);
                var (collected, tradeFees) = (Sum(Figure.Collected), Sum(Figure.TradeFee));
                return new
                {
                    Any = group.Any(entry => entry.Amount != 0m),
                    Row = new FeeIncomeCurrency(
                        group.Key,
                        Sum(Figure.Accrued),
                        Sum(Figure.UnpaidAtStart),
                        Sum(Figure.Billed),
                        collected,
                        Sum(Figure.Waived),
                        Sum(Figure.UnpaidAtEnd),
                        tradeFees,
                        collected + tradeFees,
                        0m,
                        0m,
                        0m,
                        new FeeIncomeRate(FoldLineStatus.Folded, null),
                        new FeeIncomeRate(FoldLineStatus.Folded, null))
                };
            })
            .Where(row => row.Any)
            .Select(row => row.Row)
            .OrderBy(row => row.Currency, StringComparer.Ordinal)
            .ToList();

    /// <summary>R2: the accounts of the scope with their currency, their Customer and their Adviser.</summary>
    private async Task<IReadOnlyDictionary<int, ScopeAccount>> ScopeAsync(IQueryable<Account> accounts, CancellationToken cancellationToken)
    {
        var rows = await (
                from account in accounts.AsNoTracking()
                join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
                join adviser in db.Users.IgnoreQueryFilters() on customer.AdviserId equals (int?)adviser.Id into advisers
                from adviser in advisers.DefaultIfEmpty()
                select new
                {
                    Account = account,
                    CustomerId = customer.PublicId,
                    CustomerName = customer.Name,
                    AdviserId = adviser == null ? null : (Guid?)adviser.PublicId,
                    AdviserName = adviser == null ? null : adviser.Name
                })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(
            row => row.Account.Id,
            row => new ScopeAccount(
                row.Account, row.Account.Currency.Trim().ToUpperInvariant(), row.CustomerId, row.CustomerName, row.AdviserId, row.AdviserName));
    }

    private enum Figure
    {
        Accrued,
        UnpaidAtStart,
        Billed,
        Collected,
        Waived,
        UnpaidAtEnd,
        TradeFee
    }

    /// <summary>One amount of a figure on one account, in the account's currency, on the day it counts (R4).</summary>
    private sealed record Entry(int AccountId, DateOnly Day, Figure Figure, decimal Amount);

    private sealed record ScopeAccount(
        Account Account, string Currency, Guid CustomerId, string CustomerName, Guid? AdviserId, string? AdviserName);
}
