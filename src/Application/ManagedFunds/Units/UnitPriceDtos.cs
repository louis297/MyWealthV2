namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R42: the unit price record of a day as a list has it. <c>MovePercent</c> is the move of the price of a
/// published record, else of the price that was worked out.</summary>
public sealed record UnitPriceSummaryDto(
    DateOnly Date,
    string Status,
    string Basis,
    string Currency,
    decimal? Price,
    decimal? WorkedOutPrice,
    decimal NetAssetValue,
    decimal UnitsOnIssue,
    decimal? MovePercent,
    IReadOnlyList<string> HoldReasons,
    UnitPricePricingErrorDto? PricingError);

/// <summary>Fund-units R43, §8.1: the unit price record of a day read by itself.</summary>
public sealed record UnitPriceDto(
    Guid ManagedFundId,
    DateOnly Date,
    string Status,
    string Basis,
    string Currency,
    int PriceDecimals,
    decimal UnitsOnIssue,
    decimal NetAssetValue,
    bool ValuationComplete,
    decimal? WorkedOutPrice,
    UnitPriceOfDayDto? Previous,
    decimal? MovePercent,
    decimal PriceMoveLimitPercent,
    IReadOnlyList<string> HoldReasons,
    IReadOnlyList<string> Allowed,
    UnitPriceStatedValueDto? StatedValue,
    decimal? Price,
    DateTimeOffset? PublishedAt,
    UnitPriceDecisionDto? Decision,
    UnitPricePricingErrorDto? PricingError,
    Guid RunId,
    DateTimeOffset WorkedOutAt,
    string RowVersion);

/// <summary>Fund-pricing-errors R44: the pricing error that has the day, with the price the day should have had. The published price
/// stays as it is.</summary>
public sealed record UnitPricePricingErrorDto(Guid Id, string Status, decimal CorrectPrice, decimal ErrorPercent);

/// <summary>A published price and its day.</summary>
public sealed record UnitPriceOfDayDto(DateOnly Date, decimal Price);

public sealed record UnitPricePersonDto(Guid Id, string Name);

public sealed record UnitPriceStatedValueDto(
    decimal NetAssetValue, decimal Price, decimal? MovePercent, string Reason, UnitPricePersonDto StatedBy, DateTimeOffset StatedAt);

public sealed record UnitPriceDecisionDto(string Kind, string Reason, UnitPricePersonDto DecidedBy, DateTimeOffset DecidedAt);
