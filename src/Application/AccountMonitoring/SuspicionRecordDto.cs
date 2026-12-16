using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AccountMonitoring;

/// <summary>Account-monitoring R26, §8.1: the decision of a suspicion record.</summary>
public sealed record SuspicionDecisionDto(MonitoringPersonDto By, DateTimeOffset At, DateOnly? ReportedOn, string? Reference, string? Note);

/// <summary>Account-monitoring R28, §8.1: the item of a suspicion record.</summary>
public sealed record SuspicionRecordDto(
    Guid Id,
    MonitoringPersonDto Customer,
    DateOnly FormedOn,
    string Grounds,
    IReadOnlyList<Guid> Alerts,
    MonitoringPersonDto OpenedBy,
    DateTimeOffset OpenedAt,
    string Status,
    SuspicionDecisionDto? Decision,
    string RowVersion);

/// <summary>Loads what the items of a set of suspicion records name: the Customers, the people and the alerts.</summary>
internal static class SuspicionRecordView
{
    public static async Task<IReadOnlyList<SuspicionRecordDto>> ItemsAsync(
        IApplicationDbContext db, IReadOnlyList<SuspicionRecord> records, CancellationToken cancellationToken)
    {
        var userIds = records.Select(record => record.CustomerId)
            .Concat(records.Select(record => record.OpenedByUserId))
            .Concat(records.Where(record => record.DecidedByUserId is not null).Select(record => record.DecidedByUserId!.Value))
            .Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => (user.PublicId, user.Name), cancellationToken);
        var alertIds = records.SelectMany(record => record.Alerts).Select(row => row.AlertId).Distinct().ToList();
        var alerts = await db.MonitoringAlerts.IgnoreQueryFilters().AsNoTracking()
            .Where(alert => alertIds.Contains(alert.Id))
            .ToDictionaryAsync(alert => alert.Id, alert => alert.PublicId, cancellationToken);
        return records.Select(record => new SuspicionRecordDto(
                record.PublicId,
                new MonitoringPersonDto(people[record.CustomerId].PublicId, people[record.CustomerId].Name),
                record.FormedOn,
                record.Grounds,
                record.Alerts.OrderBy(row => row.AlertId).Select(row => alerts[row.AlertId]).ToList(),
                new MonitoringPersonDto(people[record.OpenedByUserId].PublicId, record.OpenedByName),
                record.OpenedAt,
                record.Status.ToString(),
                record.Status == SuspicionStatus.Open
                    ? null
                    : new SuspicionDecisionDto(
                        new MonitoringPersonDto(people[record.DecidedByUserId!.Value].PublicId, record.DecidedByName!),
                        record.DecidedAt!.Value,
                        record.ReportedOn,
                        record.Reference,
                        record.DecisionNote),
                Convert.ToBase64String(record.RowVersion ?? [])))
            .ToList();
    }
}
