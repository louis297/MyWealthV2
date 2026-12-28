using System.Text.Json;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.FundTaxStatement;

/// <summary>The generator of the Fund Tax Statement (docs/features/fund-tax-statements.md R17): one read at SNAPSHOT, then the content and
/// the PDF. A fund whose tax year is not final ends the execution <c>Refused</c>.</summary>
public sealed class FundTaxStatementReportGenerator(FundTaxStatementSourceReader sources, TimeProvider time) : IReportGenerator
{
    public string Code => FundTaxStatementReportRequests.ReportCode;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var generatedAt = time.GetUtcNow();
        var today = LedgerDay.Of(generatedAt);
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var binding = Tax.CustomerTaxYearParameters.Bind(parameters.RootElement, today);
        var read = await sources.ReadAsync(execution.TenantId, binding.CustomerId, binding.TaxYear, today, cancellationToken);
        return TradeConfirmationPdf.Render(FundTaxStatementReport.Build(read, generatedAt));
    }
}
