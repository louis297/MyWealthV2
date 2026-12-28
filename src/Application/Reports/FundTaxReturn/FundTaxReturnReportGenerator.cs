using System.Text.Json;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.FundTaxReturn;

/// <summary>The generator of the Fund Tax Return Report (docs/features/fund-tax-statements.md R41): one read at SNAPSHOT, then the content and
/// the PDF. Figures that do not add up are a fault, and no file is written.</summary>
public sealed class FundTaxReturnReportGenerator(FundTaxReturnSourceReader sources, TimeProvider time) : IReportGenerator
{
    public string Code => FundTaxReturnBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var (managedFundId, taxYear) = FundTaxReturnBinder.Bind(parameters.RootElement);
        var read = await sources.ReadAsync(execution.TenantId, managedFundId, taxYear, cancellationToken);
        return Render(FundTaxReturnReport.Build(read, time.GetUtcNow()));
    }

    /// <summary>A4 landscape, with the layout of the reports of the firm: the firm block at the left of the header, the fund at the right, in
    /// two columns of the same number of lines.</summary>
    public static byte[] Render(FundTaxReturnContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var lines = Math.Max(content.FirmBlock.Count, content.Header.Count);
        return CustomerPerformancePdf.Render(
            FundTaxReturnReport.Title, [.. Side(content.FirmBlock, lines), .. Side(content.Header, lines)], content.Sections, content.FirmBlock[0],
            content.FooterTitle, footerStatus: null);
    }

    private static IEnumerable<string> Side(IReadOnlyList<string> text, int lines) => text.Concat(Enumerable.Repeat("", lines - text.Count));
}
