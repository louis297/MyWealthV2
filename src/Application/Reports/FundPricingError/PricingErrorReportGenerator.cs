using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.FundPricingError;

/// <summary>The generator of the Pricing Error Report (docs/features/fund-pricing-errors.md R40): reads the error as it is when the job
/// runs, builds the content and prints it. An error that is gone or is a draft again, and figures that do not add up, end the execution
/// with the message, and no file is written.</summary>
public sealed class PricingErrorReportGenerator(PricingErrorReportSourceReader sources, TimeProvider time) : IReportGenerator
{
    public string Code => PricingErrorReportBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var id = PricingErrorReportBinder.Bind(parameters.RootElement);
        var read = await sources.ReadAsync(execution.TenantId, id, cancellationToken)
                   ?? throw PricingErrorReportBinder.Failure(
                       PricingErrorReportBinder.Field, "The pricing error of this report was deleted, or it is a draft again.");
        var content = PricingErrorReport.Build(read, time.GetUtcNow());
        return content.CheckFailure is { } failure
            ? throw PricingErrorReportBinder.Failure("report", failure)
            : PricingErrorReportPdf.Render(content);
    }
}
