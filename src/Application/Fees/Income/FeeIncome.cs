using System.Globalization;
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

/// <summary>R45: the management fee of one managed fund over the period, in the base currency of the fund and not rounded. What
/// was payable at the start, plus what accrued, less what was paid, is what is payable at the end.</summary>
public sealed record FeeIncomeManagedFund(
    Guid ManagedFundId, string Name, string Currency, decimal PayableAtStart, decimal Accrued, decimal Paid, decimal PayableAtEnd);

/// <summary>R11, R18, R45: the management fee of the firm's managed funds, a part of its own beside the accounts.</summary>
/// <param name="Accrued">The accrued fee in the reporting currency; none when a row of it has no value.</param>
/// <param name="Paid">The paid fee in the reporting currency; none when a leg of it has no value.</param>
/// <param name="NotAccrued">The funds with a rate that are not valued through the last day.</param>
/// <param name="IncompleteAccruals">The accrual rows of days whose value had something left out.</param>
public sealed record FeeIncomeManagedFunds(
    decimal? Accrued, decimal? Paid, IReadOnlyList<FeeIncomeManagedFund> Funds, int NotAccrued, int IncompleteAccruals)
{
    /// <summary>Of a scope that is not the whole firm: a fund is a Customer of no Adviser.</summary>
    public static readonly FeeIncomeManagedFunds None = new(0m, 0m, [], 0, 0);
}

/// <summary>The fee income of a scope over a period (fee-income-report R2–R19, R45).</summary>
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
    int IncompleteAccruals)
{
    public FeeIncomeManagedFunds ManagedFunds { get; init; } = FeeIncomeManagedFunds.None;
}

/// <summary>The one place fee income is worked out (fee-income-report §7).</summary>
public interface IFeeIncome
{
    /// <param name="tenant">The Tenant; its reporting currency is the currency of the read.</param>
    /// <param name="accounts">The Custodial accounts of the Customers in the scope now, whatever their status (R2).</param>
    /// <param name="byAdviser">Whether the scope is the whole firm: the read has one entry per Adviser (R13), and the management fee
    /// of the firm's managed funds (R45).</param>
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
        var tenantId = tenant.Id;
        var (first, last) = (from, to);
        var opening = from.AddDays(-1);
        var (start, end) = (LedgerDay.End(opening), LedgerDay.End(to));
        var scope = await ScopeAsync(accounts, cancellationToken);
        var entries = new List<Entry>();

        // R10: the fold of each day from the opening day, whose lines value every amount.
        // R45: and the management fees, whose currencies need not be those of an account.
        var managedFunds = byAdviser ? await ManagementFeeIncome.ReadAsync(db, tenantId, from, to, cancellationToken) : null;
        var range = await foldedDays.ReadAsync(tenant, accounts, opening, to, cancellationToken, managedFunds?.Currencies);
        var reporting = range.ReportingCurrency;

        // R4, R5: the accrual rows of the days of the period; those of the reporting currency added up by the database,
        // those of another currency read day by day, to be valued at the line of their day.
        var rows = db.AdvisoryFeeAccruals.IgnoreQueryFilters().Where(row => row.TenantId == tenantId && row.Date >= first && row.Date <= last);
        var accruals = await (
                from row in rows
                join account in accounts on row.AccountId equals account.Id
                where account.Currency == reporting
                group row by row.AccountId
                into grouped
                select new { AccountId = grouped.Key, Amount = grouped.Sum(row => row.Amount), Incomplete = grouped.Count(row => !row.Complete) })
            .ToListAsync(cancellationToken);
        entries.AddRange(accruals.Select(row => new Entry(row.AccountId, last, Figure.Accrued, row.Amount)));
        var accrualDays = await (
                from row in rows
                join account in accounts on row.AccountId equals account.Id
                where account.Currency != reporting
                select new { row.AccountId, row.Date, row.Amount, row.Complete })
            .ToListAsync(cancellationToken);
        entries.AddRange(accrualDays.Select(row => new Entry(row.AccountId, row.Date, Figure.Accrued, row.Amount)));

        // R18: the accrual rows of days whose value had a holding left out.
        var incompleteAccruals = accruals.Sum(row => row.Incomplete) + accrualDays.Count(row => !row.Complete);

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

        // R17: the fee legs of every day through the last one, per currency and kind, as LegEffects reads a Fee leg.
        var toDate = await (
                from leg in db.TransactionCashLegs.IgnoreQueryFilters()
                join account in accounts on leg.AccountId equals account.Id
                join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
                join fee in db.TransactionFeeDetails.IgnoreQueryFilters() on leg.Id equals fee.CashLegId
                where leg.TenantId == tenantId
                      && leg.Role == CashLegRole.Fee
                      && transaction.BookedAt < end
                      && (fee.Kind == FeeKind.Advisory || fee.Kind == FeeKind.Brokerage)
                group leg by new { account.Currency, fee.Kind }
                into grouped
                select new { grouped.Key.Currency, grouped.Key.Kind, Amount = grouped.Sum(leg => leg.Amount) })
            .ToListAsync(cancellationToken);
        var takenToDate = toDate
            .GroupBy(row => row.Currency.Trim().ToUpperInvariant())
            .ToDictionary(
                group => group.Key,
                group => new ToDate(
                    -group.Where(row => row.Kind == FeeKind.Advisory).Sum(row => row.Amount),
                    -group.Where(row => row.Kind == FeeKind.Brokerage).Sum(row => row.Amount)));

