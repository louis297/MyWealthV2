using FluentValidation.Results;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustomerPricingErrorNotice;

/// <summary>The generator of the Pricing Error Notice (docs/features/fund-pricing-errors.md R38): reads the compensation line of the
/// snapshot, builds the content and prints it. A line that is not found ends the execution <c>Refused</c>.</summary>
public sealed class CustomerPricingErrorNoticeReportGenerator(PricingErrorNoticeSourceReader sources, TimeProvider time) : IReportGenerator
{
    public const string NotFoundMessage = "The compensation of this document was not found.";

    public string Code => CustomerPricingErrorNoticeReportRequests.ReportCode;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var snapshot = PricingErrorNoticeSnapshot.TryParse(execution.ParametersJson) ?? throw NotFound();
        var read = await sources.ReadAsync(execution.TenantId, snapshot, cancellationToken) ?? throw NotFound();
        return TradeConfirmationPdf.Render(PricingErrorNoticeReport.Build(read, time.GetUtcNow()));
    }

    private static ValidationException NotFound() => new([new ValidationFailure("CompensationLine", NotFoundMessage)]);
}
