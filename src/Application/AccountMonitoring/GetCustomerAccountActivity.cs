using System.Text.Json.Serialization;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.AccountMonitoring;

/// <summary>Account-monitoring R35: an amount in one currency.</summary>
public sealed record ActivityAmountDto(string Currency, decimal Amount);

/// <summary>Account-monitoring R35: a sum folded into the currency of the expectation.</summary>
public sealed record ActivityFoldedDto(string Currency, decimal Amount, bool Complete);

/// <summary>Account-monitoring R35: the deposits of the 365 days.</summary>
public sealed record ActivityDepositsDto(int Count, IReadOnlyList<ActivityAmountDto> ByCurrency, ActivityFoldedDto? Folded);

/// <summary>Account-monitoring R35: the payouts of the 365 days, posted and not returned.</summary>
public sealed record ActivityPayoutsDto(int Count, IReadOnlyList<ActivityAmountDto> ByCurrency);

/// <summary>Account-monitoring R35: the Transactions of in-kind transfers of the 365 days.</summary>
public sealed record ActivityTransfersDto(int In, int Out, int ChangingOwner);

/// <summary>Account-monitoring R35: one payer of the deposits.</summary>
public sealed record ActivityPayerDto(string? Name, string? Account, int Deposits, DateOnly LastOn);

/// <summary>Account-monitoring R35: the numbers of the Customer's alerts.</summary>
public sealed record ActivityAlertsDto(int Open, int Closed);

/// <summary>Account-monitoring R35: what a Customer did on Custodial accounts in the 365 days that end on the current
/// UTC day, beside the expected deposits of the approved submission.</summary>
public sealed class AccountActivityDto
{
    public required DateOnly From { get; init; }

    public required DateOnly To { get; init; }

    public required ActivityAmountDto? ExpectedDeposits { get; init; }

    public required int? Submission { get; init; }

    public required ActivityDepositsDto Deposits { get; init; }

    public required ActivityPayoutsDto Payouts { get; init; }

    public required ActivityTransfersDto InKindTransfers { get; init; }

    public required IReadOnlyList<ActivityPayerDto> Payers { get; init; }

    public required DateTimeOffset CheckedThrough { get; init; }

    /// <summary>Only for a caller who holds <c>monitoring-alerts.manage</c>; left out for any other.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ActivityAlertsDto? Alerts { get; init; }
}

/// <summary>Account-monitoring R35: <c>GET /users/customers/{customerId}/account-activity</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public sealed record GetCustomerAccountActivityQuery(Guid CustomerId) : IRequest<AccountActivityDto>;

public class GetCustomerAccountActivityQueryHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, IFxRate fxRates, TimeProvider timeProvider)
    : IRequestHandler<GetCustomerAccountActivityQuery, AccountActivityDto>
{
    private const int PayersMax = 20;

    public async Task<AccountActivityDto> Handle(GetCustomerAccountActivityQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var to = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var since = to.AddDays(-364);
        var custodial = db.Accounts.AsNoTracking().CustodialOfCustomers()
            .Where(account => account.CustomerId == customer.Id)
            .Select(account => account.Id);

        // §4.3: a deposit by its value date; a reversed one is left out.
        var deposits = (await (
                    from transaction in db.Transactions.AsNoTracking()
                    where transaction.Type != TransactionType.Reversal
                          && transaction.ReversedByTransactionId == null
                          && transaction.BankReceiptDetail != null
                          && transaction.BankReceiptDetail.ValueDate >= since
                          && transaction.BankReceiptDetail.ValueDate <= to
                    from leg in transaction.CashLegs
                    where custodial.Contains(leg.AccountId)
                    select new
                    {
                        transaction.Id,
                        transaction.BankReceiptDetail!.ValueDate,
                        transaction.BankReceiptDetail.PayerName,
                        transaction.BankReceiptDetail.PayerAccount,
                        leg.Amount,
                        leg.Currency
                    })
                .ToListAsync(cancellationToken))
            .Select(row => (row.Id, row.ValueDate, row.PayerName, row.PayerAccount, row.Amount, Currency: row.Currency.Trim()))
            .ToList();

        // Withdrawals R41, R42: the payouts posted and not returned, by the day they were booked.
        var payouts = (await (
                    from withdrawal in db.Withdrawals.AsNoTracking()
                    where withdrawal.Status == WithdrawalStatus.Paid && custodial.Contains(withdrawal.AccountId)
                    join transaction in db.Transactions.AsNoTracking() on withdrawal.PayoutTransactionId equals transaction.Id
                    select new { withdrawal.Amount, withdrawal.Currency, transaction.BookedAt })
                .ToListAsync(cancellationToken))
            .Where(row => Day(row.BookedAt) >= since && Day(row.BookedAt) <= to)
            .Select(row => (row.Amount, Currency: row.Currency.Trim()))
            .ToList();

        var transfers = (await db.Transactions.AsNoTracking()
                .Where(transaction => transaction.InKindTransferDetail != null
                                      && transaction.ReversedByTransactionId == null
                                      && (transaction.Type == TransactionType.StockIn || transaction.Type == TransactionType.StockOut)
                                      && transaction.SecurityLegs.Any(leg => custodial.Contains(leg.AccountId)))
                .Select(transaction => new { transaction.Type, transaction.BookedAt, transaction.InKindTransferDetail!.ChangesBeneficialOwner })
                .ToListAsync(cancellationToken))
            .Where(row => Day(row.BookedAt) >= since && Day(row.BookedAt) <= to)
            .ToList();

        var approved = await ApprovedAsync(customer.Id, cancellationToken);
        var expected = approved?.Expected;
        ActivityFoldedDto? folded = null;
        if (expected is { } expectation)
        {
            var places = currencies.TryGet(expectation.Currency)?.DecimalPlaces ?? 2;
            var total = 0m;
            var complete = true;
            foreach (var deposit in deposits)
            {
                if (await FoldAsync(deposit.Amount, deposit.Currency, expectation.Currency, deposit.ValueDate, places, cancellationToken) is { } value)
                {
                    total += value;
                }
                else
                {
                    complete = false;
                }
            }

            folded = new ActivityFoldedDto(expectation.Currency, decimal.Round(total, places), complete);
        }

        var tenant = await db.Tenants.AsNoTracking().Where(row => row.Id == customer.TenantId)
            .Select(row => new { row.Id, row.Created }).SingleAsync(cancellationToken);
        var checkedThrough = await db.MonitoringCheckStates.AsNoTracking()
                                 .Where(state => state.TenantId == tenant.Id)
                                 .Select(state => (DateTimeOffset?)state.CheckedThrough)
                                 .SingleOrDefaultAsync(cancellationToken)
                             ?? tenant.Created;

        ActivityAlertsDto? alerts = null;
        if (ReviewReader.ReadsAlerts(currentUser))
        {
            var counts = await db.MonitoringAlerts.AsNoTracking()
                .Where(alert => alert.CustomerId == customer.Id)
                .GroupBy(alert => alert.Status)
                .Select(group => new { group.Key, Count = group.Count() })
                .ToListAsync(cancellationToken);
            alerts = new ActivityAlertsDto(
                counts.Where(row => row.Key == MonitoringAlertStatus.Open).Sum(row => row.Count),
                counts.Where(row => row.Key == MonitoringAlertStatus.Closed).Sum(row => row.Count));
        }

        return new AccountActivityDto
        {
            From = since,
            To = to,
            ExpectedDeposits = expected is { } amount ? new ActivityAmountDto(amount.Currency, amount.Amount) : null,
            Submission = expected is null ? null : approved!.Value.Number,
            Deposits = new ActivityDepositsDto(
                deposits.Count, ByCurrency(deposits.Select(row => (row.Amount, row.Currency))), folded),
            Payouts = new ActivityPayoutsDto(payouts.Count, ByCurrency(payouts)),
            InKindTransfers = new ActivityTransfersDto(
                transfers.Count(row => row.Type == TransactionType.StockIn),
                transfers.Count(row => row.Type == TransactionType.StockOut),
                transfers.Count(row => row.ChangesBeneficialOwner)),
            Payers = deposits
                .GroupBy(row => (row.PayerName, row.PayerAccount))
                .Select(group => new ActivityPayerDto(group.Key.PayerName, group.Key.PayerAccount, group.Count(), group.Max(row => row.ValueDate)))
                .OrderByDescending(payer => payer.Deposits)
                .ThenByDescending(payer => payer.LastOn)
                .ThenBy(payer => payer.Name, StringComparer.Ordinal)
                .Take(PayersMax)
                .ToList(),
            CheckedThrough = checkedThrough,
            Alerts = alerts
        };
    }

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);

    private IReadOnlyList<ActivityAmountDto> ByCurrency(IEnumerable<(decimal Amount, string Currency)> amounts) =>
        amounts.GroupBy(row => row.Currency)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new ActivityAmountDto(
                group.Key,
                decimal.Round(group.Sum(row => row.Amount), currencies.TryGet(group.Key)?.DecimalPlaces ?? 2)))
            .ToList();

    /// <summary>§4.3: the amount at the stored rate of its own day, none more than 4 days older; null without one.</summary>
    private async Task<decimal?> FoldAsync(
        decimal amount, string from, string to, DateOnly day, int places, CancellationToken cancellationToken)
    {
        if (from == to)
        {
            return amount;
        }

        try
        {
            var reading = await fxRates.GetRateDetailAsync(
                from, to, new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), cancellationToken);
            return ValuationRules.IsFresh(reading.AsOfDate, day)
                ? decimal.Round(amount * reading.Rate, places, MidpointRounding.AwayFromZero)
                : null;
        }
        catch (FxRateNotFoundException)
        {
            return null;
        }
    }

    private async Task<(int Number, Domain.ValueObjects.Money? Expected)?> ApprovedAsync(int customerId, CancellationToken cancellationToken)
    {
        var record = await db.DueDiligenceRecords.AsNoTracking()
            .Include(row => row.Submissions)
            .SingleOrDefaultAsync(row => row.CustomerId == customerId, cancellationToken);
        return record?.Status == DueDiligenceSubmissionStatus.Approved && record.ApprovedSubmission is { } approved
            ? (approved.Number, approved.Relationship.ExpectedDeposits)
            : null;
    }
}
