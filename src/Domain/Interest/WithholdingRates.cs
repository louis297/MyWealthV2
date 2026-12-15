namespace MyWealthV2.Domain.Interest;

/// <summary>
/// Interest-run R4: the withholding rates for individuals, from Inland Revenue's pages read 2026-11-22. They change
/// only with an amendment to that spec. Due-diligence-entities R37: a company has rates and a default of its own, from
/// Inland Revenue's "Using the right resident withholding tax rate", read 2026-12-15.
/// </summary>
public static class WithholdingRates
{
    /// <summary>The RWT rates an individual may choose.</summary>
    public static IReadOnlyList<decimal> Elective { get; } = [10.5m, 17.5m, 30m, 33m, 39m];

    /// <summary>RWT when the IRD number is held and no rate was chosen.</summary>
    public const decimal Default = 33m;

    /// <summary>Due-diligence-entities R37: the RWT rates a company may choose.</summary>
    public static IReadOnlyList<decimal> CompanyElective { get; } = [28m, 33m, 39m];

    /// <summary>Due-diligence-entities R37: RWT of a company when the IRD number is held and no rate was chosen.</summary>
    public const decimal CompanyDefault = 28m;

    /// <summary>RWT when the IRD number is not held.</summary>
    public const decimal NonDeclaration = 45m;

    /// <summary>NRWT on interest where no double tax agreement applies.</summary>
    public const decimal NonResident = 15m;

    /// <summary>Dividends R33: RWT on a dividend, one rate for every New Zealand Customer.</summary>
    public const decimal DividendRwt = 33m;

    /// <summary>Dividends R33: NRWT on a New Zealand company's dividend where no double tax agreement applies.</summary>
    public const decimal DividendNrwt = 30m;

    public static bool IsElective(decimal ratePercent) => Elective.Contains(ratePercent);

    /// <summary>Due-diligence-entities R37: the rates a Customer of <paramref name="holderKind"/> may choose.</summary>
    public static IReadOnlyList<decimal> RatesFor(HolderKind? holderKind) =>
        holderKind == HolderKind.Company ? CompanyElective : Elective;

    /// <summary>Due-diligence-entities R38: a kind of holder that may choose <paramref name="ratePercent"/>: none for a rate
    /// of a person, <c>Company</c> for a rate only a company may choose. A rate nobody may choose gives none.</summary>
    public static HolderKind? KindThatMayChoose(decimal ratePercent) =>
        !Elective.Contains(ratePercent) && CompanyElective.Contains(ratePercent) ? HolderKind.Company : null;

    /// <summary>Due-diligence-entities R37: the rate when none is chosen and the IRD number is held.</summary>
    public static decimal DefaultFor(HolderKind? holderKind) => holderKind == HolderKind.Company ? CompanyDefault : Default;

    /// <summary>R4 for the three attributes of a tax profile.</summary>
    public static Withholding For(
        TaxResidency residency, bool irdNumberHeld, decimal? rwtRatePercent, HolderKind? holderKind = null) =>
        residency switch
        {
            TaxResidency.Overseas => new Withholding(TaxKind.Nrwt, NonResident, WithholdingBasis.NonResident),
            _ when !irdNumberHeld => new Withholding(TaxKind.Rwt, NonDeclaration, WithholdingBasis.NonDeclaration),
            _ when rwtRatePercent is { } rate => new Withholding(TaxKind.Rwt, rate, WithholdingBasis.Elected),
            _ => new Withholding(TaxKind.Rwt, DefaultFor(holderKind), WithholdingBasis.Default)
        };

    /// <summary>R4 for a stored or not-provided profile, of a Customer of <paramref name="holderKind"/> (none: no due
    /// diligence record).</summary>
    public static Withholding For(CustomerTaxProfile profile, HolderKind? holderKind = null) =>
        For(profile.TaxResidency, profile.IrdNumberHeld, profile.RwtRatePercent, holderKind);
}
