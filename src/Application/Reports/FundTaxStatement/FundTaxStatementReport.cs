using System.Globalization;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.FundTaxStatement;

/// <summary>Fund-tax-statements R17: what the generator read for one statement. <c>Rate</c> is the rate a quarter would use now;
/// <c>HoldsUnits</c>: the Customer has units of a fund of the Tenant now.</summary>
public sealed record FundTaxStatementSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    IrdNumber? IrdNumber,
    bool IrdNumberHeld,
    int TaxYear,
    InvestorRate Rate,
    bool HoldsUnits,
    IReadOnlyList<FundTaxStatementFund> Funds);

/// <summary>A tax summary with the names of its fund and of its Account.</summary>
public sealed record FundTaxStatementFund(
    string FundName, string Symbol, IrdNumber? FundIrdNumber, DateOnly MultiRatePieFrom, string AccountName, string Reference, UnitHolderTaxSummary Summary);

/// <summary>Builds the content of a Fund Tax Statement from what was read (docs/features/fund-tax-statements.md R17, R19 to R22, §4.3). It
/// forms no figure: it prints those of the summaries and of their lines.</summary>
public static class FundTaxStatementReport
{
    public const string Title = "Fund Tax Statement";

    private static readonly string[] RateColumns = ["Rate", "Income (NZD)", "Tax before credits", "Credits used", "Net tax"];

    private static readonly float[] RateWidths = [0.6f, 1f, 1f, 1f, 1f];

    private static readonly string[] QuarterColumns =
        ["Quarter", "Attributed (NZD)", "Rate", "Tax", "Foreign tax credits used", "Imputation credits used", "Net tax", "What the fund did"];

    private static readonly float[] QuarterWidths = [1.05f, 1.05f, 1f, 0.8f, 0.95f, 1f, 0.8f, 1.9f];

    public static TradeConfirmationContent Build(FundTaxStatementSources sources, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Funds.Any(fund => fund.Summary.NetTax != fund.Summary.GrossTax - fund.Summary.CreditsUsed))
        {
            // R17: by construction. A statement whose tax does not add up is a fault and is not made.
            throw new InvalidOperationException("The net tax of a tax summary is not its tax less the credits used.");
        }

        var details = sources.FirmDetails;
        var firm = details.Name ?? sources.TenantName;
        var year = sources.TaxYear.ToString(CultureInfo.InvariantCulture);
        List<TradeConfirmationBlock> blocks = [new TradeConfirmationHeading("About this statement")];
        blocks.AddRange(About(sources, firm).Select(statement => new TradeConfirmationText(statement)));
        if (sources.Funds.Count == 0)
        {
            blocks.Add(new TradeConfirmationText("No income of a managed fund was attributed to you in this tax year."));
        }
        else
        {
            blocks.Add(new TradeConfirmationHeading("Your funds"));
            blocks.AddRange(sources.Funds.SelectMany(OfFund));
        }

        if (sources.Funds.Count > 0 || sources.HoldsUnits)
        {
            blocks.Add(new TradeConfirmationHeading("Your rate"));
            blocks.Add(new TradeConfirmationText(RateOnFile(sources.Rate, firm)));
            blocks.Add(new TradeConfirmationText(
                $"Tell {firm} your rate at least once a year, and at once when it changes. A rate that you tell {firm} applies from the first day of the quarter in which you tell it."));
        }

