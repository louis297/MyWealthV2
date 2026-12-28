using System.Text.Json.Serialization;
using MyWealthV2.Application.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Valuations;

/// <summary>Fund valuation R25 (docs/features/fund-valuation.md §8.1): a day as a list item has it.</summary>
public sealed record FundValuationSummaryDto(
    DateOnly Date,
    string BaseCurrency,
    decimal Assets,
    decimal Liabilities,
    decimal NetAssetValue,
    bool Complete,
    int IncompleteLines);

/// <summary>Fund valuation R26: one day with its lines, the run that stored it and when.</summary>
public sealed record FundValuationDto(
    Guid ManagedFundId,
    DateOnly Date,
    string BaseCurrency,
    decimal Assets,
    decimal Liabilities,
    decimal NetAssetValue,
    bool Complete,
    int IncompleteLines,
    IReadOnlyList<FundValuationLineDto> Lines,
    Guid RunId,
    DateTimeOffset ValuedAt);

/// <summary>R26: a line with the fields of its kind; a field of the other kind is left out. <c>fx</c> and <c>value</c> are
/// always written, <c>null</c> when there is none.</summary>
public sealed class FundValuationLineDto
{
    public required string Kind { get; init; }

    public required string Side { get; init; }

    /// <summary>The fund account of the line; <c>null</c> on a charge of the fund, which is on no account (fund-charges
    /// R40).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required Guid? AccountId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string? AccountName { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CorporateActionId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? InstrumentId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Symbol { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? ExDay { get; init; }

    /// <summary>The dealing settlement of an <c>ApplicationsReceivable</c>, a <c>RedemptionsPayable</c> (fund-dealing R45) or a
    /// <c>CompensationPayable</c> line (fund-pricing-errors R44).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? DealingSettlementId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? PricingDay { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Direction { get; init; }

    /// <summary>The pricing error of a <c>CompensationReceivable</c> line (fund-pricing-errors R44).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? PricingErrorId { get; init; }

    /// <summary>The quarter of a <c>TaxPayable</c> or a <c>TaxReceivable</c> line (fund-tax R42).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? FundTaxQuarterId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TaxYear { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Quarter { get; init; }

    public required string Currency { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? GrossAmount { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? ForeignTax { get; init; }

    public required decimal Amount { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Cash { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? HoldingsValue { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ValuationComplete { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? UnvaluedCount { get; init; }

    public required string Status { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required AccountValuationFxDto? Fx { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required decimal? Value { get; init; }

    /// <summary>What a charge had accrued by the end of the day, with 8 decimals (fund-charges R18, R40).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Accrued { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Paid { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? FundExpenseId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FundExpenseName { get; init; }
}
