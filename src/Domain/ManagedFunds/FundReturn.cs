namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a fund return reads (docs/features/fund-update.md R10 to R14). <c>Tax</c> is <c>null</c> for a fund with no tax
/// settings, and <c>PricingErrors</c> are the days of the errors that the firm decided (R14).</summary>
public sealed record FundReturnInputs(FundPriceSeries Prices, FundTaxHistory? Tax = null, IReadOnlyList<DecidedPricingError>? PricingErrors = null)
{
    /// <summary>R14: the decided errors of the <paramref name="days"/> whose price was read, the earliest first.</summary>
    public IReadOnlyList<DecidedPricingError> ErrorsOf(IEnumerable<DateOnly> days)
    {
        var read = days.ToHashSet();
        return [.. (PricingErrors ?? []).Where(error => read.Contains(error.Date)).OrderBy(error => error.Date)];
    }
}

/// <summary>R14: a day of a pricing error that the firm decided: approved, applied or not material. The published price stays the price of
/// the day.</summary>
public sealed record DecidedPricingError(
    DateOnly Date, decimal PublishedPrice, decimal CorrectPrice, decimal ErrorPercent, PricingErrorStatus Status)
{
    /// <summary>A draft and a proposed error are not decided: the firm has not said yet what they are.</summary>
    public static readonly IReadOnlyList<PricingErrorStatus> Decided =
        [PricingErrorStatus.Approved, PricingErrorStatus.Applied, PricingErrorStatus.NotMaterial];
}

/// <summary>The tax of a fund that is a multi-rate PIE, as the return after tax reads it (R13): from which day, through which day its
/// income is attributed, each attribution, each applied quarter and the last PIE day, when the firm states one (fund-limits R25).</summary>
public sealed record FundTaxHistory(
    DateOnly MultiRatePieFrom, DateOnly? AttributedThrough, IReadOnlyList<AttributedDay> Days, IReadOnlyList<AppliedTaxQuarter> AppliedQuarters,
    DateOnly? MultiRatePieTo = null);

/// <summary>R13: whether the return after tax has a figure.</summary>
public enum FundReturnTaxStatus
{
    Ok = 0,

    /// <summary>The platform works out no tax of a fund that the firm does not state to be a multi-rate PIE.</summary>
    NoTaxSettings = 1,

    /// <summary>A day of the period waits for its income.</summary>
    NotAttributed = 2
}

/// <summary>The return after tax, for the model unit holder (R12, R13). Without a figure, every field after the status is empty.</summary>
public sealed record FundReturnAfterTax(
    FundReturnTaxStatus Status, FundReturnFigure? Figure, DateOnly? TaxFrom, int IncompleteDays, decimal? UnitsAtEnd, decimal? AccruedTax)
{
    public static FundReturnAfterTax None(FundReturnTaxStatus status) => new(status, null, null, 0, null, null);
}

/// <summary>A return of a period: its factor, and as a percentage; annualised when the period is longer than 366 days (R10, R11).</summary>
public sealed record FundReturnFigure(decimal Factor, decimal ReturnPercent, decimal? AnnualisedPercent)
{
    /// <summary>R11: 366 and not 365, so that a year with a 29 February is not annualised.</summary>
    public const int LongestPlainPeriod = 366;

    private const int DaysInAYear = 365;

    /// <summary>R10, R11: the return from <paramref name="opening"/> to <paramref name="closing"/> over <paramref name="dayCount"/>
    /// days.</summary>
    internal static FundReturnFigure Between(decimal opening, decimal closing, int dayCount)
    {
        var factor = decimal.Round(closing / opening, 10, MidpointRounding.AwayFromZero);
        return new FundReturnFigure(
            factor, Percent(factor, 4), dayCount > LongestPlainPeriod ? PercentOf(Math.Pow((double)factor, (double)DaysInAYear / dayCount), 4) : null);
    }

    /// <summary>R19: the plain return with the 2 decimals of a document, rounded once from the factor.</summary>
    public decimal PlainPercent => Percent(Factor, 2);

    /// <summary>R19, R20: the average annual compound return of a period of <paramref name="years"/> whole years, with 2 decimals.</summary>
    public decimal AverageAnnualPercent(int years) => PercentOf(Math.Pow((double)Factor, 1d / years), 2);

    /// <summary>R11, R20: the return as a return a year, with 2 decimals.</summary>
    public decimal PercentAYear(int dayCount) => PercentOf(Math.Pow((double)Factor, (double)DaysInAYear / dayCount), 2);

