namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The pricing of one managed fund for one pricing day (docs/features/fund-units.md R20–R31): the figures it was worked out
/// from, what holds it back, and how a person settled it. A record that is <see cref="UnitPriceStatus.Published"/> or
/// <see cref="UnitPriceStatus.NotPriced"/> never changes.
/// </summary>
public class UnitPrice : BaseAuditableEntity
{
    public const int ReasonMaxLength = 500;

    /// <summary>The highest net asset value and the highest price that the stored columns hold.</summary>
    public const decimal MaxNetAssetValue = 99_999_999_999_999.9999m;
    public const decimal MaxPrice = 9_999_999_999m;

    public const string NotHeldMessage = "This price is not held.";
    public const string IncompleteMessage = "The net asset value of this day is incomplete. State a value or pass the day over.";
    public const string NoValueMessage = "No price above 0 was worked out for this day. State a value or pass the day over.";
    public const string NoUnitOnIssueMessage = "No unit is on issue, so no value can be stated.";
    public const string SecondPersonMessage = "A stated value is approved by a second person.";
    public const string NoStatedValueMessage = "No stated value waits for approval.";
    public const string StatedPriceMessage = "NetAssetValue does not give a price above 0 and at most 9,999,999,999 with the units on issue of this day.";

    private UnitPrice()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    /// <summary>The pricing day.</summary>
    public DateOnly Date { get; private set; }

    public UnitPriceStatus Status { get; private set; }

    public UnitPriceBasis Basis { get; private set; }

    /// <summary>The fund valuation of the day.</summary>
    public long FundValuationId { get; private set; }

    /// <summary>The row of pricing settings of the day.</summary>
    public int UnitPricingSettingsId { get; private set; }

    /// <summary>The decimals of the price, as the settings of the day had them.</summary>
    public int PriceDecimals { get; private set; }

    /// <summary>At the end of the day before (R21).</summary>
    public decimal UnitsOnIssue { get; private set; }

    /// <summary>As stored on the fund valuation of the day.</summary>
    public decimal NetAssetValue { get; private set; }

    /// <summary>What the platform worked out; <c>null</c> on the basis <see cref="UnitPriceBasis.Launch"/>.</summary>
    public decimal? WorkedOutPrice { get; private set; }

    /// <summary>The latest price that was published before the day (R22).</summary>
    public decimal? PreviousPrice { get; private set; }

    public DateOnly? PreviousPriceDate { get; private set; }

    /// <summary>What held the price back when it was worked out; kept after a decision.</summary>
    public UnitPriceHoldReasons HoldReasons { get; private set; }

    /// <summary>The price of the day; only on a <see cref="UnitPriceStatus.Published"/> record.</summary>
    public decimal? Price { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>R30: the net asset value a person stated, with its price. Kept after its approval.</summary>
    public decimal? StatedNetAssetValue { get; private set; }

    public decimal? StatedPrice { get; private set; }

    public string? StatedReason { get; private set; }

    public int? StatedByUserId { get; private set; }

    public DateTimeOffset? StatedAt { get; private set; }

    /// <summary>R28: how the record was settled, when a person did.</summary>
    public UnitPriceDecisionKind? DecisionKind { get; private set; }

    public string? DecisionReason { get; private set; }

    public int? DecidedByUserId { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>The valuation run that worked the record out.</summary>
    public int ValuationRunId { get; private set; }

    public DateTimeOffset WorkedOutAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R22: the move of the price of a published record, else of the price that was worked out; <c>null</c> with no
    /// price before it or no price to compare.</summary>
    public decimal? MovePercent => throw new NotImplementedException();

    /// <summary>R30: the move of the stated price.</summary>
    public decimal? StatedMovePercent => throw new NotImplementedException();

    /// <summary>R28: the ways out this record takes now; none unless it is held.</summary>
    public IReadOnlyList<UnitPriceWayOut> Allowed => throw new NotImplementedException();

    /// <summary>
    /// R21–R25: the price of the day of <paramref name="valuation"/>, <see cref="UnitPriceStatus.Published"/> or
    /// <see cref="UnitPriceStatus.Held"/>. <paramref name="unitsOnIssue"/> is the figure at the end of the day before,
    /// <paramref name="settings"/> the row of the day, <paramref name="previous"/> the latest published record before it and
    /// <paramref name="registerDiffers"/> the answer of the register check.
    /// </summary>
    public static UnitPrice WorkOut(
        ManagedFund fund, FundValuation valuation, decimal unitsOnIssue, UnitPricingSettings settings, UnitPrice? previous,
        bool registerDiffers, DateTimeOffset at) => throw new NotImplementedException();

    /// <summary>R29: publishes the price as it was worked out, or the launch price of <paramref name="fund"/>.</summary>
    public void Release(ManagedFund fund, string reason, int byUserId, DateTimeOffset at) => throw new NotImplementedException();

    /// <summary>R30: puts the net asset value a person states on the held record, in place of an earlier one.
    /// <paramref name="currencyDecimals"/> are those of the base currency.</summary>
    public void StateValue(decimal netAssetValue, int currencyDecimals, string reason, int byUserId, DateTimeOffset at) =>
        throw new NotImplementedException();

    /// <summary>R30: publishes the price of the stated value; never by the person who stated it.</summary>
    public void ApproveStatedValue(int byUserId, DateTimeOffset at) => throw new NotImplementedException();

    /// <summary>R30: takes the stated value off; the record stays held.</summary>
    public void WithdrawStatedValue() => throw new NotImplementedException();

    /// <summary>R31: the day has no price and never gets one.</summary>
    public void PassOver(string reason, int byUserId, DateTimeOffset at) => throw new NotImplementedException();
}
