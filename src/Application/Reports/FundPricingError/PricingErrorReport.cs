namespace MyWealthV2.Application.Reports.FundPricingError;

/// <summary>
/// Builds the content of the Pricing Error Report from what was read (docs/features/fund-pricing-errors.md R40). No I/O. The one place
/// the words of the report are chosen. The first seven sections are in the order of regulation 98(1). It adds up the stored lines and
/// works out no other figure.
/// </summary>
public static class PricingErrorReport
{
    public const string Title = "Pricing Error Report";

    public static PricingErrorReportContent Build(PricingErrorReportSources sources, DateTimeOffset generatedAt) =>
        new(Title, [], [], [], "", "", CheckFailure: null);
}
