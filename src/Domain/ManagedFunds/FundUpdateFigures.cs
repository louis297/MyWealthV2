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

    /// <summary>Fund-limits R25: the last PIE day is before the quarter end.</summary>
    TaxTo,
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
    DateOnly? MultiRatePieTo,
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
    public const decimal ExampleAmount = 10_000m;

    /// <summary>R20: the years of the graph.</summary>
    public const int MaxYears = 10;

    /// <summary>R17: the figures of a quarter end that is ready (<see cref="FundUpdateQuarter.Readiness"/>).</summary>
    public static FundUpdateFigures Of(FundUpdateInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        var (end, first) = (inputs.QuarterEnd, inputs.Returns.Prices.FirstPriceDay
                                               ?? throw new DomainException("A managed fund has no fund update before its first price day."));
        var returns = new List<FundReturn>();

        // R13: whether the fund is a multi-rate PIE is asked for the quarter end, for each return.
        FundReturn Return(DateOnly? opening, DateOnly to)
        {
            var result = FundReturn.Of(inputs.Returns, opening?.AddDays(1), to, statedOn: end);
            returns.Add(result);
            return result;
        }

        FundReturn? Years(int years) => end.AddYears(-years) >= first ? Return(end.AddYears(-years), end) : null;

        var (pastYear, fiveYears) = (Years(1), Years(5));
        var years = YearEnds(first, end).Select(year => Return(year.AddYears(-1), year)).ToList();
        var lastTen = years.Count == MaxYears ? Years(MaxYears) : null;
        var sinceStart = lastTen is null ? Return(null, end) : null;
        var ofExample = pastYear ?? sinceStart!;
        var latest = lastTen ?? sinceStart!;

        var risk = RiskIndicator.Of(inputs.Returns.Prices, end);
        var stated = inputs.Settings is { StatedRiskCategory: { } category, StatedRiskBasis: { } basis } ? new StatedRisk(category, basis) : null;
        var figures = new FundUpdateFigures(
            end,
            inputs.NetAssetValue,
            decimal.Round(inputs.NetAssetValue, 0, MidpointRounding.AwayFromZero),
            inputs.ValuationComplete,
            inputs.StartDate,
            first,
            inputs.Returns.Tax?.MultiRatePieFrom,
            inputs.Returns.Tax?.MultiRatePieTo,
            latest.AfterTax.Status,
            ofExample.AfterTax.TaxFrom,
            Period(pastYear, 1),
            Period(fiveYears, 5),
            [.. years.Select(year => new FundYearReturn(year.To, year.AfterTax.Figure?.PlainPercent, year.BeforeTax.PlainPercent))],
            sinceStart is null ? null : SinceStartOf(first, sinceStart),
            Period(lastTen, MaxYears),
            FundChargesOfYear.Of(inputs.StartDate, end, inputs.Valuations, inputs.Charges, inputs.Assets.MoneyDecimals),
            ExampleOf(ofExample),
            FundAssetMix.Of(inputs.Assets),
            inputs.TargetMix,
            FundTopAssets.Of(inputs.Assets, inputs.NetAssetValue),
            risk,
            stated,
            IncompleteDays(inputs.Returns.Tax, returns),
            inputs.Returns.ErrorsOf([.. returns.SelectMany(result => result.PricingErrors).Select(error => error.Date), .. risk.PriceDays]),
            [],
            MissingOf(inputs));
        return figures with { Notes = NotesOf(figures, returns) };
    }

    /// <summary>R20: each 31 March on or before <paramref name="quarterEnd"/> whose whole year the fund had a price for, at most the last
    /// ten, the oldest first.</summary>
    private static IEnumerable<DateOnly> YearEnds(DateOnly firstPriceDay, DateOnly quarterEnd)
    {
        var last = FundChargesOfYear.LastMarch(quarterEnd);
        return Enumerable.Range(0, MaxYears).Select(back => last.AddYears(-back)).Where(year => year.AddYears(-1) >= firstPriceDay).Reverse();
    }

    private static FundPeriodReturn? Period(FundReturn? result, int years) => result is null
        ? null
        : new FundPeriodReturn(result.From, result.To, result.AfterTax.Figure?.AverageAnnualPercent(years), result.BeforeTax.AverageAnnualPercent(years));

    private static FundReturnSinceStart SinceStartOf(DateOnly firstPriceDay, FundReturn result)
    {
        var annualised = result.DayCount > FundReturnFigure.LongestPlainPeriod;
        return new FundReturnSinceStart(
            firstPriceDay, result.DayCount, annualised, result.AfterTax.Figure is { } afterTax ? Percent(afterTax) : null, Percent(result.BeforeTax));

        decimal Percent(FundReturnFigure figure) => annualised ? figure.PercentAYear(result.DayCount) : figure.PlainPercent;
    }

    /// <summary>R22: no fund charges a unit holder anything by the head, so the other charges are 0.</summary>
    private static FundReturnExample ExampleOf(FundReturn result)
    {
        return new FundReturnExample(
            ExampleAmount, result.From, result.To, Of(result.BeforeTax), result.BeforeTax.PlainPercent, 0m,
            result.AfterTax.Figure is { } afterTax ? Of(afterTax) : null);

        static decimal Of(FundReturnFigure figure) => decimal.Round(ExampleAmount * (figure.Factor - 1m), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>R29: the different days of the returns whose income left something out.</summary>
    private static int IncompleteDays(FundTaxHistory? tax, List<FundReturn> returns) =>
        tax?.Days.Count(day => !day.Complete && returns.Exists(result =>
            result.AfterTax.Status == FundReturnTaxStatus.Ok && day.Date >= result.From && day.Date <= result.To)) ?? 0;

    private static List<FundUpdateNote> NotesOf(FundUpdateFigures figures, List<FundReturn> returns)
    {
        var notes = new List<FundUpdateNote>();
        Add(FundUpdateNote.ReturnsFromUnitPrices, true);
        Add(FundUpdateNote.NoMarketIndex, true);
        Add(FundUpdateNote.TaxFrom, returns.Exists(result => result.AfterTax.TaxFrom > result.From));
        Add(FundUpdateNote.TaxTo, figures.MultiRatePieTo < figures.QuarterEnd);
        Add(FundUpdateNote.NoTax, figures.AfterTaxStatus == FundReturnTaxStatus.NoTaxSettings);
        Add(FundUpdateNote.TaxIncomplete, figures.IncompleteTaxDays > 0);
        notes.AddRange(figures.PricingErrors.Select(_ => FundUpdateNote.PricingError));
        Add(FundUpdateNote.ValueIncomplete, !figures.ValuationComplete || !figures.ActualMix.Complete);
        Add(FundUpdateNote.ChargesEstimated, figures.FundCharges.Estimate);
        Add(FundUpdateNote.ChargesIncomplete, !figures.FundCharges.Complete);
        Add(FundUpdateNote.ChargesOfUnderlyingFunds, true);
        Add(FundUpdateNote.RiskShortHistory, figures is { StatedRisk: null, RiskIndicator.Basis: RiskIndicatorBasis.FundReturnsShort });
        Add(FundUpdateNote.RiskNotAvailable, figures is { StatedRisk: null, RiskIndicator.Basis: RiskIndicatorBasis.NotAvailable });
        Add(FundUpdateNote.RiskStated, figures.StatedRisk is not null);
        Add(FundUpdateNote.MixUnknown, figures.ActualMix.Categories.Any(row => row.Category == FundAssetCategory.Unknown));
        Add(FundUpdateNote.MixOther, figures.ActualMix.Categories.Any(row => row.Category == FundAssetCategory.Other));
        Add(FundUpdateNote.Country, figures.TopAssets.Items.Any(item => item.Instrument is not null));
        return notes;

        void Add(FundUpdateNote note, bool applies)
        {
            if (applies)
            {
                notes.Add(note);
            }
        }
    }

    private static List<FundUpdateMissing> MissingOf(FundUpdateInputs inputs)
    {
        var settings = inputs.Settings;
        return
        [
            .. new (FundUpdateMissing What, bool Missing)[]
            {
                (FundUpdateMissing.SchemeName, settings?.SchemeName is null),
                (FundUpdateMissing.Description, settings?.Description is null),
                (FundUpdateMissing.RiskProfileUrl, settings?.RiskProfileUrl is null),
                (FundUpdateMissing.OfferRegisterUrl, settings?.OfferRegisterUrl is null),
                (FundUpdateMissing.KeyPersonnel, settings?.KeyPersonnel.Any(person => person.MonthsInPosition(inputs.QuarterEnd) is not null) != true),
                (FundUpdateMissing.TargetMix, inputs.TargetMix is null)
            }.Where(row => row.Missing).Select(row => row.What)
        ];
    }
}
