using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Performance;

/// <summary>Account-performance R2: whether an Account has a performance to read.</summary>
public enum AccountPerformanceStatus
{
    Ok = 0,
    NotCustodial = 1,
    NotValued = 2
}

/// <summary>The performance of an Account: its status, its first day and last valued day, and the return of the period.</summary>
public sealed record AccountPerformanceRead(
    AccountPerformanceStatus Status, DateOnly? FirstDay, DateOnly? ValuedThrough, AccountReturn? Return);

/// <summary>The one place the performance of an account is worked out (account-performance §7).</summary>
public interface IAccountPerformance
{
    /// <summary>R2–R4: the account, the period and the opening value, the stored valuations and the flows, then
    /// <see cref="AccountReturn.Compute"/>. A period the account refuses is a validation failure on <c>From</c> or <c>To</c>.</summary>
    Task<AccountPerformanceRead> ForPeriodAsync(Account account, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
}

/// <summary>
/// Account-performance R2–R5: a Custodial account with stored valuations; the period from its first stored day (or
/// <c>from</c>) to <c>valuedThrough</c> (or <c>to</c>), at most <see cref="MaxDays"/> days, moved to its first day with
/// money in when nothing was there before; the opening value of the day before; the stored totals of every day; the
/// flows of <see cref="IAccountFlows"/>; then <see cref="AccountReturn.Compute"/>. It reads only stored rows, and names
/// the Account and its Tenant itself, so that a <c>worker</c> job can call it.
/// </summary>
public class AccountPerformance(IApplicationDbContext db, IAccountFlows accountFlows) : IAccountPerformance
{
    /// <summary>R3: the longest period.</summary>
    public const int MaxDays = 3_660;

    public const string ToAfterValuedThroughMessage = "A return can be read only up to the last day the account is valued for.";
    public const string ToBeforeFirstDayMessage = "A return can be read only from the first day the account is valued for.";
    public const string FromAfterToMessage = "From must not be after To.";
    public const string TooLongMessage = "A period covers at most 3,660 days.";

    public async Task<AccountPerformanceRead> ForPeriodAsync(
        Account account, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (account.CustodyMode != CustodyMode.Custodial)
        {
            return new AccountPerformanceRead(AccountPerformanceStatus.NotCustodial, null, null, null);
        }

        var stored = db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == account.TenantId && row.AccountId == account.Id);
        var bounds = await stored
            .GroupBy(_ => 1)
            .Select(group => new { First = group.Min(row => row.Date), Last = group.Max(row => row.Date) })
            .SingleOrDefaultAsync(cancellationToken);
        if (bounds is null)
        {
            return new AccountPerformanceRead(AccountPerformanceStatus.NotValued, null, null, null);
        }

        // R3: the period.
        var firstDay = bounds.First;
        var valuedThrough = account.ValuedThrough ?? bounds.Last;
        var end = to ?? valuedThrough;
        if (end > valuedThrough)
        {
            throw Refused("To", ToAfterValuedThroughMessage);
        }

        if (end < firstDay)
        {
            throw Refused("To", ToBeforeFirstDayMessage);
        }

        var start = from is { } asked && asked > firstDay ? asked : firstDay;
        if (start > end)
        {
            throw Refused("From", FromAfterToMessage);
        }

        if (end.DayNumber - start.DayNumber + 1 > MaxDays)
        {
            throw Refused("From", TooLongMessage);
        }

        // R4, R5: the stored total of every day from the opening day to the end, the opening day none on the first day.
        var openingDay = start.AddDays(-1);
        var totals = await stored
            .Where(row => row.Date >= openingDay && row.Date <= end)
            .Select(row => new { row.Date, row.Total, row.Complete })
            .ToDictionaryAsync(row => row.Date, row => (row.Total, row.Complete), cancellationToken);
        var fromFirstDay = start == firstDay;
        var flows = await accountFlows.ReadAsync(account, start, end, fromFirstDay, cancellationToken);

        (decimal Value, bool Complete) Opening(DateOnly day) =>
            day <= firstDay ? (0m, true) : totals.TryGetValue(day.AddDays(-1), out var row) ? row : (0m, false);

        var opening = Opening(start);
        if (opening.Complete)
        {
            // R3: a return is not measured over days on which nothing was invested.
            var funded = AccountReturn.PeriodStart(opening.Value, start, end, flows);
            if (funded != start)
            {
                start = funded;
                opening = Opening(start);
            }
        }

        var days = Enumerable.Range(0, end.DayNumber - start.DayNumber + 1)
            .Select(offset => start.AddDays(offset))
            .Select(day => totals.TryGetValue(day, out var row) ? new ReturnDay(day, row.Total, row.Complete) : new ReturnDay(day, null, false))
            .ToList();
        var result = AccountReturn.Compute(opening.Value, opening.Complete, days, flows);
        return new AccountPerformanceRead(AccountPerformanceStatus.Ok, firstDay, valuedThrough, result);
    }

    private static ValidationException Refused(string field, string message) =>
        new([new ValidationFailure(field, message)]);
}