        // R18: the accounts an advisory fee run would accrue that are behind the last day.
        var notAccrued = await NotAccruedAsync(tenantId, scope, accounts, to, cancellationToken);

        // R10: each amount at the line of its own day, an accrual row with 8 decimals.
        var valued = entries
            .Select(entry => entry with
            {
                Value = entry.Amount == 0m
                    ? 0m
                    : FxFold.ValueOf(
                        entry.Amount,
                        range.LineOn(entry.Day, scope[entry.AccountId].Currency),
                        entry.Figure == Figure.Accrued ? AccruedDecimalPlaces : range.DecimalPlaces)
            })
            .ToList();

        var customers = ByCustomer(scope, valued);
        return new FeeIncomeRead(
            reporting,
            from,
            to,
            to.DayNumber - from.DayNumber + 1,
            Amounts(valued),
            Currencies(scope, valued, takenToDate, range, opening, to),
            byAdviser ? ByAdviser(scope, valued, customers) : [],
            customers,
            Months(scope, chargeRows, from, to),
            notAccrued,
            incompleteAccruals)
        {
            ManagedFunds = managedFunds?.ToRead(range) ?? FeeIncomeManagedFunds.None
        };
    }

    /// <summary>The decimal places of an accrued amount and of its value (advisory-fee-accrual R16; R10).</summary>
    internal const int AccruedDecimalPlaces = 8;

    /// <summary>R11: the sum of the values of each figure; none when one of them has no value.</summary>
    private static FeeIncomeAmounts Amounts(IReadOnlyList<Entry> entries)
    {
        decimal? Sum(Figure figure)
        {
            var sum = 0m;
            foreach (var entry in entries.Where(entry => entry.Figure == figure))
            {
                if (entry.Value is not { } value)
                {
                    return null;
                }

                sum += value;
            }

            return sum;
        }

        var (collected, tradeFees) = (Sum(Figure.Collected), Sum(Figure.TradeFee));
        return new FeeIncomeAmounts(
            Sum(Figure.Accrued),
            Sum(Figure.UnpaidAtStart),
            Sum(Figure.Billed),
            collected,
            Sum(Figure.Waived),
            Sum(Figure.UnpaidAtEnd),
            tradeFees,
            collected + tradeFees);
    }

    /// <summary>R12, R17: one entry per currency with a figure other than 0, sorted by code, each in that currency, with
    /// the fees taken to date and its line in the fold of the opening day and of the last day.</summary>
    private static IReadOnlyList<FeeIncomeCurrency> Currencies(
        IReadOnlyDictionary<int, ScopeAccount> scope,
        IReadOnlyList<Entry> entries,
        IReadOnlyDictionary<string, ToDate> takenToDate,
        FoldedDayRange range,
        DateOnly opening,
        DateOnly to) =>
        entries.Select(entry => scope[entry.AccountId].Currency)
            .Concat(takenToDate.Keys)
            .Distinct()
            .Select(currency =>
            {
                var group = entries.Where(entry => scope[entry.AccountId].Currency == currency).ToList();
                decimal Sum(Figure figure) => group.Where(entry => entry.Figure == figure).Sum(entry => entry.Amount);
                var (collected, tradeFees) = (Sum(Figure.Collected), Sum(Figure.TradeFee));
                var taken = takenToDate.GetValueOrDefault(currency) ?? new ToDate(0m, 0m);
                return new
                {
                    Any = group.Any(entry => entry.Amount != 0m) || taken.Collected != 0m || taken.TradeFees != 0m,
                    Row = new FeeIncomeCurrency(
                        currency,
                        Sum(Figure.Accrued),
                        Sum(Figure.UnpaidAtStart),
                        Sum(Figure.Billed),
                        collected,
                        Sum(Figure.Waived),
                        Sum(Figure.UnpaidAtEnd),
                        tradeFees,
                        collected + tradeFees,
                        taken.Collected,
                        taken.TradeFees,
                        taken.Collected + taken.TradeFees,
                        RateOn(range, opening, currency),
                        RateOn(range, to, currency))
                };
            })
            .Where(row => row.Any)
            .Select(row => row.Row)
            .OrderBy(row => row.Currency, StringComparer.Ordinal)
            .ToList();

    /// <summary>R16: the charges whose days end in the period, by the month of <c>periodTo</c> and the currency, as they
    /// are now, sorted by month, then currency.</summary>
    private static IReadOnlyList<FeeIncomeMonth> Months(
        IReadOnlyDictionary<int, ScopeAccount> scope, IReadOnlyList<AdvisoryFeeCharge> charges, DateOnly from, DateOnly to) =>
        charges
            .Where(charge => charge.PeriodTo >= from && charge.PeriodTo <= to)
            .GroupBy(charge => (Month: charge.PeriodTo.ToString("yyyy-MM", CultureInfo.InvariantCulture), scope[charge.AccountId].Currency))
            .Select(group => new FeeIncomeMonth(
                group.Key.Month,
                group.Key.Currency,
                group.Count(),
                group.Sum(charge => charge.Amount),
                group.Sum(charge => charge.CollectedAmount),
                group.Sum(charge => charge.WaivedAmount),
                group.Sum(charge => charge.Unpaid)))
            .OrderBy(month => month.Month, StringComparer.Ordinal)
            .ThenBy(month => month.Currency, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// R18: the accounts of the scope that an advisory fee run would accrue (Open and not closing, advisory-fee-accrual
    /// R18), whose first day is on or before <paramref name="to"/>, in a currency with a schedule in effect by then, and
    /// that are not accrued through it.
    /// </summary>
    private async Task<int> NotAccruedAsync(
        int tenantId, IReadOnlyDictionary<int, ScopeAccount> scope, IQueryable<Account> accounts, DateOnly to, CancellationToken cancellationToken)
    {
        var closing = (await (
                    from closure in db.AccountClosures.IgnoreQueryFilters()
                    join account in accounts on closure.AccountId equals account.Id
                    where closure.TenantId == tenantId && closure.Status == AccountClosureStatus.InProgress
                    select closure.AccountId)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var scheduled = (await db.AdvisoryFeeSchedules.IgnoreQueryFilters()
                .Where(schedule => schedule.TenantId == tenantId && schedule.EffectiveFrom <= to)
                .Select(schedule => schedule.Currency)
                .Distinct()
                .ToListAsync(cancellationToken))
            .Select(currency => currency.Trim().ToUpperInvariant())
            .ToHashSet();
        return scope.Values.Count(account =>
            account.Account.Status == AccountStatus.Open
            && !closing.Contains(account.Account.Id)
            && ValuationDays.FirstDay(account.Account.Created) <= to
            && scheduled.Contains(account.Currency)
            && (account.Account.AdvisoryFeeAccruedThrough is not { } through || through < to));
    }

    /// <summary>R15: one entry per Customer whose accounts have a figure other than 0, sorted by name, then id.</summary>
    private static IReadOnlyList<FeeIncomeCustomer> ByCustomer(IReadOnlyDictionary<int, ScopeAccount> scope, IReadOnlyList<Entry> entries) =>
        entries
            .GroupBy(entry => scope[entry.AccountId].CustomerId)
            .Where(group => group.Any(entry => entry.Amount != 0m))
            .Select(group =>
            {
                var account = scope[group.First().AccountId];
                return new FeeIncomeCustomer(account.CustomerId, account.CustomerName, account.AdviserId, Amounts(group.ToList()));
            })
            .OrderBy(customer => customer.Name, StringComparer.Ordinal)
            .ThenBy(customer => customer.CustomerId)
            .ToList();

    /// <summary>R13, R14: one entry per Adviser of now with a Customer in <paramref name="customers"/>, sorted by name,
    /// then id, with the amounts of the accounts of those Customers.</summary>
    private static IReadOnlyList<FeeIncomeAdviser> ByAdviser(
        IReadOnlyDictionary<int, ScopeAccount> scope, IReadOnlyList<Entry> entries, IReadOnlyList<FeeIncomeCustomer> customers)
    {
        var names = scope.Values
            .Where(account => account.AdviserId is not null)
            .GroupBy(account => account.AdviserId!.Value)
            .ToDictionary(group => group.Key, group => group.First().AdviserName!);
        return customers
            .Where(customer => customer.AdviserId is not null)
            .GroupBy(customer => customer.AdviserId!.Value)
            .Select(group =>
            {
                var theirs = group.Select(customer => customer.CustomerId).ToHashSet();
                var amounts = Amounts(entries.Where(entry => theirs.Contains(scope[entry.AccountId].CustomerId)).ToList());
                return new FeeIncomeAdviser(group.Key, names[group.Key], group.Count(), amounts);
            })
            .OrderBy(adviser => adviser.Name, StringComparer.Ordinal)
            .ThenBy(adviser => adviser.AdviserId)
            .ToList();
    }

    /// <summary>R12: the line of the currency in the fold of the day, without its total.</summary>
    private static FeeIncomeRate RateOn(FoldedDayRange range, DateOnly day, string currency)
    {
        var line = range.LineOn(day, currency);
        return new FeeIncomeRate(line.Status, line.Fx);
    }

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
    private sealed record Entry(int AccountId, DateOnly Day, Figure Figure, decimal Amount)
    {
        /// <summary>R10: the amount in the reporting currency; none when it has no value.</summary>
        public decimal? Value { get; init; }
    }

    /// <summary>R17: the advisory fees and the trade fees of one currency taken through the last day.</summary>
    private sealed record ToDate(decimal Collected, decimal TradeFees);

    private sealed record ScopeAccount(
        Account Account, string Currency, Guid CustomerId, string CustomerName, Guid? AdviserId, string? AdviserName);
}
