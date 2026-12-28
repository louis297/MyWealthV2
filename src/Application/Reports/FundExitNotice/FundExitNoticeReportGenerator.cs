using FluentValidation.Results;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FundExitNotice;

/// <summary>The generator of the Fund Exit Notice (docs/features/fund-tax-statements.md R24). A line that is not found ends the execution
/// <c>Refused</c>.</summary>
public sealed class FundExitNoticeReportGenerator(FundExitNoticeSourceReader sources, TimeProvider time) : IReportGenerator
{
    public const string NotFoundMessage = "The line of this notice was not found.";

    public string Code => FundExitNoticeReportRequests.ReportCode;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var snapshot = FundExitNoticeSnapshot.TryParse(execution.ParametersJson) ?? throw NotFound();
        var read = await sources.ReadAsync(execution.TenantId, snapshot, cancellationToken) ?? throw NotFound();
        return TradeConfirmationPdf.Render(FundExitNoticeReport.Build(read, time.GetUtcNow()));
    }

    private static ValidationException NotFound() => new([new ValidationFailure("FundTaxLine", NotFoundMessage)]);
}
