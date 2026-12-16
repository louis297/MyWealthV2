using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AccountMonitoring;


/// <summary>Account-monitoring §8.1: loads what the items of a set of alerts name: the Customers, the people, the
/// Accounts and the subjects, by PublicId.</summary>
internal sealed class MonitoringAlertView
{
    private readonly IReadOnlyDictionary<int, (Guid Id, string Name)> _people;
    private readonly IReadOnlyDictionary<int, Guid> _accounts;
    private readonly IReadOnlyDictionary<int, Guid> _transactions;
    private readonly IReadOnlyDictionary<int, Guid> _withdrawals;
    private readonly IReadOnlyDictionary<int, Guid> _transfers;
    private readonly IReadOnlyDictionary<int, Guid> _reasons;

    private MonitoringAlertView(
        IReadOnlyDictionary<int, (Guid Id, string Name)> people,
        IReadOnlyDictionary<int, Guid> accounts,
        IReadOnlyDictionary<int, Guid> transactions,
        IReadOnlyDictionary<int, Guid> withdrawals,
        IReadOnlyDictionary<int, Guid> transfers,
        IReadOnlyDictionary<int, Guid> reasons)
    {
        _people = people;
        _accounts = accounts;
        _transactions = transactions;
        _withdrawals = withdrawals;
        _transfers = transfers;
        _reasons = reasons;
    }

    public static async Task<MonitoringAlertView> CreateAsync(
        IApplicationDbContext db, IReadOnlyCollection<MonitoringAlert> alerts, CancellationToken cancellationToken)
    {
        var userIds = alerts.Select(alert => alert.CustomerId)
            .Concat(Ids(alerts, alert => alert.RaisedByUserId))
            .Concat(Ids(alerts, alert => alert.ClosedByUserId))
            .Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => (user.PublicId, user.Name), cancellationToken);
        var accountIds = Ids(alerts, alert => alert.AccountId);
        var accounts = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(account => accountIds.Contains(account.Id))
            .ToDictionaryAsync(account => account.Id, account => account.PublicId, cancellationToken);
        var transactionIds = Ids(alerts, alert => alert.SubjectTransactionId);
        var transactions = await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(transaction => transactionIds.Contains(transaction.Id))
            .ToDictionaryAsync(transaction => transaction.Id, transaction => transaction.PublicId, cancellationToken);
        var withdrawalIds = Ids(alerts, alert => alert.SubjectWithdrawalId);
        var withdrawals = await db.Withdrawals.IgnoreQueryFilters().AsNoTracking()
            .Where(withdrawal => withdrawalIds.Contains(withdrawal.Id))
            .ToDictionaryAsync(withdrawal => withdrawal.Id, withdrawal => withdrawal.PublicId, cancellationToken);
        var transferIds = Ids(alerts, alert => alert.SubjectInKindTransferId);
        var transfers = await db.InKindTransfers.IgnoreQueryFilters().AsNoTracking()
            .Where(transfer => transferIds.Contains(transfer.Id))
            .ToDictionaryAsync(transfer => transfer.Id, transfer => transfer.PublicId, cancellationToken);
        // R23: the review reason a closing as Unexplained raised.
        var alertIds = alerts.Select(alert => alert.Id).ToList();
        var reasons = await db.DueDiligenceReviewReasons.IgnoreQueryFilters().AsNoTracking()
            .Where(reason => reason.AlertId != null && alertIds.Contains(reason.AlertId.Value))
            .ToDictionaryAsync(reason => reason.AlertId!.Value, reason => reason.PublicId, cancellationToken);
        return new MonitoringAlertView(
            people.ToDictionary(pair => pair.Key, pair => (pair.Value.PublicId, pair.Value.Name)),
            accounts, transactions, withdrawals, transfers, reasons);
    }

    public MonitoringAlertDto Item(MonitoringAlert alert) => new()
    {
        Id = alert.PublicId,
        Customer = new MonitoringPersonDto(_people[alert.CustomerId].Id, _people[alert.CustomerId].Name),
        AccountId = alert.AccountId is { } account ? _accounts[account] : null,
        Rule = alert.Rule.ToString(),
        Status = alert.Status.ToString(),
        RaisedAt = alert.RaisedAt,
        RaisedBy = alert.RaisedByUserId is { } raisedBy ? new MonitoringPersonDto(_people[raisedBy].Id, alert.RaisedByName!) : null,
        Note = alert.Note,
        Subject = Subject(alert),
        Band = alert.Band?.ToString(),
        Detail = alert.DetailJson is { } detail ? JsonDocument.Parse(detail).RootElement.Clone() : null,
        Closed = alert.Status == MonitoringAlertStatus.Closed
            ? new AlertClosingDto(
                alert.Outcome!.Value.ToString(),
                new MonitoringPersonDto(_people[alert.ClosedByUserId!.Value].Id, alert.ClosedByName!),
                alert.ClosedAt!.Value,
                alert.ClosingNote!)
            : null,
        ReviewReason = _reasons.TryGetValue(alert.Id, out var reason) ? reason : null
    };

    private AlertSubjectDto? Subject(MonitoringAlert alert) => alert.SubjectKind switch
    {
        AlertSubjectKind.Transaction => new AlertSubjectDto(nameof(AlertSubjectKind.Transaction), _transactions[alert.SubjectTransactionId!.Value]),
        AlertSubjectKind.Withdrawal => new AlertSubjectDto(nameof(AlertSubjectKind.Withdrawal), _withdrawals[alert.SubjectWithdrawalId!.Value]),
        AlertSubjectKind.InKindTransfer => new AlertSubjectDto(nameof(AlertSubjectKind.InKindTransfer), _transfers[alert.SubjectInKindTransferId!.Value]),
        _ => null
    };

    private static List<int> Ids(IEnumerable<MonitoringAlert> alerts, Func<MonitoringAlert, int?> id) =>
        alerts.Select(id).Where(value => value is not null).Select(value => value!.Value).Distinct().ToList();
}
