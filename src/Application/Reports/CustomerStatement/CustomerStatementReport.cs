using MyWealthV2.Application.Performance;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// The content of the Customer Statement (docs/features/customer-statement.md §4.3, §4.4). No I/O. The one place the
/// words of the statement are chosen.
/// </summary>
public static class CustomerStatementReport
{
    public const string Title = "Customer Statement";

    public const string NotAvailable = "not available";

    public static CustomerStatementContent Build(
        CustomerPerformanceRead read,
        CustomerStatementSources sources,
        CustomerStatementBinding snapshot,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt) =>
        throw new NotImplementedException();
}
