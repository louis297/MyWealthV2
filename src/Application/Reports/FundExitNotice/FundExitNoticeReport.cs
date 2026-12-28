using System.Globalization;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.FundExitNotice;

/// <summary>Fund-tax-statements R24: what the generator read for one notice: the tax line with its quarter, and the names.</summary>
public sealed record FundExitNoticeSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    IrdNumber? IrdNumber,
    bool IrdNumberHeld,
    string AccountName,
    string FundName,
    string Symbol,
    IrdNumber? FundIrdNumber,
    string Reference,
    string Currency,
    FundTaxLine Line);

/// <summary>Builds the content of a Fund Exit Notice from what was read (docs/features/fund-tax-statements.md R24). Every figure is a
/// stored field of the line; the attributed amount is to the cent.</summary>
public static class FundExitNoticeReport
{
    public const string Title = "Fund Exit Notice";

    public static TradeConfirmationContent Build(FundExitNoticeSources sources, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var details = sources.FirmDetails;
        var firm = details.Name ?? sources.TenantName;
        var (line, quarter) = (sources.Line, sources.Line.FundTaxQuarter);
        var days = $"from {FundTaxText.Day(quarter.From)} to {FundTaxText.Day(quarter.To)}";
        var income = UnitHolderTaxSummary.IncomeOf(line);
        return new TradeConfirmationContent(
            [firm, .. details.AddressLines, .. new[] { details.Contact, details.Note }.OfType<string>()],
            Title,
            [
                $"Customer: {sources.CustomerName}",
                FundTaxText.IrdNumberLine(sources.IrdNumber, sources.IrdNumberHeld, firm),
                $"Account: {sources.AccountName}",
                $"Fund: {sources.FundName} ({sources.Symbol})",
                $"IRD number of the fund: {sources.FundIrdNumber?.Digits ?? "not set"}",
                $"Reference: {sources.Reference}",
                $"Generated: {generatedAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} (UTC)"
            ],
            [
                new TradeConfirmationHeading("What happened"),
                new TradeConfirmationText(Happened(sources, days)),
                new TradeConfirmationHeading($"The quarter {days}"),
                new TradeConfirmationLines(
                [
                    new TradeConfirmationLine(income < 0m ? "Tax loss" : "Taxable income", Money(sources, Math.Abs(income))),
                    new TradeConfirmationLine("Rate on file for the quarter", $"{FundTaxText.Rate(line.RatePercent)}, {FundTaxText.Basis(line.RateBasis)}"),
                    new TradeConfirmationLine("Rate applied", FundTaxText.Rate(line.AppliedRatePercent!.Value)),
                    new TradeConfirmationLine("Tax paid by the fund on this income", Money(sources, 0m)),
                    new TradeConfirmationLine("Foreign tax credits", Money(sources, line.ForeignTaxCredits)),
                    new TradeConfirmationLine("Imputation credits", Money(sources, line.ImputationCredits)),
                    new TradeConfirmationLine("Other tax credits", Money(sources, 0m)),
                    new TradeConfirmationLine("RWT credits", Money(sources, 0m)),
                    new TradeConfirmationLine("Paid to Inland Revenue as tax when you left", Money(sources, line.Amount!.Value))
                ]),
                new TradeConfirmationText(
                    "This income was attributed to you and no tax was paid on it. It is yours to include in your tax return, with the credits shown."),
                .. line.Amount > 0m
                    ? [new TradeConfirmationText("You may claim the amount paid to Inland Revenue as a credit.")]
                    : Array.Empty<TradeConfirmationBlock>(),
                new TradeConfirmationText(
                    $"The Fund Tax Statement of tax year {quarter.TaxYear.ToString(CultureInfo.InvariantCulture)} will show this quarter with the rest of the year."),
                new TradeConfirmationText("This notice is not tax advice and not a form of Inland Revenue."),
                new TradeConfirmationText($"Check this against your own records. If it is not what you expect, tell {firm}."),
                new TradeConfirmationText("Every date is a UTC date.")
            ],
            sources.CustomerName,
            Title,
            CheckFailure: null);
    }

    private static string Happened(FundExitNoticeSources sources, string days)
    {
        var (line, quarter) = (sources.Line, sources.Line.FundTaxQuarter);
        var applied = $"When {sources.FundName} applied the tax of the quarter {days}, on {FundTaxText.Day(quarter.AppliedDay!.Value)}, ";
        return line.HeldBefore == 0m
            ? applied + "this account held no units of the fund. The fund treated you as having left and paid no tax on the income of that quarter."
            : applied +
              $"the {FundTaxText.Units(line.HeldBefore!.Value)} of this account were worth {Money(sources, line.Amount!.Value)}, which is not more than the tax of {Money(sources, line.Tax)} that the fund would have paid for you. The fund treated you as having left. It cancelled the units and pays their value to Inland Revenue as tax for you.";
    }

    private static string Money(FundExitNoticeSources sources, decimal value) => $"{FundTaxText.Amount(value)} {sources.Currency}";
}
