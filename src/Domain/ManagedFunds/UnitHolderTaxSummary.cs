using System.Globalization;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R3: whether a line that is applied was taxed by the fund.</summary>
public enum TaxLineKind
{
    /// <summary>Units were cancelled or issued for its tax, or nothing was to adjust.</summary>
    Taxed = 0,

    /// <summary>The unit holder notified 0%, or had left: a tax of 0 and no credit used, whatever the line stores.</summary>
    ZeroRated = 1
}

/// <summary>Fund-tax-statements R3: the kind of an outcome.</summary>
public static class TaxLineKinds
{
    public static TaxLineKind Of(FundTaxLineOutcome outcome) =>
        outcome is FundTaxLineOutcome.ZeroRated or FundTaxLineOutcome.Exited ? TaxLineKind.ZeroRated : TaxLineKind.Taxed;
}

/// <summary>Fund-tax-statements R11: the taxed lines at one rate.</summary>
public sealed record TaxAtRate(decimal RatePercent, decimal AttributedIncome, decimal GrossTax, decimal CreditsUsed, decimal NetTax);

/// <summary>Fund-tax-statements R11: the taxed lines below the highest rate, with the credits that were attributed, used or
/// not.</summary>
public sealed record TaxAtLowerRates(decimal AttributedIncome, decimal NetTax, decimal CreditsAttributed);

/// <summary>
/// The tax summary of a unit holder: the tax lines of one Account in one managed fund for one tax year, summed
/// (docs/features/fund-tax-statements.md R3, R9 to R11, R13, R14). In NZD. Worked out when it is asked for and stored nowhere: every
/// line of an applied quarter stays as it is. This is the one place that sums: each read, each document and each file calls it.
/// </summary>
public sealed record UnitHolderTaxSummary
{
    private UnitHolderTaxSummary()
    {
    }

    public required int ManagedFundId { get; init; }

    public required int AccountId { get; init; }

    /// <summary>The Customer of the Account.</summary>
    public required int CustomerUserId { get; init; }

    public required int TaxYear { get; init; }

    /// <summary>R3: quarter 4 of the tax year is applied. Until then this is the year so far.</summary>
    public required bool Final { get; init; }

    /// <summary>The last day of the latest quarter it reads.</summary>
    public required DateOnly Through { get; init; }

    /// <summary>The lines, oldest first.</summary>
    public required IReadOnlyList<FundTaxLine> Lines { get; init; }

    /// <summary>R10: over every line, each to the cent; below 0 it is a loss.</summary>
    public required decimal AttributedIncome { get; init; }

    public required decimal GrossTax { get; init; }

    public required decimal ForeignTaxCreditsUsed { get; init; }

    public required decimal ImputationCreditsUsed { get; init; }

    public decimal CreditsUsed => ForeignTaxCreditsUsed + ImputationCreditsUsed;

    /// <summary>R10: above 0 it was paid for the unit holder, below 0 it was credited to them.</summary>
    public required decimal NetTax { get; init; }

    /// <summary>R10: in a final year, what the fund could not use.</summary>
    public required decimal ForeignTaxCreditsNotUsed { get; init; }

    /// <summary>R10: with the two credits below it, the unit holder's own to return.</summary>
    public required decimal ZeroRatedIncome { get; init; }

    public required decimal ZeroRatedForeignTaxCredits { get; init; }

    public required decimal ZeroRatedImputationCredits { get; init; }

    /// <summary>R10: the value of a holding that was cancelled whole when the unit holder had left.</summary>
    public required decimal ExitPayment { get; init; }

    public required decimal UnitsCancelled { get; init; }

    public required decimal UnitsIssued { get; init; }

    /// <summary>R11: the rate of the latest taxed line; 0 with none.</summary>
    public required decimal RateAtYearEnd { get; init; }

    /// <summary>R11: the lines that are not of who had left have more than one rate.</summary>
    public required bool RateChanged { get; init; }

    /// <summary>R11: the taxed lines at each rate, lowest first.</summary>
    public required IReadOnlyList<TaxAtRate> ByRate { get; init; }

    /// <summary>R11: none when the taxed lines have one rate or there is none.</summary>
    public required TaxAtLowerRates? LowerRates { get; init; }

    /// <summary>R10: the attributed amount of a line as every sum and every document takes it: to the cent.</summary>
    public static decimal IncomeOf(FundTaxLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return FundTaxRules.Money(line.AttributedAmount);
    }

