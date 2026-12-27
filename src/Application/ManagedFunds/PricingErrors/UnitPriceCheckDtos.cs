namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R7: the days of a range that have a check, oldest first.</summary>
public sealed record UnitPriceChecksDto(IReadOnlyList<UnitPriceCheckDto> Items);

/// <summary>Fund-pricing-errors R7: a past pricing day beside what it would be now. The three figures of the comparison are
/// <c>null</c> when the checked valuation is not complete.</summary>
public sealed record UnitPriceCheckDto(
    DateOnly Date,
    string Basis,
    string Currency,
    decimal PublishedPrice,
    decimal PricedNetAssetValue,
    decimal CheckedNetAssetValue,
    decimal? CheckedPrice,
    decimal? DifferencePercent,
    decimal ThresholdPercent,
    bool? ReachesThreshold,
    bool Complete,
    Guid? PricingErrorId);

/// <summary>Fund-pricing-errors R7: a check with what it was worked out from and each line of the day.</summary>
public sealed record UnitPriceCheckDetailDto(
    Guid ManagedFundId,
    DateOnly Date,
    string Basis,
    string Currency,
    decimal UnitsOnIssue,
    int PriceDecimals,
    decimal PublishedPrice,
    decimal PricedNetAssetValue,
    decimal StoredNetAssetValue,
    decimal CheckedNetAssetValue,
    decimal? CheckedPrice,
    decimal? DifferencePercent,
    decimal ThresholdPercent,
    bool? ReachesThreshold,
    bool Complete,
    Guid? PricingErrorId,
    DateTimeOffset CheckedAt,
    IReadOnlyList<UnitPriceCheckLineDto> Lines);

/// <summary>Fund-pricing-errors R7: a line as it was stored and as it is now. A line that is on one side only has 0 on the other; a
/// value is <c>null</c> on a line that is not <c>Counted</c>.</summary>
public sealed record UnitPriceCheckLineDto(
    string Kind,
    string Side,
    Guid? AccountId,
    string? AccountName,
    string Currency,
    decimal StoredAmount,
    decimal CheckedAmount,
    decimal? StoredValue,
    decimal? CheckedValue,
    decimal Difference);
