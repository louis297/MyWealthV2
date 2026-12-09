using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>The generator of the Trade Confirmation (trade-confirmation R15–R24).</summary>
public sealed class CustomerTradeConfirmationReportGenerator : IReportGenerator
{
    public string Code => CustomerTradeConfirmationReportRequests.ReportCode;

    public Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