    /// <summary>R9 to R11: the summary of <paramref name="lines"/>, with their quarters: those of one Account in one fund for one tax
    /// year, all of applied quarters. <paramref name="final"/>: the fund tax year is. The only way to build one.</summary>
    public static UnitHolderTaxSummary From(IReadOnlyCollection<FundTaxLine> lines, bool final)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            throw new DomainException("A tax summary has a tax line.");
        }

        if (lines.Any(line => line.FundTaxQuarter.Status != FundTaxQuarterStatus.Applied))
        {
            throw new DomainException("A tax summary reads the lines of applied quarters only.");
        }

        if (lines.Select(line => (line.FundTaxQuarter.ManagedFundId, line.AccountId, line.FundTaxQuarter.TaxYear)).Distinct().Count() > 1)
        {
            throw new DomainException("A tax summary is of one account in one fund for one tax year.");
        }

        var ordered = lines.OrderBy(line => line.FundTaxQuarter.From).ToList();
        var latest = ordered[^1];
        var taxed = ordered.Where(line => KindOf(line) == TaxLineKind.Taxed).ToList();
        var zeroRated = ordered.Where(line => KindOf(line) == TaxLineKind.ZeroRated).ToList();
        var foreignTaxUsed = taxed.Sum(line => line.ForeignTaxCreditsUsed);
        return new UnitHolderTaxSummary
        {
            ManagedFundId = latest.FundTaxQuarter.ManagedFundId,
            AccountId = latest.AccountId,
            CustomerUserId = latest.CustomerUserId,
            TaxYear = latest.FundTaxQuarter.TaxYear,
            Final = final,
            Through = latest.FundTaxQuarter.To,
            Lines = ordered,
            AttributedIncome = ordered.Sum(IncomeOf),
            GrossTax = taxed.Sum(line => line.Tax),
            ForeignTaxCreditsUsed = foreignTaxUsed,
            ImputationCreditsUsed = taxed.Sum(line => line.ImputationCreditsUsed),
            NetTax = taxed.Sum(line => line.NetTax),
            ForeignTaxCreditsNotUsed = taxed.Sum(line => line.ForeignTaxCredits) - foreignTaxUsed,
            ZeroRatedIncome = zeroRated.Sum(IncomeOf),
            ZeroRatedForeignTaxCredits = zeroRated.Sum(line => line.ForeignTaxCredits),
            ZeroRatedImputationCredits = zeroRated.Sum(line => line.ImputationCredits),
            ExitPayment = ordered.Where(line => line.Outcome == FundTaxLineOutcome.Exited).Sum(line => line.Amount!.Value),
            UnitsCancelled = ordered.Where(line => line.Outcome is FundTaxLineOutcome.UnitsCancelled or FundTaxLineOutcome.Exited)
                .Sum(line => line.Units!.Value),
            UnitsIssued = ordered.Where(line => line.Outcome == FundTaxLineOutcome.UnitsIssued).Sum(line => line.Units!.Value),
            RateAtYearEnd = taxed.LastOrDefault()?.RatePercent ?? 0m,
            RateChanged = ordered.Where(line => line.Outcome != FundTaxLineOutcome.Exited).Select(line => line.RatePercent).Distinct().Count() > 1,
            ByRate = AtEachRate(taxed),
            LowerRates = AtLowerRates(taxed)
        };
    }

    private static TaxLineKind KindOf(FundTaxLine line) => TaxLineKinds.Of(line.Outcome!.Value);

    private static List<TaxAtRate> AtEachRate(IEnumerable<FundTaxLine> taxed) =>
        taxed.GroupBy(line => line.RatePercent)
            .OrderBy(rate => rate.Key)
            .Select(rate => new TaxAtRate(
                rate.Key, rate.Sum(IncomeOf), rate.Sum(line => line.Tax),
                rate.Sum(line => line.ForeignTaxCreditsUsed + line.ImputationCreditsUsed), rate.Sum(line => line.NetTax)))
            .ToList();

    private static TaxAtLowerRates? AtLowerRates(IReadOnlyCollection<FundTaxLine> taxed)
    {
        var lower = taxed.Where(line => line.RatePercent < taxed.Max(other => other.RatePercent)).ToList();
        return lower.Count == 0
            ? null
            : new TaxAtLowerRates(
                lower.Sum(IncomeOf), lower.Sum(line => line.NetTax), lower.Sum(line => line.ForeignTaxCredits + line.ImputationCredits));
    }
}

/// <summary>Fund-tax-statements R11: what names a tax summary to the Customer and to Inland Revenue: the code the Customer pays in
/// with, a hyphen and the tax year. The same whenever it is read, and one per summary of a fund.</summary>
public static class CertificateReference
{
    public static string Of(DepositReference depositReference, int taxYear)
    {
        ArgumentNullException.ThrowIfNull(depositReference);
        return string.Create(CultureInfo.InvariantCulture, $"{depositReference.Value}-{taxYear}");
    }
}
