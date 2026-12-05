using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Performance;

/// <summary>Customer-performance R2: whether a Customer has a performance to read.</summary>
public enum CustomerPerformanceStatus
{
    Ok = 0,
    NoCustodialAccount = 1,
    NotValued = 2
}

/// <summary>Customer-performance R18: the performance of one account of the Customer, in its own currency, for the
/// Customer's period cut to its days.</summary>
public sealed record CustomerAccountReturn(Guid AccountId, string Currency, AccountReturn Return);

/// <summary>
/// The performance of a Customer (customer-performance R2–R18): its status, the reporting currency, the first day and
/// the last valued day, the return of the period in the reporting currency, the fold of each day of the period and the
/// return of each account. With a status other than <c>Ok</c>, <see cref="Return"/> is none and the lists are empty.
/// </summary>
public sealed record CustomerPerformanceRead(
    CustomerPerformanceStatus Status,
    string Currency,
    DateOnly? FirstDay,
    DateOnly? ValuedThrough,
    AccountReturn? Return,
    IReadOnlyList<FoldedDay> Days,
    IReadOnlyList<CustomerAccountReturn> Accounts);

/// <summary>The one place the performance of a Customer is worked out (customer-performance §7).</summary>
public interface ICustomerPerformance
{
    /// <summary>R2–R18 for <paramref name="customer"/>. A period the Customer refuses is a validation failure on
    /// <c>From</c> or <c>To</c>.</summary>
    Task<CustomerPerformanceRead> ForPeriodAsync(User customer, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    /// <summary>R2, R4, R5 for <paramref name="customer"/>: the status, the first day, the last valued day and the period
    /// asked for, or its refusal, from the accounts and the bounds of their stored valuations. It reads no day
    /// (performance-report R11).</summary>
    Task<CustomerPeriod> PeriodAsync(User customer, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
}

/// <summary>The period of a Customer's performance before a day is read (customer-performance R2, R4, R5): with a
/// status other than <c>Ok</c> every date is none; a refused period has its <see cref="Refusal"/> and no dates of its
/// own.</summary>
public sealed record CustomerPeriod(
    CustomerPerformanceStatus Status,
    DateOnly? FirstDay,
    DateOnly? ValuedThrough,
    DateOnly? From,
    DateOnly? To,
    CustomerPeriodRefusal? Refusal);

/// <summary>A refused period: the field it is on, <c>From</c> or <c>To</c>, and the message of customer-performance R5.</summary>
public sealed record CustomerPeriodRefusal(string Field, string Message);

/// <summary>
/// Customer-performance R2–R18: the Custodial accounts of the Customer and the days each is expected on; the first day
/// and the day the Customer is valued through; the period; the folded value of each day (<see cref="IFoldedDays"/>);
/// the legs of each account (<see cref="IAccountFlows"/>), what each is to the Customer and its value in the reporting
/// currency; then <see cref="AccountReturn.Compute"/>, and <see cref="IAccountPerformance"/> for each account. It names
/// the Customer and the Tenant itself and does not depend on the tenant query filter, so that a <c>worker</c> job can
/// call it.
/// </summary>
public class CustomerPerformance(
    IApplicationDbContext db,
    IFoldedDays foldedDays,
    IAccountFlows accountFlows,
    IAccountPerformance accountPerformance) : ICustomerPerformance
{
    public const string ToAfterValuedThroughMessage = "A return can be read only up to the last day the Customer is valued for.";
    public const string ToBeforeFirstDayMessage = "A return can be read only from the first day the Customer is valued for.";

    public async Task<CustomerPeriod> PeriodAsync(User customer, DateOnly? from, DateOnly? to, CancellationToken cancellationToken) =>
        (await SetUpAsync(customer, from, to, cancellationToken)).Period;

    public async Task<CustomerPerformanceRead> ForPeriodAsync(
        User customer, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var (period, tenant, currency, scope, accounts, spans) = await SetUpAsync(customer, from, to, cancellationToken);
        if (period.Status != CustomerPerformanceStatus.Ok)
        {
            return None(period.Status, currency);
        }

        if (period.Refusal is { } refusal)
        {
            throw Refused(refusal.Field, refusal.Message);
        }

        var (firstDay, valuedThrough) = (period.FirstDay!.Value, period.ValuedThrough!.Value);
        var (start, end) = (period.From!.Value, period.To!.Value);

        // R6–R8: the folded value of every day from the opening day to the end; none before the first day.
        var range = await foldedDays.ReadAsync(tenant, scope, start > firstDay ? start.AddDays(-1) : start, end, cancellationToken);

        (decimal Value, bool Complete) Opening(DateOnly day) =>
            day <= firstDay ? (0m, true) : (range[day.AddDays(-1)].Total, range[day.AddDays(-1)].Complete);

        // R10–R13: the legs of each account on its days of the period, what each is to the Customer and its value.
        var flows = new List<ReturnFlow>();
        foreach (var (account, span) in accounts.Zip(spans))
        {
            if (span.Stored is not { } stored)
            {
                continue;
            }

            var sliceStart = start > stored.First ? start : stored.First;
            var sliceEnd = end < stored.Last ? end : stored.Last;
            if (sliceStart > sliceEnd)
            {
                continue;
            }

            var legs = await accountFlows.ReadAsync(account, sliceStart, sliceEnd, sliceStart == stored.First, cancellationToken);
            var accountCurrency = account.Currency.Trim().ToUpperInvariant();
            flows.AddRange(legs.Select(leg => leg with
            {
                AccountId = account.PublicId,
                Currency = accountCurrency,
                AccountAmount = leg.Amount,
                Amount = FxFold.ValueOf(leg.Amount, range.LineOn(leg.Date, accountCurrency), range.DecimalPlaces)
            }));
        }

        flows = Internal(flows)
            .OrderBy(flow => flow.BookedAt)
            .ThenBy(flow => flow.TransactionId)
            .ToList();

        var opening = Opening(start);
        if (opening.Complete)
        {
            // R5: a return is not measured over days on which nothing was invested.
            var funded = AccountReturn.PeriodStart(opening.Value, start, end, flows);
            if (funded != start)
            {
                start = funded;
                opening = Opening(start);
            }
        }

        var days = range.Days.Where(day => day.Date >= start).ToList();
        var result = AccountReturn.Compute(
            opening.Value,
            opening.Complete,
            days.Select(day => new ReturnDay(day.Date, day.Total, day.Complete)).ToList(),
            flows);
        // R18: the return of each account expected on a day of the period, in its own currency, over its days of it.
        var entries = new List<CustomerAccountReturn>();
        foreach (var (account, span) in accounts.Zip(spans))
        {
            if (span.Stored is not { } stored || !days.Any(day => span.Expected(day.Date)))
            {
                continue;
            }

            var accountThrough = account.ValuedThrough ?? stored.Last;
            var entryFrom = start > stored.First ? start : stored.First;
            var entryTo = end < accountThrough ? end : accountThrough;
            if (entryFrom > entryTo)
            {
                continue;
            }

            var read = await accountPerformance.ForPeriodAsync(account, entryFrom, entryTo, cancellationToken);
            if (read.Return is { } accountReturn)
            {
                entries.Add(new CustomerAccountReturn(account.PublicId, account.Currency.Trim(), accountReturn));
            }
        }

        return new CustomerPerformanceRead(CustomerPerformanceStatus.Ok, currency, firstDay, valuedThrough, result, days, entries);
    }

    /// <summary>What the period and the read both need: the Tenant, the reporting currency, the Custodial accounts with
    /// the days each is expected on, and the period of R2, R4 and R5.</summary>
    private sealed record SetUp(
        CustomerPeriod Period, Tenant Tenant, string Currency, IQueryable<Account> Scope, IReadOnlyList<Account> Accounts, IReadOnlyList<Span> Spans);

    private async Task<SetUp> SetUpAsync(User customer, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(customer);
        var tenantId = customer.TenantId ?? throw new InvalidOperationException("A Customer belongs to a Tenant.");
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == tenantId, cancellationToken);
        var currency = tenant.ReportingCurrency.Trim();
        SetUp Status(CustomerPerformanceStatus status, IQueryable<Account> scope, IReadOnlyList<Account> accounts) =>
            new(new CustomerPeriod(status, null, null, null, null, null), tenant, currency, scope, accounts, []);

        // R2: the Custodial accounts of the Customer, whatever the status of the Account or of the Customer.
        var scope = db.Accounts.IgnoreQueryFilters()
            .Where(account => account.TenantId == tenantId
                              && account.CustomerId == customer.Id
                              && account.CustodyMode == CustodyMode.Custodial);
        var accounts = await scope.AsNoTracking().OrderBy(account => account.Created).ThenBy(account => account.Id).ToListAsync(cancellationToken);
        if (accounts.Count == 0)
        {
            return Status(CustomerPerformanceStatus.NoCustodialAccount, scope, accounts);
        }

        var ids = accounts.Select(account => account.Id).ToList();
        var bounds = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && ids.Contains(row.AccountId))
            .GroupBy(row => row.AccountId)
            .Select(group => new { AccountId = group.Key, First = group.Min(row => row.Date), Last = group.Max(row => row.Date) })
            .ToDictionaryAsync(row => row.AccountId, row => (row.First, row.Last), cancellationToken);
        if (bounds.Count == 0)
        {
            return Status(CustomerPerformanceStatus.NotValued, scope, accounts);
        }

        // R3: the days each account is expected on.
        var closedIds = accounts.Where(account => account.Status == AccountStatus.Closed).Select(account => account.Id).ToList();
        var closures = await ValuationDays.LastClosuresAsync(db, tenantId, closedIds, cancellationToken);
        var spans = accounts
            .Select(account => new Span(
                ValuationDays.FirstDay(account.Created),
                ValuationDays.LastDay(account.Status, closures.GetValueOrDefault(account.Id)),
                bounds.TryGetValue(account.Id, out var stored) ? stored : null))
            .ToList();

        // R4: the first day, and the last day no expected account lacks a stored valuation of.
        var firstDay = bounds.Values.Min(row => row.First);
        if (ValuedThrough(spans, firstDay, bounds.Values.Max(row => row.Last)) is not { } valuedThrough)
        {
            return Status(CustomerPerformanceStatus.NotValued, scope, accounts);
        }

        return new SetUp(Period(firstDay, valuedThrough, from, to), tenant, currency, scope, accounts, spans);
    }

