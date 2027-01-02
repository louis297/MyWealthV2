using System.Globalization;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.Reports.FundTaxReturn;

/// <summary>Fund-tax-statements R41: what the generator read for one report: the tax year of the fund, each applied quarter of it with its
/// return figures, oldest first, and the records of the files made, oldest first.</summary>
public sealed record FundTaxReturnSources(
    IReadOnlyList<string> FirmBlock,
    string FundName,
    string Symbol,
    string Currency,
    IrdNumber? FundIrdNumber,
    DateOnly MultiRatePieFrom,
    FundTaxYear Year,
    IReadOnlyList<FundTaxReturnQuarter> Quarters,
    int HoldersWithoutIrdNumber,
    IReadOnlyList<InlandRevenueFile> Files);

public sealed record FundTaxReturnQuarter(FundTaxQuarter Quarter, QuarterReturnFigures Figures);

/// <summary>The content of a Fund Tax Return Report: its header and its four sections, in the blocks of the Performance Report.</summary>
public sealed record FundTaxReturnContent(
    IReadOnlyList<string> FirmBlock, IReadOnlyList<string> Header, IReadOnlyList<PerformanceSection> Sections, string FooterTitle);

/// <summary>
/// Builds the content of the Fund Tax Return Report from what was read (docs/features/fund-tax-statements.md R41). No I/O. It names no
/// Customer and no Account, and forms no figure: it prints those of the fund tax year and of the return figures of its quarters.
/// </summary>
public static class FundTaxReturnReport
{
    public const string Title = "Fund Tax Return Report";

    private const string AlwaysZero = "0.00";

    private static readonly string[] FigureColumns = ["Position", "Element of Inland Revenue", "Figure (NZD)"];

    private static readonly float[] FigureWidths = [1f, 4f, 1.2f];

    public static FundTaxReturnContent Build(FundTaxReturnSources sources, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var year = sources.Year;
        if (sources.Quarters.Any(row => row.Figures.NetTaxLiability != row.Quarter.TaxPayable)
            || year.TaxPaid != sources.Quarters.Sum(row => row.Figures.TaxLiability))
        {
            // R41: by construction. A report whose figures do not come to what the platform applied is a fault and is not made.
            throw new InvalidOperationException("The figures of the quarters do not come to the tax of the fund and of its year.");
        }

        var name = Year(year.TaxYear);
        return new FundTaxReturnContent(
            sources.FirmBlock,
            [
                $"Fund: {sources.FundName} ({sources.Symbol}), {sources.Currency}",
                $"IRD number of the fund: {sources.FundIrdNumber?.Digits ?? "not set"}",
                $"Stated to be a multi-rate PIE from: {FundTaxText.Day(sources.MultiRatePieFrom)}",
                $"Tax year: {name} (1 April {Year(year.TaxYear - 1)} to 31 March {name})",
                year.Final ? "Status: Final" : $"Status: Through {FundTaxText.Day(year.Through!.Value)}. The year is not final.",
                $"Generated: {Minute(generatedAt)} (UTC)"
            ],
            [
                new PerformanceSection("1. Each quarter", sources.Quarters.SelectMany(OfQuarter).ToList()),
                new PerformanceSection("2. The year", year.Final
                    ? OfYear(sources)
                    : [new PerformanceText($"The year is not final. A quarter of tax year {name} is not applied yet.")]),
                new PerformanceSection("3. Files made", Files(sources.Files)),
                new PerformanceSection("4. What to know about these figures",
                [
                    new PerformanceText(
                        "Every figure is a sum of the tax lines and of the income that the platform stored for this fund. The names and the positions are those of Inland Revenue's layout for a PIE return, version 1.4 of February 2026."),
                    new PerformanceText(
                        "A unit holder who left the fund in a quarter is counted at 0% for that quarter, with the income and the credits as their own."),
                    new PerformanceText(
                        "Amounts are rounded to the cent line by line. Position 11 of a quarter is rounded from the income of the fund, and positions 16 to 18 from its unit holders, so the two can differ by a few cents."),
                    new PerformanceText("Days are UTC dates."),
                    new PerformanceText("The platform files nothing and pays nothing. That a file was made does not say that it was filed.")
                ])
            ],
            $"{Title}, {sources.FundName}, {name}");
    }

