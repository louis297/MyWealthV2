namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// A row of the pricing settings of a managed fund with a unit (docs/features/fund-units.md R9–R12): the weekdays it is
/// priced on, the decimals of a price and of a number of units, and the move beyond which a price is held; and the cut-off
/// and the two minimums of dealing (docs/features/fund-dealing.md R4); and the threshold and the least compensation of a pricing
/// error (docs/features/fund-pricing-errors.md R4). The first row has no <see cref="EffectiveFrom"/> and
/// holds from the fund's first day. A row in effect never changes.
/// </summary>
public class UnitPricingSettings : BaseAuditableEntity
{
    public const int MaxDecimals = 8;

    public const int StartingPriceDecimals = 4;
    public const int StartingUnitDecimals = 4;
    public const decimal StartingPriceMoveLimitPercent = 5m;

    /// <summary>Fund-dealing R4: 02:00 UTC.</summary>
    public static readonly TimeOnly StartingCutOffTime = new(2, 0);

    /// <summary>Fund-pricing-errors R4.</summary>
    public const decimal StartingPricingErrorThresholdPercent = 0.30m;

    public const string PriceDecimalsMessage = "PriceDecimals must be a whole number from 0 to 8.";
    public const string UnitDecimalsMessage = "UnitDecimals must be a whole number from 0 to 8.";
    public const string PriceMoveLimitMessage = "PriceMoveLimitPercent must be above 0 and at most 100, with at most 2 decimal places.";
    public const string PricingErrorThresholdMessage =
        "PricingErrorThresholdPercent must be above 0 and at most 100, with at most 2 decimal places.";
    public const string CutOffTimeMessage = "CutOffTime must be a time of day in UTC as HH:mm, from 00:00 to 23:59.";
    public const string EffectiveFromMessage = "EffectiveFrom must be after today (UTC).";
    public const string LaunchPriceLostMessage = "The launch price of the fund rounds to 0 at this number of decimal places.";

    private UnitPricingSettings()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    /// <summary>The first day of the row; <c>null</c> on the first row of the fund (R10).</summary>
    public DateOnly? EffectiveFrom { get; private set; }

    public PricingWeekdays PricingWeekdays { get; private set; } = PricingWeekdays.MondayToFriday;

    public int PriceDecimals { get; private set; }

    public int UnitDecimals { get; private set; }

    public decimal PriceMoveLimitPercent { get; private set; }

    /// <summary>Fund-dealing R4: the cut-off of each pricing day of the row, a time of day in UTC.</summary>
    public TimeOnly CutOffTime { get; private set; }

    /// <summary>Fund-dealing R4: 0 is no minimum. Application holds the decimals of the base currency.</summary>
    public decimal MinimumApplicationAmount { get; private set; }

    /// <summary>Fund-dealing R4: 0 is no minimum.</summary>
    public decimal MinimumHoldingUnits { get; private set; }

    /// <summary>Fund-pricing-errors R4: the difference between a published price and the correct one, as a percentage of the
    /// correct one, at which a pricing error reaches the materiality threshold.</summary>
    public decimal PricingErrorThresholdPercent { get; private set; } = StartingPricingErrorThresholdPercent;