    /// <summary>R5: the period, as account-performance R3, or the first refusal that applies.</summary>
    private static CustomerPeriod Period(DateOnly firstDay, DateOnly valuedThrough, DateOnly? from, DateOnly? to)
    {
        CustomerPeriod Refuse(string field, string message) =>
            new(CustomerPerformanceStatus.Ok, firstDay, valuedThrough, null, null, new CustomerPeriodRefusal(field, message));

        var end = to ?? valuedThrough;
        if (end > valuedThrough)
        {
            return Refuse("To", ToAfterValuedThroughMessage);
        }

        if (end < firstDay)
        {
            return Refuse("To", ToBeforeFirstDayMessage);
        }

        var start = from is { } asked && asked > firstDay ? asked : firstDay;
        if (start > end)
        {
            return Refuse("From", AccountPerformance.FromAfterToMessage);
        }

        if (end.DayNumber - start.DayNumber + 1 > AccountPerformance.MaxDays)
        {
            return Refuse("From", AccountPerformance.TooLongMessage);
        }

        return new CustomerPeriod(CustomerPerformanceStatus.Ok, firstDay, valuedThrough, start, end, null);
    }

    /// <summary>
    /// R11: a cash <see cref="LegEffect.Flow"/> leg of a transfer or a conversion whose other cash leg is on another
    /// account of the Customer, among the legs read, is <see cref="LegEffect.Internal"/>. Both legs have it.
    /// </summary>
    private static IEnumerable<ReturnFlow> Internal(IReadOnlyList<ReturnFlow> flows)
    {
        var accountsByTransaction = flows
            .Where(flow => flow.Effect == LegEffect.Flow && flow.InstrumentId is null)
            .GroupBy(flow => flow.TransactionId)
            .ToDictionary(group => group.Key, group => group.Select(flow => flow.AccountId).Distinct().Count());
        return flows.Select(flow =>
        {
            var otherLegOnCustomer = flow.InstrumentId is null
                                     && accountsByTransaction.TryGetValue(flow.TransactionId, out var accountCount)
                                     && accountCount > 1;
            var effect = LegEffects.ForCustomer(flow.Effect, flow.BasisType ?? flow.Type, otherLegOnCustomer);
            return effect == flow.Effect ? flow : flow with { Effect = effect };
        });
    }

    /// <summary>An account's expected days (R3) and the first and last day it has a stored valuation for, if any.</summary>
    private sealed record Span(DateOnly First, DateOnly? Last, (DateOnly First, DateOnly Last)? Stored)
    {
        public bool Expected(DateOnly day) => ValuationDays.IsExpected(day, First, Last);

        public bool StoredOn(DateOnly day) => Stored is { } stored && stored.First <= day && day <= stored.Last;
    }

    /// <summary>R4: the latest day from <paramref name="last"/> back to <paramref name="first"/> that an account has a
    /// stored valuation for and that no expected account lacks one for; none when there is no such day.</summary>
    private static DateOnly? ValuedThrough(IReadOnlyList<Span> spans, DateOnly first, DateOnly last)
    {
        for (var day = last; day >= first; day = day.AddDays(-1))
        {
            if (spans.Any(span => span.StoredOn(day)) && spans.Where(span => span.Expected(day)).All(span => span.StoredOn(day)))
            {
                return day;
            }
        }

        return null;
    }

    private static CustomerPerformanceRead None(CustomerPerformanceStatus status, string currency) =>
        new(status, currency, null, null, null, [], []);

    private static ValidationException Refused(string field, string message) =>
        new([new ValidationFailure(field, message)]);
}
