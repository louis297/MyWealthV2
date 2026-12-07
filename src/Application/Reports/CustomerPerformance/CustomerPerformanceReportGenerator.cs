using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerPerformance;

/// <summary>
/// The Performance Report (docs/features/performance-report.md R12 to R15): the names, one read of the performance of
/// the Customer over the period of the snapshot, then the content and the PDF. A date that was not sent has the default
/// of the read when the job runs. It reads no stored valuation, no rate and no Transaction of its own, and writes nothing
/// but the result file the job stores. A refused period, or a Customer with no performance to read, fails the execution.
/// </summary>
public sealed class CustomerPerformanceReportGenerator(
    IApplicationDbContext db,
    ICustomerPerformance performance,
    ICurrencyCatalog currencies,
    TimeProvider time) : IReportGenerator
{
    public string Code => CustomerPerformanceBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var generatedAt = time.GetUtcNow();
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var snapshot = CustomerPerformanceBinder.Bind(parameters.RootElement, LedgerDay.Of(generatedAt));
        var tenant = await db.Tenants.AsNoTracking()
                         .SingleOrDefaultAsync(row => row.Id == execution.TenantId, cancellationToken)
                     ?? throw new InvalidOperationException("Tenant was not found.");
        var customer = await db.Users.AsNoTracking()
                           .SingleOrDefaultAsync(
                               row => row.PublicId == snapshot.CustomerId
                                      && row.TenantId == execution.TenantId
                                      && row.Role == UserRole.Customer,
                               cancellationToken)
                       ?? throw new InvalidOperationException("Customer is not in scope.");
        var accounts = await db.Accounts.AsNoTracking()
            .Where(row => row.TenantId == execution.TenantId && row.CustomerId == customer.Id)
            .OrderBy(row => row.Created)
            .ThenBy(row => row.Id)
            .Select(row => new { row.PublicId, row.Name, row.CustodyMode })
            .ToListAsync(cancellationToken);

        // R13: the platform time just before the one read is the instant the figures were read.
        var readAt = time.GetUtcNow();
        var read = await performance.ForPeriodAsync(customer, snapshot.From, snapshot.To, cancellationToken);
        if (read.Status != CustomerPerformanceStatus.Ok || read.Return is null)
            throw new InvalidOperationException($"The customer has no performance to read: {read.Status}.");

        var instrumentIds = read.Return.Flows.Where(flow => flow.InstrumentId is not null).Select(flow => flow.InstrumentId!.Value).Distinct().ToList();
        var symbols = await db.Instruments.AsNoTracking()
            .Where(row => instrumentIds.Contains(row.PublicId))
            .ToDictionaryAsync(row => row.PublicId, row => row.Symbol, cancellationToken);

        var names = new CustomerPerformanceNames(
            tenant.Name,
            customer.Name,
            accounts.ToDictionary(row => row.PublicId, row => row.Name),
            accounts.Where(row => row.CustodyMode == CustodyMode.External).Select(row => row.Name).ToList(),
            symbols,
            currencies.List().ToDictionary(currency => currency.Code, currency => currency.DecimalPlaces, StringComparer.Ordinal));
        return CustomerPerformancePdf.Render(CustomerPerformanceReport.Build(read, names, snapshot, generatedAt, readAt));
    }
}
