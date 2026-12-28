using System.Globalization;
using System.Text;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R37: a unit holder of a tax year as the certificates name them.</summary>
public sealed record InvestorCertificate(string Reference, UnitHolderTaxSummary Summary, UnitHolderParticulars Holder);

/// <summary>
/// The three files of a multi-rate PIE in the layout of Inland Revenue's file upload specification, version 1.4 of February 2026
/// (docs/features/fund-tax-statements.md R34 to R38): the one place that knows it. ASCII, comma delimited, no header line and no quoting,
/// each line ended by a line feed. It forms no figure.
/// </summary>
public static class InlandRevenueFileLayout
{
    /// <summary>R37: what stands for an IRD number of an investor that is not stored.</summary>
    public const string NoIrdNumber = "000000000";

    /// <summary>R38: what stands for a name or an address that is empty.</summary>
    public const string NotHeld = "Not held";

    public const int NameSize = 74;
    public const int LongTextSize = 255;

    private const string OtherCharacters = "!#@%$&^()*_+-={}|;:'<>?./";
    private const string DefaultCountry = "NZ";
    private const string Zero = "0.00";

    /// <summary>R35: the 37 fields of the return of a quarter, for a fund with no notified foreign investor.</summary>
    public static string PeriodicReturn(string fundName, IrdNumber fundNumber, QuarterReturnFigures figures)
    {
        ArgumentNullException.ThrowIfNull(fundNumber);
        ArgumentNullException.ThrowIfNull(figures);
        return Line(
            "IR852", "0003", Clean(fundName, NameSize), fundNumber.Digits, Date(figures.PeriodEnd), Number(figures.TotalInvestmentAssetValue),
            Number(figures.GrossIncome), Number(figures.DeductibleExpenses), Number(figures.NetIncome), Zero, Number(figures.CombinedIncome), Zero, Zero,
            Zero, Zero, Number(figures.TaxableIncome), Number(figures.TaxableLoss), Number(figures.IncomeNotAttributed),
            Number(figures.IncomeOfExitedInvestors), Zero, Number(figures.TotalIncomeToAttribute), Number(figures.TotalLossToAttribute),
            Number(figures.Zero.Income), Number(figures.Zero.Loss), Number(figures.Low.Income), Number(figures.Low.Loss), Number(figures.Mid.Income),
            Number(figures.Mid.Loss), Number(figures.Top.Income), Number(figures.Top.Loss), Number(figures.TaxLiability),
            Number(figures.ExitedInvestorsTaxPayment), Number(figures.NetTaxLiability), Number(figures.ForeignTaxCredit), Zero,
            Number(figures.ImputationCredit), Zero);
    }

    /// <summary>R36: the 18 fields of the annual reconciliation.</summary>
    public static string AnnualReconciliation(string fundName, IrdNumber fundNumber, FundTaxYear year)
    {
        ArgumentNullException.ThrowIfNull(fundNumber);
        ArgumentNullException.ThrowIfNull(year);
        return Line(
            "IR853", "0004", Clean(fundName, NameSize), fundNumber.Digits, Date(year.To), year.CertificateCount.ToString(CultureInfo.InvariantCulture),
            Number(year.TotalIncome), Number(year.TotalTaxCreditsUsed), Number(year.TaxPaid), Number(year.LowerRates.AttributedIncome),
            Number(year.LowerRates.NetTax), Number(year.LowerRates.CreditsAttributed), Number(year.ZeroRatedIncome),
            Number(year.ZeroRatedForeignTaxCredits), Zero, Number(year.ZeroRatedImputationCredits), Zero, Number(year.ExitedInvestorsTaxPayment));
    }

    /// <summary>R37: a line of 30 fields for each certificate, by their references. The one text of the platform with the IRD numbers of
    /// unit holders in full, apart from their own documents.</summary>
    public static string InvestorCertificates(
        string fundName, IrdNumber fundNumber, DateOnly periodEnd, IReadOnlyCollection<InvestorCertificate> certificates)
    {
        ArgumentNullException.ThrowIfNull(fundNumber);
        ArgumentNullException.ThrowIfNull(certificates);
        return string.Concat(certificates.OrderBy(certificate => certificate.Reference, StringComparer.Ordinal).Select(certificate =>
        {
            var (summary, holder) = (certificate.Summary, certificate.Holder);
            return Line(
                "PIEC", "IR854", "0005", Clean(fundName, NameSize), fundNumber.Digits, Date(periodEnd), Clean(holder.Name, NameSize),
                holder.IrdNumber?.Digits ?? NoIrdNumber, certificate.Reference, Number(summary.RateAtYearEnd), summary.RateChanged ? "Y" : "N",
                Number(summary.AttributedIncome), Number(summary.CreditsUsed), Number(summary.NetTax), Number(summary.LowerRates?.AttributedIncome ?? 0m),
                Number(summary.LowerRates?.NetTax ?? 0m), Number(summary.LowerRates?.CreditsAttributed ?? 0m), Number(summary.ZeroRatedIncome),
                Number(summary.ZeroRatedForeignTaxCredits), Zero, Number(summary.ZeroRatedImputationCredits), Zero, Number(summary.ExitPayment),
                holder.DateOfBirth is { } born ? Date(born) : "", Clean(string.Join(' ', holder.AddressLines), LongTextSize),
                holder.Country ?? DefaultCountry, Email(holder.Email), "", "0", Zero);
        }));
    }

    /// <summary>R34: the name of the file: the return type, the unit symbol with letters and digits only, and the period end.</summary>
    public static string FileName(InlandRevenueFileKind kind, string symbol, DateOnly periodEnd)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var type = kind switch
        {
            InlandRevenueFileKind.PeriodicReturn => "IR852",
            InlandRevenueFileKind.AnnualReconciliation => "IR853",
            _ => "IR854"
        };
        return $"{type}-{string.Concat(symbol.Where(char.IsAsciiLetterOrDigit))}-{Date(periodEnd)}.csv";
    }

    /// <summary>R38: a text with the characters the layout takes: a letter with a mark as its plain letter, any other character as a space,
    /// runs of spaces as one, cut to <paramref name="size"/>.</summary>
    public static string Clean(string text, int size)
    {
        ArgumentNullException.ThrowIfNull(text);
        var plain = text.Normalize(NormalizationForm.FormD)
            .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            .Select(character => IsTaken(character) ? character : ' ');
        var words = string.Concat(plain).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var cleaned = string.Join(' ', words);
        return cleaned.Length == 0 ? NotHeld : cleaned[..Math.Min(size, cleaned.Length)].TrimEnd();
    }

    /// <summary>An address with a character the layout does not take is left out: cleaned, it would be the address of nobody.</summary>
    private static string Email(string email) => email.Length <= LongTextSize && email.All(IsTaken) ? email : "";

    private static bool IsTaken(char character) => char.IsAsciiLetterOrDigit(character) || OtherCharacters.Contains(character, StringComparison.Ordinal);

    private static string Line(params string[] fields) => string.Join(',', fields) + "\n";

    private static string Number(decimal value) => value == 0m ? Zero : value.ToString(Zero, CultureInfo.InvariantCulture);

    private static string Date(DateOnly day) => day.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
}
