using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.NetWorth;

/// <summary>The opening or the closing day of a movement (funds-under-management-report R4): the day of the series for
/// the scope, and the number of Customers with an account expected on it.</summary>
public sealed record MovementEnd(FoldedDay Day, int Customers);

/// <summary>The amounts of a period in the reporting currency (R10, R11), each a positive sum, none when a leg it holds
/// has no value or, for the result, when an end is not complete.</summary>
public sealed record MovementAmounts(
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? NetFlow,
    decimal? WithholdingTax,
    decimal? AdvisoryFees,
    decimal? TradeFees,
    decimal? Fees,
    decimal? Income,
    decimal? ForeignTax,
    decimal? Gain,
    decimal? GainBeforeAdvisoryFees);

/// <summary>R14: the movement of one currency, every figure in that currency and none folded.</summary>
public sealed record MovementCurrency(
    string Currency,
    decimal StartTotal,
    decimal EndTotal,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal Internal,
    decimal? AdvisoryFees,
    decimal? Gain,
    decimal? GainBeforeAdvisoryFees);

/// <summary>R15: an end of the movement of one Adviser's Customers.</summary>
public sealed record MovementAdviserEnd(decimal Total, bool Complete, int Customers, int Accounts);

/// <summary>R15: the movement of the accounts of one Adviser's Customers.</summary>
public sealed record MovementAdviser(Guid AdviserId, string Name, MovementAdviserEnd Start, MovementAdviserEnd End, MovementAmounts Amounts);

/// <summary>R17: one payment in or out, a single leg with its Customer and its Transaction.</summary>
public sealed record MovementFlow(
    DateOnly Date,
    DateTimeOffset BookedAt,
    Guid TransactionId,
    TransactionType Type,
    Guid CustomerId,
    string CustomerName,
    Guid AccountId,
    string AccountName,
    Guid? AdviserId,
    string Currency,
    decimal? Amount,
    decimal Value,
    Guid? InstrumentId,
    decimal? Quantity);

/// <summary>R17: the ten largest payments each way, and the number of payments with no value.</summary>
public sealed record MovementLargestFlows(IReadOnlyList<MovementFlow> In, IReadOnlyList<MovementFlow> Out, int NotValued);

/// <summary>R18: a day of the series for the scope with what was paid in, paid out and taken as advisory fees on it,
/// and the start value plus the net money in through it.</summary>
public sealed record MovementDay(FoldedDay Day, decimal? MoneyIn, decimal? MoneyOut, decimal? AdvisoryFees, decimal? Contributed);

/// <summary>The movement of funds under management of a scope over a period (funds-under-management-report R2–R19).</summary>
public sealed record FundsUnderManagementMovementRead(
    string ReportingCurrency,
    DateOnly From,
    DateOnly To,
    int DayCount,
    MovementEnd Start,
    MovementEnd End,
    MovementAmounts Amounts,
    IReadOnlyList<MovementCurrency> Currencies,
    IReadOnlyList<MovementAdviser> ByAdviser,
    MovementLargestFlows LargestFlows,
    IReadOnlyList<MovementDay> Days);

/// <summary>The one place the movement of funds under management is worked out (funds-under-management-report §7).</summary>
public interface IFundsUnderManagementMovement
{
    /// <param name="tenant">The Tenant; its reporting currency is the currency of the read.</param>
    /// <param name="accounts">The Custodial accounts of the Customers in the scope now, whatever their status (R2).</param>
    /// <param name="byAdviser">Whether the read has one entry per Adviser (R15).</param>
    Task<FundsUnderManagementMovementRead> ForPeriodAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly from, DateOnly to, bool byAdviser, CancellationToken cancellationToken);
}

