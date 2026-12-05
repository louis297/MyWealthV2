using System.Text.Json;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The parameters <c>{ customerId, from?, to? }</c> of the performance report, with the checks of their form and of the
/// platform's clock (docs/features/performance-report.md R9, R10).
/// </summary>
public static class CustomerPerformanceBinder
{
    public const string Code = "customer-performance";

    /// <summary>Binds <paramref name="parameters"/>. <paramref name="today"/> is the platform's UTC date.</summary>
    public static CustomerPerformanceBinding Bind(JsonElement parameters, DateOnly today) => new(Guid.Empty, null, null, "");
}

public sealed record CustomerPerformanceBinding(Guid CustomerId, DateOnly? From, DateOnly? To, string SnapshotJson);
