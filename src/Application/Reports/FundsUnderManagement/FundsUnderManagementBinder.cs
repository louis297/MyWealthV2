using System.Text.Json;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The parameters of the Funds Under Management Report (docs/features/funds-under-management-report.md R24, R26):
/// <c>{ from, to }</c> on a request and in the snapshot of an execution, both required and checked by the platform's
/// clock; <c>{ period }</c> on a schedule.
/// </summary>
public static class FundsUnderManagementBinder
{
    public const string Code = "funds-under-management";

    public const int MaxDays = 366;

    public const string TooLongMessage = "A period covers at most 366 days.";

    /// <summary>R24: a request by hand, or the snapshot of an execution; <paramref name="today"/> is the platform's UTC date.</summary>
    public static FundsUnderManagementBinding Bind(JsonElement parameters, DateOnly today) => new(default, default, string.Empty);
}

/// <summary>The bound period of the report and the snapshot an execution stores.</summary>
public sealed record FundsUnderManagementBinding(DateOnly From, DateOnly To, string SnapshotJson);