        blocks.Add(new TradeConfirmationText($"Check this against your own records. If it is not what you expect, tell {firm}."));
        blocks.Add(new TradeConfirmationText("Every date is a UTC date. The tax year of a fund runs from 1 April to 31 March by UTC date."));
        return new TradeConfirmationContent(
            [firm, .. details.AddressLines, .. new[] { details.Contact, details.Note }.OfType<string>()],
            Title,
            [
                $"Customer: {sources.CustomerName}",
                FundTaxText.IrdNumberLine(sources.IrdNumber, sources.IrdNumberHeld, firm),
                $"Tax year: {year} (1 April {sources.TaxYear - 1} to 31 March {year})",
                $"Generated: {generatedAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} (UTC)"
            ],
            blocks,
            sources.CustomerName,
            $"{Title} {year}",
            CheckFailure: null);
    }

    /// <summary>R19: the statements of section 1, in their order.</summary>
    private static IEnumerable<string> About(FundTaxStatementSources sources, string firm)
    {
        var lines = sources.Funds.SelectMany(fund => fund.Summary.Lines).Select(line => TaxLineKinds.Of(line.Outcome!.Value)).ToHashSet();
        yield return
            $"This statement is not tax advice. It lists the income that a managed fund of {firm} attributed to you in the tax year, the tax the fund paid for you and the credits it used.";
        foreach (var fund in sources.Funds.DistinctBy(fund => fund.Summary.ManagedFundId))
        {
            yield return
                $"{firm} states that {fund.FundName} is a multi-rate portfolio investment entity (PIE) from {FundTaxText.Day(fund.MultiRatePieFrom)}. The tax year of the fund ends on 31 March.";
        }

        if (lines.Contains(TaxLineKind.Taxed))
        {
            yield return
                $"The fund taxed you at the rate {firm} had for you: the rate you told {firm}, or 28% when it had no rate or no IRD number for you.";
            yield return
                $"{firm} gives these figures to Inland Revenue. For a person who is a New Zealand tax resident, Inland Revenue works the tax on this income out again at the person's own rate when it assesses the income tax of the year, and charges or refunds the difference.";
        }

        if (lines.Contains(TaxLineKind.ZeroRated))
        {
            yield return
                "Income under \"Not taxed by the fund\" was attributed to you and no tax was paid on it. It is yours to include in your tax return, with the credits shown beside it.";
        }

        if (sources.Funds.Any(fund => fund.Summary.ExitPayment > 0m))
        {
            yield return
                "An amount under \"Paid to Inland Revenue as tax when you left\" is the value of units that were left when you were treated as having left the fund. It was paid as tax for you, and you may claim it as a credit.";
        }

        yield return "This statement is not a form of Inland Revenue.";
    }

    /// <summary>R20: the block of one tax summary.</summary>
    private static IEnumerable<TradeConfirmationBlock> OfFund(FundTaxStatementFund fund)
    {
        var summary = fund.Summary;
        yield return new TradeConfirmationSubheading($"Fund: {fund.FundName} ({fund.Symbol})");
        yield return new TradeConfirmationText($"IRD number of the fund: {fund.FundIrdNumber?.Digits ?? "not set"}");
        yield return new TradeConfirmationText($"Account: {fund.AccountName}");
        yield return new TradeConfirmationText($"Reference: {fund.Reference}");
        yield return new TradeConfirmationText($"Rate at the end of the year: {FundTaxText.Rate(summary.RateAtYearEnd)}");
        if (summary.RateChanged)
        {
            yield return new TradeConfirmationText("Your rate changed in the year.");
        }

        yield return new TradeConfirmationSubheading("Total for the year");
        yield return new TradeConfirmationLines(
        [
            Income(summary.AttributedIncome),
            new TradeConfirmationLine("Fees charged to you by the fund", Money(0m)),
            new TradeConfirmationLine("Tax before credits", Money(summary.GrossTax)),
            new TradeConfirmationLine("Foreign tax credits used", Money(summary.ForeignTaxCreditsUsed)),
            new TradeConfirmationLine("Imputation credits used", Money(summary.ImputationCreditsUsed)),
            new TradeConfirmationLine(summary.NetTax < 0m ? "Net tax credited to you" : "Net tax paid for you", Money(Math.Abs(summary.NetTax))),
            new TradeConfirmationLine("How the tax was taken", ByUnits(summary))
        ]);

        if (summary.ByRate.Count > 1)
        {
            yield return new TradeConfirmationSubheading("At each rate");
            yield return new TradeConfirmationTable(
                RateColumns,
                summary.ByRate.Select(rate => (IReadOnlyList<string>)
                [
                    FundTaxText.Rate(rate.RatePercent), FundTaxText.Amount(rate.AttributedIncome), FundTaxText.Amount(rate.GrossTax),
                    FundTaxText.Amount(rate.CreditsUsed), FundTaxText.Amount(rate.NetTax)
                ]).ToList(),
                RateWidths);
        }

        if (summary.ForeignTaxCreditsNotUsed > 0m)
        {
            yield return new TradeConfirmationText(
                $"Foreign tax credits the fund could not use: {Money(summary.ForeignTaxCreditsNotUsed)}. A fund cannot pay them out or carry them past the end of the tax year.");
        }

        if (summary.Lines.Any(line => TaxLineKinds.Of(line.Outcome!.Value) == TaxLineKind.ZeroRated))
        {
            yield return new TradeConfirmationSubheading("Not taxed by the fund");
            yield return new TradeConfirmationLines(
            [
                Income(summary.ZeroRatedIncome),
                new TradeConfirmationLine("Foreign tax credits", Money(summary.ZeroRatedForeignTaxCredits)),
                new TradeConfirmationLine("Imputation credits", Money(summary.ZeroRatedImputationCredits)),
                new TradeConfirmationLine("Other tax credits", Money(0m)),
                new TradeConfirmationLine("RWT credits", Money(0m)),
                .. summary.Lines.Any(line => line.Outcome == FundTaxLineOutcome.Exited)
                    ? [new TradeConfirmationLine("Paid to Inland Revenue as tax when you left", Money(summary.ExitPayment))]
                    : Array.Empty<TradeConfirmationLine>()
            ]);
        }

        yield return new TradeConfirmationSubheading("Each quarter");
        yield return new TradeConfirmationTable(QuarterColumns, summary.Lines.Select(Quarter).ToList(), QuarterWidths);
    }

    private static IReadOnlyList<string> Quarter(FundTaxLine line)
    {
        var taxed = TaxLineKinds.Of(line.Outcome!.Value) == TaxLineKind.Taxed;
        return
        [
            $"{FundTaxText.Day(line.FundTaxQuarter.From)} to {FundTaxText.Day(line.FundTaxQuarter.To)}",
            FundTaxText.Amount(UnitHolderTaxSummary.IncomeOf(line)),
            $"{FundTaxText.Rate(line.RatePercent)}, {FundTaxText.Basis(line.RateBasis)}",
            taxed ? FundTaxText.Amount(line.Tax) : "",
            taxed ? FundTaxText.Amount(line.ForeignTaxCreditsUsed) : "",
            taxed ? FundTaxText.Amount(line.ImputationCreditsUsed) : "",
            taxed ? FundTaxText.Amount(line.NetTax) : "",
            line.Units is > 0m
                ? $"{FundTaxText.Outcome(line.Outcome.Value)}: {FundTaxText.Units(line.Units.Value)} at {FundTaxText.Price(line.Price!.Value)} on {FundTaxText.Day(line.FundTaxQuarter.AppliedDay!.Value)}"
                : FundTaxText.Outcome(line.Outcome.Value)
        ];
    }

    private static TradeConfirmationLine Income(decimal amount) =>
        new(amount < 0m ? "Tax loss" : "Taxable income", Money(Math.Abs(amount)));

    private static string ByUnits(UnitHolderTaxSummary summary) => (summary.UnitsCancelled, summary.UnitsIssued) switch
    {
        (> 0m, > 0m) => $"By cancelling {FundTaxText.Units(summary.UnitsCancelled)} and issuing {FundTaxText.Units(summary.UnitsIssued)}.",
        (> 0m, _) => $"By cancelling {FundTaxText.Units(summary.UnitsCancelled)}.",
        (_, > 0m) => $"By issuing {FundTaxText.Units(summary.UnitsIssued)}.",
        _ => "No unit was cancelled or issued."
    };

    /// <summary>R21: the rate on file when the statement is made.</summary>
    private static string RateOnFile(InvestorRate rate, string firm) => rate.Basis switch
    {
        InvestorRateBasis.Notified =>
            $"The rate on file for you is {FundTaxText.Rate(rate.RatePercent)}, which you told {firm} on {FundTaxText.Day(rate.Notice!.NotifiedOn)}. If it is no longer the right rate for you, tell {firm}.",
        InvestorRateBasis.NotNotified => $"No rate is on file for you, so the fund uses 28%. Tell {firm} the rate that applies to you.",
        InvestorRateBasis.NoIrdNumber =>
            $"{firm} does not hold your IRD number, so the fund uses 28%. Give {firm} your IRD number and tell it the rate that applies to you.",
        _ => "Your tax residency on file is Overseas, so the fund uses 28%."
    };

    private static string Money(decimal value) => $"{FundTaxText.Amount(value)} NZD";
}
