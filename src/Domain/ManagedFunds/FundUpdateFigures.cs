namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What the figures of a quarter end rest on (docs/features/fund-update.md R17). The settings and the target mix are
/// <c>null</c> for a fund that has none.</summary>
public sealed record FundUpdateInputs(
    DateOnly QuarterEnd,
    DateOnly StartDate,
    FundReturnInputs Returns,
    decimal NetAssetValue,
    bool ValuationComplete,
    FundAssetsOfDay Assets,
    IReadOnlyList<FundValueOfDay> Valuations,
    IReadOnlyList<FundChargeOfDay> Charges,
    FundTargetInvestmentMix? TargetMix,
    FundUpdateSettings? Settings);

/// <summary>A return of a document over a period of whole years, as a return a year (R19, R20). <c>AfterTaxPercent</c> is <c>null</c> when the
/// return after tax has no figure.</summary>
public sealed record FundPeriodReturn(DateOnly From, DateOnly To, decimal? AfterTaxPercent, decimal BeforeTaxPercent);

/// <summary>The plain return of a year to 31 March (R20).</summary>
public sealed record FundYearReturn(DateOnly YearEnd, decimal? AfterTaxPercent, decimal BeforeTaxPercent);

/// <summary>The return since the first price day; a return a year when <c>Annualised</c> (R20).</summary>
public sealed record FundReturnSinceStart(
    DateOnly FirstPriceDay, int DayCount, bool Annualised, decimal? AfterTaxPercent, decimal BeforeTaxPercent);

/// <summary>What an amount in the fund came to over a period (R22).</summary>
public sealed record FundReturnExample(
    decimal Amount, DateOnly From, DateOnly To, decimal ReturnAfterCharges, decimal ReturnPercent, decimal OtherCharges, decimal? ReturnAfterTax);

/// <summary>R27: the risk category that the firm worked out itself, and what it rests on.</summary>
public sealed record StatedRisk(int Category, string Basis);

/// <summary>What a document says beside its figures (R29), in the order it is printed.</summary>
public enum FundUpdateNote
{
    ReturnsFromUnitPrices = 1,
    NoMarketIndex,
    TaxFrom,
    NoTax,
    TaxIncomplete,

    /// <summary>Once per entry of <see cref="FundUpdateFigures.PricingErrors"/>.</summary>
    PricingError,
    ValueIncomplete,
    ChargesEstimated,
    ChargesIncomplete,
    ChargesOfUnderlyingFunds,
    RiskShortHistory,
    RiskNotAvailable,
    RiskStated,
    MixUnknown,
    MixOther,
    Country
}

/// <summary>What a document prints as "Not stated" (R29), in its order.</summary>
public enum FundUpdateMissing
{
    SchemeName = 1,
    Description,
    RiskProfileUrl,
    OfferRegisterUrl,
    KeyPersonnel,
    TargetMix
}

/// <summary>
/// The figures of a managed fund at a quarter end (docs/features/fund-update.md R17 to R29): everything a fund update prints and the read
/// answers. Worked out when they are read; nothing is stored. <see cref="FundReturn"/> works out every return.
/// </summary>
public sealed record FundUpdateFigures(
    DateOnly QuarterEnd,
    decimal NetAssetValue,
    decimal TotalValue,
    bool ValuationComplete,
    DateOnly StartDate,
    DateOnly FirstPriceDay,
    DateOnly? MultiRatePieFrom,
    FundReturnTaxStatus AfterTaxStatus,
    DateOnly? TaxFrom,
    FundPeriodReturn? PastYear,
    FundPeriodReturn? FiveYears,
    IReadOnlyList<FundYearReturn> YearlyReturns,
    FundReturnSinceStart? SinceStart,
    FundPeriodReturn? LastTenYears,
    FundChargesOfYear FundCharges,
    FundReturnExample Example,
    FundAssetMix ActualMix,
    FundTargetInvestmentMix? TargetMix,
    FundTopAssets TopAssets,
    RiskIndicator RiskIndicator,
    StatedRisk? StatedRisk,
    int IncompleteTaxDays,
    IReadOnlyList<DecidedPricingError> PricingErrors,
    IReadOnlyList<FundUpdateNote> Notes,
    IReadOnlyList<FundUpdateMissing> Missing)
{
    /// <summary>R17: the figures of a quarter end that is ready (<see cref="FundUpdateQuarter.Readiness"/>).</summary>
    public static FundUpdateFigures Of(FundUpdateInputs inputs) => new(
        default, 0m, 0m, false, default, default, null, default, null, null, null, [], null, null,
        new FundChargesOfYear(default, default, 0, false, false, 0m, 0m, 0m, null, null, null, null, null),
        new FundReturnExample(0m, default, default, 0m, 0m, 0m, null), new FundAssetMix(0m, [], false, [], [], false), null, new FundTopAssets(null, []),
        new RiskIndicator(null, null, 0, default, default, default, []), null, 0, [], [], []);
}
