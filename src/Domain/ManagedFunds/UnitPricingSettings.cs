namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// A row of the pricing settings of a managed fund with a unit (docs/features/fund-units.md R9–R12): the weekdays it is
/// priced on, the decimals of a price and of a number of units, and the move beyond which a price is held. The first row
/// has no <see cref="EffectiveFrom"/> and holds from the fund's first day. A row in effect never changes.
/// </summary>
public class UnitPricingSettings : BaseAuditableEntity
{
    public const int MaxDecimals = 8;

    public const int StartingPriceDecimals = 4;
    public const int StartingUnitDecimals = 4;
    public const decimal StartingPriceMoveLimitPercent = 5m;

    public const string DecimalsRule = "must be a whole number from 0 to 8.";
    public const string PriceMoveLimitMessage = "PriceMoveLimitPercent must be above 0 and at most 100, with at most 2 decimal places.";
    public const string EffectiveFromMessage = "EffectiveFrom must be after today (UTC).";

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

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R10: the row that is stored when the units of the fund are set up.</summary>
    public static UnitPricingSettings First(ManagedFund fund, UnitPricingTerms terms) => throw new NotImplementedException();

    /// <summary>R11: a row from <paramref name="effectiveFrom"/>, a day after <paramref name="today"/>.</summary>
    public static UnitPricingSettings From(ManagedFund fund, DateOnly effectiveFrom, UnitPricingTerms terms, DateOnly today) =>
        throw new NotImplementedException();

    /// <summary>R11: the first row, or one whose first day is on or before <paramref name="today"/>.</summary>
    public bool IsInEffect(DateOnly today) => throw new NotImplementedException();

    /// <summary>R11: replaces the whole of a pending row.</summary>
    public void Change(DateOnly effectiveFrom, UnitPricingTerms terms, DateOnly today) => throw new NotImplementedException();

    /// <summary>R11: refuses the delete of a row in effect.</summary>
    public void EnsureDeletable(DateOnly today) => throw new NotImplementedException();

    /// <summary>R10: the row of <paramref name="day"/> among the <paramref name="rows"/> of one fund.</summary>
    public static UnitPricingSettings On(IEnumerable<UnitPricingSettings> rows, DateOnly day) => throw new NotImplementedException();

    /// <summary>R12: whether <paramref name="day"/> is a pricing day by this row, which is the row of that day.</summary>
    public bool IsPricingDay(DateOnly day) => throw new NotImplementedException();
}