    /// <summary>Fund-pricing-errors R4: a loss of an account below it is not compensated; 0 is no minimum.</summary>
    public decimal MinimumCompensationAmount { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R10: the row that is stored when the units of the fund are set up.</summary>
    public static UnitPricingSettings First(ManagedFund fund, UnitPricingTerms terms) => New(fund, null, terms);

    /// <summary>R11: a row from <paramref name="effectiveFrom"/>, a day after <paramref name="today"/>.</summary>
    public static UnitPricingSettings From(ManagedFund fund, DateOnly effectiveFrom, UnitPricingTerms terms, DateOnly today)
    {
        EnsureAfterToday(effectiveFrom, today);
        return New(fund, effectiveFrom, terms);
    }

    /// <summary>R11: the first row, or one whose first day is on or before <paramref name="today"/>.</summary>
    public bool IsInEffect(DateOnly today) => EffectiveFrom is not { } from || from <= today;

    /// <summary>R11: replaces the whole of a pending row of <paramref name="fund"/>.</summary>
    public void Change(ManagedFund fund, DateOnly effectiveFrom, UnitPricingTerms terms, DateOnly today)
    {
        EnsurePending(today);
        EnsureAfterToday(effectiveFrom, today);
        Apply(fund, terms);
        EffectiveFrom = effectiveFrom;
    }

    /// <summary>R11: refuses the change and the delete of a row in effect.</summary>
    public void EnsurePending(DateOnly today)
    {
        if (IsInEffect(today))
        {
            throw new UnitPricingSettingsInEffectException();
        }
    }

    /// <summary>R10: the row of <paramref name="day"/> among the <paramref name="rows"/> of one fund.</summary>
    public static UnitPricingSettings On(IEnumerable<UnitPricingSettings> rows, DateOnly day) =>
        rows.Where(row => row.EffectiveFrom is not { } from || from <= day)
            .MaxBy(row => row.EffectiveFrom ?? DateOnly.MinValue)
        ?? throw new DomainException("A fund with a unit has a first row of pricing settings.");

    /// <summary>R12: whether <paramref name="day"/> is a pricing day by this row, which is the row of that day.</summary>
    public bool IsPricingDay(DateOnly day) => PricingWeekdays.Contains(day);

    private static UnitPricingSettings New(ManagedFund fund, DateOnly? effectiveFrom, UnitPricingTerms terms)
    {
        ArgumentNullException.ThrowIfNull(fund);
        var row = new UnitPricingSettings
        {
            PublicId = Guid.NewGuid(),
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            EffectiveFrom = effectiveFrom
        };
        row.Apply(fund, terms);
        return row;
    }

    private void Apply(ManagedFund fund, UnitPricingTerms terms)
    {
        ArgumentNullException.ThrowIfNull(fund);
        ArgumentNullException.ThrowIfNull(terms);
        if (terms.PriceDecimals is < 0 or > MaxDecimals)
        {
            throw new DomainException(PriceDecimalsMessage);
        }

        if (terms.UnitDecimals is < 0 or > MaxDecimals)
        {
            throw new DomainException(UnitDecimalsMessage);
        }

        if (!IsMoveLimit(terms.PriceMoveLimitPercent))
        {
            throw new DomainException(PriceMoveLimitMessage);
        }

        if (!IsCutOffTime(terms.CutOffTime))
        {
            throw new DomainException(CutOffTimeMessage);
        }

        if (terms.MinimumApplicationAmount < 0m)
        {
            throw new DomainException("MinimumApplicationAmount must be 0 or more.");
        }

        if (!IsMinimumHolding(terms.MinimumHoldingUnits, terms.UnitDecimals))
        {
            throw new DomainException(MinimumHoldingUnitsMessage(terms.UnitDecimals));
        }

        if (!fund.HasLaunchPriceAt(terms.PriceDecimals))
        {
            throw new DomainException(LaunchPriceLostMessage);
        }

        if (!IsPricingErrorThreshold(terms.PricingErrorThresholdPercent))
        {
            throw new DomainException(PricingErrorThresholdMessage);
        }

        if (terms.MinimumCompensationAmount < 0m)
        {
            throw new DomainException("MinimumCompensationAmount must be 0 or more.");
        }

        PricingWeekdays = terms.PricingWeekdays;
        PriceDecimals = terms.PriceDecimals;
        UnitDecimals = terms.UnitDecimals;
        PriceMoveLimitPercent = terms.PriceMoveLimitPercent;
        CutOffTime = terms.CutOffTime;
        MinimumApplicationAmount = terms.MinimumApplicationAmount;
        MinimumHoldingUnits = terms.MinimumHoldingUnits;
        PricingErrorThresholdPercent = terms.PricingErrorThresholdPercent;
        MinimumCompensationAmount = terms.MinimumCompensationAmount;
    }

    /// <summary>Fund-dealing R4: 0 or more, with at most the unit decimals of the row.</summary>
    public static bool IsMinimumHolding(decimal units, int unitDecimals) => units >= 0m && decimal.Round(units, unitDecimals) == units;

    public static string MinimumHoldingUnitsMessage(int unitDecimals) =>
        $"MinimumHoldingUnits must be 0 or more, with at most {unitDecimals} decimal places.";

    /// <summary>Fund-dealing R4: a whole minute.</summary>
    private static bool IsCutOffTime(TimeOnly time) => time.Ticks % TimeSpan.TicksPerMinute == 0;

    /// <summary>R9: above 0 and at most 100, with at most 2 decimals.</summary>
    public static bool IsMoveLimit(decimal percent) => IsPercent(percent);

    /// <summary>Fund-pricing-errors R4: above 0 and at most 100, with at most 2 decimals.</summary>
    public static bool IsPricingErrorThreshold(decimal percent) => IsPercent(percent);

    private static bool IsPercent(decimal percent) => percent is > 0m and <= 100m && decimal.Round(percent, 2) == percent;

    private static void EnsureAfterToday(DateOnly effectiveFrom, DateOnly today)
    {
        if (effectiveFrom <= today)
        {
            throw new DomainException(EffectiveFromMessage);
        }
    }
}
