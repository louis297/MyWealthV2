using System.Text.Json;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Reports;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// The parameters of the Customer Statement (docs/features/customer-statement.md R4, R5, R8): <c>{ customerId, from, to }</c>
/// on a request, all three required, and <c>{ customerId, period }</c> on a schedule.
/// </summary>
public static class CustomerStatementBinder
{
    public const string Code = "customer-statement";

    public const string NoCustodialAccountMessage = "A statement is made for a customer with an account held on the platform.";

    public const string NotValuedMessage = "The accounts of this customer have not been valued yet.";

    public const string PeriodRequiredMessage = "period is required.";

    public const string ScheduleDatesMessage = "A schedule of this report takes period, not from and to.";

    /// <summary>Binds the parameters of a request by hand or the snapshot of an execution.</summary>
    public static CustomerStatementBinding Bind(JsonElement parameters, DateOnly today) =>
        throw new NotImplementedException();

    /// <summary>R8: the parameters of a schedule, <c>customerId</c> and a schedule period, both required.</summary>
    public static CustomerStatementScheduleBinding BindSchedule(JsonElement parameters) =>
        throw new NotImplementedException();

    /// <summary>R8: the snapshot of a run of <paramref name="schedule"/> on <paramref name="runDay"/>.</summary>
    public static string RunSnapshot(CustomerStatementScheduleBinding schedule, DateOnly runDay) =>
        throw new NotImplementedException();

    /// <summary>R6: the period checked against the Customer.</summary>
    public static void EnsurePeriod(CustomerPeriod period) =>
        throw new NotImplementedException();

    /// <summary>R8: a schedule names a Customer with an account held on the platform.</summary>
    public static void EnsureSchedulable(CustomerPeriod period) =>
        throw new NotImplementedException();
}

/// <summary>The bound parameters of the Customer Statement and the snapshot that the execution stores.</summary>
public sealed record CustomerStatementBinding(Guid CustomerId, DateOnly From, DateOnly To, string SnapshotJson);

/// <summary>The bound parameters of a Customer Statement schedule and the snapshot that the schedule stores.</summary>
public sealed record CustomerStatementScheduleBinding(Guid CustomerId, SchedulePeriod Period, string SnapshotJson);