    private static IEnumerable<PerformanceBlock> OfQuarter(FundTaxReturnQuarter row)
    {
        var (quarter, figures) = (row.Quarter, row.Figures);
        yield return new PerformanceText($"{FundTaxText.Day(quarter.From)} to {FundTaxText.Day(quarter.To)}", Heading: true);
        yield return new PerformanceText(
            $"Applied on the pricing day {FundTaxText.Day(quarter.AppliedDay!.Value)}, at a price of {FundTaxText.Price(quarter.Price!.Value)}.");
        yield return new PerformanceTable(
            FigureColumns,
            [
                ["5", "Period end date", FundTaxText.Day(figures.PeriodEnd)],
                Figure("6", "Total investment asset value", figures.TotalInvestmentAssetValue),
                Figure("7", "Gross income", figures.GrossIncome),
                Figure("8", "Deductible expenses", figures.DeductibleExpenses),
                Figure("9", "Net income/loss", figures.NetIncome),
                Figure("11", "Combined income/loss", figures.CombinedIncome),
                Figure("16", "Taxable income", figures.TaxableIncome),
                Figure("17", "Taxable loss", figures.TaxableLoss),
                Figure("18", "Income/loss not attributed taxed at top PIR", figures.IncomeNotAttributed),
                Figure("19", "Income/loss of exited zero-rate investors", figures.IncomeOfExitedInvestors),
                Figure("21", "Total income to attribute", figures.TotalIncomeToAttribute),
                Figure("22", "Total loss to attribute", figures.TotalLossToAttribute),
                Figure("23", "Income attributed to 0% PIR", figures.Zero.Income),
                Figure("24", "Loss attributed to 0% PIR", figures.Zero.Loss),
                Figure("25", "Income attributed to low PIR", figures.Low.Income),
                Figure("26", "Loss attributed to low PIR", figures.Low.Loss),
                Figure("27", "Income attributed to mid PIR", figures.Mid.Income),
                Figure("28", "Loss attributed to mid PIR", figures.Mid.Loss),
                Figure("29", "Income attributed to top PIR", figures.Top.Income),
                Figure("30", "Loss attributed to top PIR", figures.Top.Loss),
                Figure("31", "Tax liability/credit", figures.TaxLiability),
                Figure("32", "Zero-rated exited investor's tax payment for exit period", figures.ExitedInvestorsTaxPayment),
                Figure("33", "Net tax liability/credit", figures.NetTaxLiability),
                Figure("34", "Foreign tax credit", figures.ForeignTaxCredit),
                Figure("36", "Imputation credit", figures.ImputationCredit),
                [
                    "10, 12 to 15, 20, 35, 37",
                    "Land class income and losses; formation loss used; investor expenses less credits for fees; other tax credits; resident withholding tax",
                    AlwaysZero
                ]
            ],
            FigureWidths);
        yield return new PerformanceText($"Tax payable of the quarter: {FundTaxText.Amount(quarter.TaxPayable!.Value)}");
        yield return new PerformanceText($"Payment due on: {FundTaxText.Day(figures.ReturnDueOn)}");
        yield return new PerformanceText($"Payment: {Payment(quarter)}");
        yield return new PerformanceText(
            $"Lines: units cancelled {Lines(quarter, FundTaxLineOutcome.UnitsCancelled)}, units issued {Lines(quarter, FundTaxLineOutcome.UnitsIssued)}, nothing to adjust {Lines(quarter, FundTaxLineOutcome.NothingToAdjust)}, not taxed at a rate of 0% {Lines(quarter, FundTaxLineOutcome.ZeroRated)}, had left the fund {Lines(quarter, FundTaxLineOutcome.Exited)}.");
        if (figures.IncomeNotAttributed != 0m)
        {
            yield return new PerformanceText(
                $"Position 18 is not 0.00: {figures.UnattributedAmount.ToString("#,0.00######", CultureInfo.InvariantCulture)} of the income of this quarter was attributed to nobody. The platform worked out no tax on it.");
        }

        if (quarter.ReleaseReason is { } reason)
        {
            yield return new PerformanceText(
                $"This quarter was held and released: {figures.IncompleteDays.Count.ToString(CultureInfo.InvariantCulture)} of its days were not complete. {reason}");
        }
    }

    private static List<PerformanceBlock> OfYear(FundTaxReturnSources sources)
    {
        var year = sources.Year;
        return
        [
            new PerformanceTable(
                FigureColumns,
                [
                    ["5", "Period end date", FundTaxText.Day(year.To)],
                    ["6", "Total number of certificates", Count(year.CertificateCount)],
                    Figure("7", "Total income/loss", year.TotalIncome),
                    Figure("8", "Total tax credits used", year.TotalTaxCreditsUsed),
                    Figure("9", "PIE tax paid / credited", year.TaxPaid),
                    Figure("10", "Taxable income/loss taxed at low and/or mid rate(s)", year.LowerRates.AttributedIncome),
                    Figure("11", "PIE tax paid / credited at low and/or mid rate(s)", year.LowerRates.NetTax),
                    Figure("12", "Total tax credits on income at low and/or mid rate(s)", year.LowerRates.CreditsAttributed),
                    Figure("13", "Zero-rated exited investor taxable income/loss", year.ZeroRatedIncome),
                    Figure("14", "Total zero-rated attributed foreign tax credits", year.ZeroRatedForeignTaxCredits),
                    Figure("16", "Total zero-rated attributed IC tax credits", year.ZeroRatedImputationCredits),
                    Figure("18", "Zero-rated exited investor's tax payment for exit period", year.ExitedInvestorsTaxPayment),
                    ["15, 17", "Total zero-rated attributed other/MAC tax credits, and RWT tax credits", AlwaysZero]
                ],
                FigureWidths),
            new PerformanceTable(
                ["Rate at the end of the year", "Certificates"],
                year.Summaries.GroupBy(summary => summary.RateAtYearEnd).OrderByDescending(rate => rate.Key)
                    .Select(rate => (IReadOnlyList<string>)[FundTaxText.Rate(rate.Key), Count(rate.Count())]).ToList(),
                [2f, 1f]),
            new PerformanceText($"Unit holders with no IRD number stored: {Count(sources.HoldersWithoutIrdNumber)}")
        ];
    }

    private static List<PerformanceBlock> Files(IReadOnlyList<InlandRevenueFile> files) => files.Count == 0
        ? [new PerformanceText("No file was made for this tax year.")]
        :
        [
            new PerformanceTable(
                ["File", "Period end", "Lines", "Made by", "Made at (UTC)", "SHA-256"],
                files.Select(file => (IReadOnlyList<string>)
                [
                    KindOf(file.Kind), FundTaxText.Day(file.PeriodEnd), Count(file.Lines), file.MadeByName, Minute(file.MadeAt),
                    Convert.ToHexStringLower(file.Sha256)[..12]
                ]).ToList(),
                [1.6f, 1f, 0.6f, 1.6f, 1.3f, 1.2f])
        ];

    private static string KindOf(InlandRevenueFileKind kind) => kind switch
    {
        InlandRevenueFileKind.PeriodicReturn => "Periodic return",
        InlandRevenueFileKind.AnnualReconciliation => "Annual reconciliation",
        _ => "Investor certificates"
    };

    private static string Payment(FundTaxQuarter quarter) => quarter switch
    {
        { PaymentRecordedAt: { } at } => $"recorded on {FundTaxText.Day(DateOnly.FromDateTime(at.UtcDateTime))}",
        { PaymentStatus: FundTaxPaymentStatus.Due, PaidAmount: not 0m } => $"recorded in part, {FundTaxText.Amount(quarter.Outstanding)} outstanding",
        { PaymentStatus: FundTaxPaymentStatus.Due } => "not recorded",
        _ => "none to make"
    };

    private static string[] Figure(string position, string element, decimal value) => [position, element, FundTaxText.Amount(value)];

    private static string Lines(FundTaxQuarter quarter, FundTaxLineOutcome outcome) => Count(quarter.Lines.Count(line => line.Outcome == outcome));

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Year(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Minute(DateTimeOffset at) => at.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
