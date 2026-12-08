using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// The Customer Statement (docs/features/customer-statement.md R9–R13): the snapshot bound again with the clock of the
/// job, one read of the performance of the Customer, the sources of the statement, then the content and the PDF. A period
/// the read refuses, a Customer with no performance to read, and figures that do not add up (R11) fail the execution,
/// and no file is written. It writes nothing but the result file the job stores.
/// </summary>
public sealed class CustomerStatementReportGenerator(
    IApplicationDbContext db,
    ICustomerPerformance performance,
    CustomerStatementSourceReader sources,
    TimeProvider time) : IReportGenerator
{
    public string Code => CustomerStatementBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var generatedAt = time.GetUtcNow();
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var snapshot = CustomerStatementBinder.Bind(parameters.RootElement, LedgerDay.Of(generatedAt));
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

        // R10 (a), R13: the platform time just before the one read is the instant the figures were read.
        var readAt = time.GetUtcNow();
        var read = await performance.ForPeriodAsync(customer, snapshot.From, snapshot.To, cancellationToken);
        if (read.Status != CustomerPerformanceStatus.Ok || read.Return is null)
            throw new InvalidOperationException($"The customer has no performance to read: {read.Status}.");

        var content = CustomerStatementReport.Build(
            read, await sources.ReadAsync(tenant, customer, read, snapshot, cancellationToken), snapshot, generatedAt, readAt);

        // R11: a statement that does not add up is not given to a Customer.
        if (content.CheckFailure is { } failure)
            throw new InvalidOperationException(failure);

        return CustomerStatementPdf.Render(content);
    }
}