    /// <summary>A factor as a percentage, half away from zero.</summary>
    private static decimal Percent(decimal factor, int decimals) => decimal.Round((factor - 1m) * 100m, decimals, MidpointRounding.AwayFromZero);

    private static decimal PercentOf(double factor, int decimals) =>
        decimal.Round((decimal)((factor - 1d) * 100d), decimals, MidpointRounding.AwayFromZero);
}

/// <summary>
/// The return of a managed fund over a period of days (docs/features/fund-update.md R9 to R15): before tax the change of its published
/// unit price, and nothing else; after tax the same for the model unit holder. The one place that works a fund return out. Nothing of it is stored.
/// </summary>
public sealed record FundReturn(
    DateOnly From, DateOnly To, int DayCount, FundPriceOfDay Opening, FundPriceOfDay Closing, FundReturnFigure BeforeTax,
    FundReturnAfterTax AfterTax, IReadOnlyList<DecidedPricingError> PricingErrors)
{
    /// <summary>R9: the return from the end of the day before <paramref name="from"/> to the end of <paramref name="to"/>. With no
    /// <paramref name="from"/>, or one on or before the first price day, it runs from the first price day.
    /// R13: whether the fund is a multi-rate PIE is asked for <paramref name="statedOn"/>, the last day unless told otherwise: in the
    /// figures of a quarter it is the quarter end, so a year that ended before that day counts no tax (R20).</summary>
    public static FundReturn Of(FundReturnInputs inputs, DateOnly? from, DateOnly to, DateOnly? statedOn = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Prices.FirstPriceDay is not { } first || to < first)
        {
            throw new DomainException("A managed fund has no return before its first price day.");
        }

        var start = from is { } day && day > first ? day : first.AddDays(1);
        var openingDay = start.AddDays(-1);
        var dayCount = to.DayNumber - openingDay.DayNumber;
        var (opening, closing) = (inputs.Prices.PriceOf(openingDay), inputs.Prices.PriceOf(to));
        var afterTax = TaxedReturn(inputs.Tax, opening, closing, openingDay, to, statedOn ?? to, out var appliedDays);
        return new FundReturn(
            start, to, dayCount, opening, closing, FundReturnFigure.Between(opening.Price, closing.Price, dayCount),
            afterTax, inputs.ErrorsOf([opening.Date, closing.Date, .. appliedDays]));
    }

    /// <summary>R12, R13, with the <paramref name="appliedDays"/> of the quarters whose price was read.</summary>
    private static FundReturnAfterTax TaxedReturn(
        FundTaxHistory? tax, FundPriceOfDay opening, FundPriceOfDay closing, DateOnly openingDay, DateOnly to, DateOnly statedOn,
        out IReadOnlyList<DateOnly> appliedDays)
    {
        appliedDays = [];
        if (tax is null || tax.MultiRatePieFrom > statedOn)
        {
            return FundReturnAfterTax.None(FundReturnTaxStatus.NoTaxSettings);
        }

        // A period that ends before the first day of income waits for none, and no day after the last PIE day has any (fund-limits R25).
        var lastDayOfIncome = tax.MultiRatePieTo < to ? tax.MultiRatePieTo : to;
        if (tax.MultiRatePieFrom <= to && !(tax.AttributedThrough >= lastDayOfIncome))
        {
            return FundReturnAfterTax.None(FundReturnTaxStatus.NotAttributed);
        }

        var holder = ModelUnitHolder.Walk(openingDay, to, tax.Days, tax.AppliedQuarters, tax.MultiRatePieTo);
        appliedDays = [.. holder.Stretches.Where(stretch => stretch.AppliedDay is not null).Select(stretch => stretch.AppliedDay!.Value)];
        var value = ModelUnitHolder.Round((holder.Units * closing.Price) - holder.AccruedTax);
        var firstDay = openingDay.AddDays(1);
        return new FundReturnAfterTax(
            FundReturnTaxStatus.Ok,
            FundReturnFigure.Between(opening.Price, value, to.DayNumber - openingDay.DayNumber),
            tax.MultiRatePieFrom > firstDay ? tax.MultiRatePieFrom : firstDay,
            tax.Days.Count(day => !day.Complete && day.Date > openingDay && day.Date <= to),
            holder.Units,
            holder.AccruedTax);
    }
}
