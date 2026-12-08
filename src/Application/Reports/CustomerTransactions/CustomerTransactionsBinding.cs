using MyWealthV2.Domain.Reports;

namespace MyWealthV2.Application.Reports.CustomerTransactions;

public sealed record CustomerTransactionsBinding(
    Guid CustomerId,
    DateOnly From,
    DateOnly To,
    bool IncludeClosedAccounts,
    string SnapshotJson);

/// <summary>
/// The bound parameters of a Customer Transactions schedule (report-schedule-period R11): a schedule period, or two
/// fixed dates, and the snapshot that the schedule stores.
/// </summary>
public sealed record CustomerTransactionsScheduleBinding(
    Guid CustomerId,
    SchedulePeriod? Period,
    DateOnly? From,
    DateOnly? To,
    bool IncludeClosedAccounts,
    string SnapshotJson);
