using System.Text.Json;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The parameters of a report batch and of a schedule for every Customer (docs/features/report-batches.md R5, R8, R18,
/// R21), for the reports whose request names a Customer and two days: <c>{ from, to }</c> on a batch, both required,
/// checked by the platform's clock as a request by hand is; <c>{ period }</c> on a schedule for every Customer.
/// </summary>
public static class ReportBatchParameters
{
    public const string BatchCustomerMessage = "A batch names no customer.";

    public const string ScheduleCustomerMessage = "A schedule for every customer names no customer.";

    public const string PeriodRequiredMessage = "period is required.";

    public const string ScheduleDatesMessage = "A schedule of this report takes period, not from and to.";

    /// <summary>R5: the parameters of a batch by hand; <paramref name="today"/> is the platform's UTC date.</summary>
    public static ReportBatchBinding Bind(JsonElement parameters, DateOnly today) => throw new NotImplementedException();

    /// <summary>R18: the stored parameters of a schedule for every Customer, <c>{ period }</c>.</summary>
    public static string BindSchedule(JsonElement parameters) => throw new NotImplementedException();

    /// <summary>R21: the snapshot of the batch of a run of a schedule for every Customer on <paramref name="runDay"/>.</summary>
    public static ReportBatchBinding RunSnapshot(JsonElement scheduleParameters, DateOnly runDay) => throw new NotImplementedException();

    /// <summary>R8: the snapshot of the execution of one Customer, the one a request for that Customer would store.</summary>
    public static string ExecutionSnapshot(string batchSnapshotJson, Guid customerId) => throw new NotImplementedException();
}

/// <summary>The bound period of a batch and the snapshot the batch stores.</summary>
public sealed record ReportBatchBinding(DateOnly From, DateOnly To, string SnapshotJson);
