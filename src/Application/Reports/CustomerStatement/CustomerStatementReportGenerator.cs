using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>The generator of the Customer Statement (customer-statement R9–R13).</summary>
public sealed class CustomerStatementReportGenerator : IReportGenerator
{
    public string Code => CustomerStatementBinder.Code;

    public Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
