using System.Text.Json.Serialization;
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
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public sealed record GetCustomerAccountActivityQuery(Guid CustomerId) : IRequest<AccountActivityDto>;

public class GetCustomerAccountActivityQueryHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, IFxRate fxRates, TimeProvider timeProvider)
    : IRequestHandler<GetCustomerAccountActivityQuery, AccountActivityDto>
{
    private const int PayersMax = 20;

    public async Task<AccountActivityDto> Handle(GetCustomerAccountActivityQuery request, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        _ = (db, currentUser, timeProvider, PayersMax);
        throw new NotImplementedException();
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