/// <summary>
/// Funds-under-management-report R2–R19: the accounts of the scope with their Customer and Adviser; the folded days from
/// the opening day (<see cref="IFoldedDays"/>); the legs of the set (<see cref="IAccountFlows"/>), what each is to the
/// scope (<see cref="InternalMovements"/>) and its value in the reporting currency; the amounts and the days; the
/// entries per currency and per Adviser; the largest payments. It names the Tenant itself and reads no current user, so
/// that a <c>worker</c> job can call it.
/// </summary>
public class FundsUnderManagementMovement(
    IApplicationDbContext db,
    IFoldedDays foldedDays,
    IAccountFlows accountFlows) : IFundsUnderManagementMovement
{
    public async Task<FundsUnderManagementMovementRead> ForPeriodAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly from, DateOnly to, bool byAdviser, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(accounts);
        var opening = from.AddDays(-1);
        var scope = await ScopeAsync(tenant.Id, accounts, cancellationToken);

        // R4, R5: the opening day, every day of the period and the closing day, as the series for the scope.
        var range = await foldedDays.ReadAsync(tenant, accounts, opening, to, cancellationToken);
        var start = new MovementEnd(range[opening], scope.CustomersOn(opening));
        var end = new MovementEnd(range[to], scope.CustomersOn(to));

        // R6–R9: the legs of the period, what each is to the scope and its value in the reporting currency.
        var legs = await accountFlows.ReadForAccountsAsync(scope.Slices(from, to), cancellationToken);
        var flows = InternalMovements.Mark(legs
            .Select(leg => leg with { Amount = FxFold.ValueOf(leg.AccountAmount, range.LineOn(leg.Date, leg.Currency!), range.DecimalPlaces) })
            .ToList());

        // R10, R11, R18: the sums of the period and of each day, as for the performance of a Customer, with no return.
        var days = range.Days.Where(day => day.Date >= from).ToList();
        var result = AccountReturn.Compute(
            start.Day.Total,
            start.Day.Complete,
            days.Select(day => new ReturnDay(day.Date, day.Total, day.Complete)).ToList(),
            flows);

        return new FundsUnderManagementMovementRead(
            range.ReportingCurrency,
            from,
            to,
            to.DayNumber - from.DayNumber + 1,
            start,
            end,
            Amounts(result.Amounts),
            Currencies(start.Day, end.Day, flows),
            byAdviser ? await ByAdviserAsync(tenant, accounts, scope, flows, opening, to, cancellationToken) : [],
            LargestFlows(scope, flows),
            days.Zip(result.Days, (day, walked) => new MovementDay(day, walked.MoneyIn, walked.MoneyOut, walked.AdvisoryFee, walked.Contributed))
                .ToList());
    }

    /// <summary>R17: the ten legs that are payments in with the greatest value, the ten out, and how many have no value.</summary>
    private static MovementLargestFlows LargestFlows(Scope scope, IReadOnlyList<ReturnFlow> flows)
    {
        const int Listed = 10;
        var byAccount = scope.Accounts.ToDictionary(account => account.Account.PublicId);
        var payments = flows.Where(flow => flow.Effect == LegEffect.Flow).ToList();
        var valued = payments
            .Where(flow => flow.Amount is not null)
            .Select(flow =>
            {
                var account = byAccount[flow.AccountId!.Value];
                return new MovementFlow(
                    flow.Date,
                    flow.BookedAt,
                    flow.TransactionId,
                    flow.Type,
                    account.Customer.PublicId,
                    account.Customer.Name,
                    account.Account.PublicId,
                    account.Account.Name,
                    account.Customer.AdviserPublicId,
                    flow.Currency!,
                    flow.AccountAmount,
                    flow.Amount!.Value,
                    flow.InstrumentId,
                    flow.Quantity);
            })
            .ToList();
        IReadOnlyList<MovementFlow> Largest(IEnumerable<MovementFlow> side) => side
            .OrderByDescending(flow => Math.Abs(flow.Value))
            .ThenBy(flow => flow.BookedAt)
            .ThenBy(flow => flow.TransactionId)
            .Take(Listed)
            .ToList();

        return new MovementLargestFlows(
            Largest(valued.Where(flow => flow.Value > 0m)),
            Largest(valued.Where(flow => flow.Value < 0m)),
            payments.Count(flow => flow.Amount is null));
    }

    /// <summary>
    /// R14: one entry per currency with a stored total at either end or a leg in the period, sorted by code, each figure
    /// in that currency. The result of a currency needs every account of the scope stored and complete at both ends, and
    /// no rate.
    /// </summary>
    private static IReadOnlyList<MovementCurrency> Currencies(FoldedDay start, FoldedDay end, IReadOnlyList<ReturnFlow> flows)
    {
        var whole = start.IncompleteAccounts == 0 && start.MissingAccounts == 0 && end.IncompleteAccounts == 0 && end.MissingAccounts == 0;
        static decimal TotalOf(FoldedDay day, string currency) =>
            day.Fold.Lines.Where(line => line.Currency == currency).Sum(line => line.Total);

        return start.Fold.Lines.Select(line => line.Currency)
            .Concat(end.Fold.Lines.Select(line => line.Currency))
            .Concat(flows.Select(flow => flow.Currency!))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .Select(currency =>
            {
                var legs = flows.Where(flow => flow.Currency == currency).Select(flow => flow with { Amount = flow.AccountAmount }).ToList();
                var amounts = AccountReturn.AmountsOf(legs, null, null);
                var exchanged = legs.Where(flow => flow.Effect == LegEffect.Internal).Sum(flow => flow.AccountAmount ?? 0m);
                var (startTotal, endTotal) = (TotalOf(start, currency), TotalOf(end, currency));
                var gain = whole ? endTotal - startTotal - amounts.MoneyIn + amounts.MoneyOut - exchanged : null;
                return new MovementCurrency(
                    currency, startTotal, endTotal, amounts.MoneyIn, amounts.MoneyOut, exchanged, amounts.AdvisoryFees, gain, gain + amounts.AdvisoryFees);
            })
            .ToList();
    }

    /// <summary>
    /// R15, R16: one entry per Adviser who has a Customer now with an account expected on a day from the opening day to
    /// <paramref name="to"/>, sorted by name, then id. Each folds the sums of its own accounts at each end; its legs are
    /// the firm's, with the value they have there.
    /// </summary>
    private async Task<IReadOnlyList<MovementAdviser>> ByAdviserAsync(
        Tenant tenant,
        IQueryable<Account> accounts,
        Scope scope,
        IReadOnlyList<ReturnFlow> flows,
        DateOnly opening,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        var adviserIds = scope.Accounts
            .Where(account => account.Customer.AdviserId is not null && account.First <= to && (account.Last is null || account.Last >= opening))
            .Select(account => account.Customer.AdviserId!.Value)
            .Distinct()
            .ToList();
        if (adviserIds.Count == 0)
        {
            return [];
        }

        var advisers = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == tenant.Id && adviserIds.Contains(user.Id))
            .Select(user => new { user.Id, user.PublicId, user.Name })
            .ToListAsync(cancellationToken);
        var entries = new List<MovementAdviser>();
        foreach (var adviser in advisers.OrderBy(adviser => adviser.Name, StringComparer.Ordinal).ThenBy(adviser => adviser.PublicId))
        {
            var adviserId = adviser.Id;
            var theirs = scope.Accounts.Where(account => account.Customer.AdviserId == adviserId).ToList();
            var accountIds = theirs.Select(account => account.Account.PublicId).ToHashSet();
            var adviserAccounts =
                from account in accounts
                join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
                where customer.AdviserId == adviserId
                select account;
            var range = await foldedDays.ReadAsync(tenant, adviserAccounts, opening, to, cancellationToken);
            var (first, last) = (range[opening], range[to]);
            MovementAdviserEnd End(FoldedDay day) => new(
                day.Total,
                day.Complete,
                theirs.Where(account => account.Expected(day.Date)).Select(account => account.Customer.Id).Distinct().Count(),
                day.Accounts);

            var legs = flows.Where(flow => accountIds.Contains(flow.AccountId!.Value)).ToList();
            var amounts = AccountReturn.AmountsOf(legs, first.Complete ? first.Total : null, last.Complete ? last.Total : null);
            entries.Add(new MovementAdviser(adviser.PublicId, adviser.Name, End(first), End(last), Amounts(amounts)));
        }

        return entries;
    }

    /// <summary>R10, R11: the amounts of a period, with the net of what was paid in and paid out.</summary>
    private static MovementAmounts Amounts(ReturnAmounts amounts) => new(
        amounts.MoneyIn,
        amounts.MoneyOut,
        amounts.MoneyIn - amounts.MoneyOut,
        amounts.WithholdingTax,
        amounts.AdvisoryFees,
        amounts.TradeFees,
        amounts.Fees,
        amounts.Income,
        amounts.ForeignTax,
        amounts.Gain,
        amounts.GainBeforeAdvisoryFees);

    /// <summary>R2: the accounts of the scope with their Customer, their Adviser, the days each is expected on and the
    /// first day each has a stored valuation for.</summary>
    private async Task<Scope> ScopeAsync(int tenantId, IQueryable<Account> accounts, CancellationToken cancellationToken)
    {
        var rows = await (
                from account in accounts.AsNoTracking()
                join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
                join adviser in db.Users.IgnoreQueryFilters() on customer.AdviserId equals (int?)adviser.Id into advisers
                from adviser in advisers.DefaultIfEmpty()
                select new
                {
                    Account = account,
                    Customer = new ScopeCustomer(
                        customer.Id, customer.PublicId, customer.Name, customer.AdviserId, adviser == null ? null : (Guid?)adviser.PublicId)
                })
            .ToListAsync(cancellationToken);
        var firstStored = await (
                from row in db.StoredValuations.IgnoreQueryFilters()
                join account in accounts on row.AccountId equals account.Id
                where row.TenantId == tenantId
                group row by row.AccountId
                into grouped
                select new { AccountId = grouped.Key, First = grouped.Min(row => row.Date) })
            .ToDictionaryAsync(row => row.AccountId, row => row.First, cancellationToken);
        var closedIds = rows.Where(row => row.Account.Status == AccountStatus.Closed).Select(row => row.Account.Id).ToList();
        var closures = await ValuationDays.LastClosuresAsync(db, tenantId, closedIds, cancellationToken);
        return new Scope(rows
            .Select(row => new ScopeAccount(
                row.Account,
                row.Customer,
                ValuationDays.FirstDay(row.Account.Created),
                ValuationDays.LastDay(row.Account.Status, closures.GetValueOrDefault(row.Account.Id)),
                firstStored.TryGetValue(row.Account.Id, out var first) ? first : null))
            .ToList());
    }

    private sealed record ScopeCustomer(int Id, Guid PublicId, string Name, int? AdviserId, Guid? AdviserPublicId);

    private sealed record ScopeAccount(Account Account, ScopeCustomer Customer, DateOnly First, DateOnly? Last, DateOnly? FirstStored)
    {
        public bool Expected(DateOnly day) => ValuationDays.IsExpected(day, First, Last);

        /// <summary>R6: the legs of the period; a leg booked before the account's first stored day counts on that day,
        /// as in the performance of its Customer (customer-performance R10).</summary>
        public AccountFlowSlice Slice(DateOnly from, DateOnly to) =>
            FirstStored is { } first && first >= from && first <= to
                ? new AccountFlowSlice(Account, first, to, true)
                : new AccountFlowSlice(Account, from, to, false);
    }

    private sealed record Scope(IReadOnlyList<ScopeAccount> Accounts)
    {
        /// <summary>R4: the number of Customers with at least one account expected on the day.</summary>
        public int CustomersOn(DateOnly day) =>
            Accounts.Where(account => account.Expected(day)).Select(account => account.Customer.Id).Distinct().Count();

        public IReadOnlyList<AccountFlowSlice> Slices(DateOnly from, DateOnly to) => Accounts.Select(account => account.Slice(from, to)).ToList();
    }
}
