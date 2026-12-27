using System.Text.Json.Serialization;
using MyWealthV2.Application.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R29: a day as a list item has it. All in NZD.</summary>
public sealed record FundIncomeSummaryDto(
    DateOnly Date,
    int TaxYear,
    decimal AssessableIncome,
    decimal Deductions,
    decimal TaxableAmount,
    decimal NotIncomeAmount,
    decimal ImputationCredits,
    decimal ForeignTaxCredits,
    bool Complete,
    int IncompleteLines);

/// <summary>Fund-income R30 (docs/features/fund-income.md §8.1): one day with its lines, the run that stored it and when.</summary>
public sealed record FundIncomeDto(
    Guid ManagedFundId,
    DateOnly Date,
    int TaxYear,
    int DaysInTaxYear,
    string Currency,
    decimal AssessableIncome,
    decimal Deductions,
    decimal NetAmount,
    decimal TaxableAmount,
    decimal NotIncomeAmount,
    decimal ImputationCredits,
    decimal ForeignTaxCredits,
    bool Complete,
    int IncompleteLines,
    IReadOnlyList<FundIncomeLineDto> Lines,
    Guid RunId,
    DateTimeOffset WorkedOutAt);

/// <summary>R30: a line with the fields of its kind. A field of another kind is left out, and so is one of its own that has no figure
/// (R20). <c>reason</c>, the account, <c>sourceAmount</c>, <c>fx</c> and <c>amount</c> are always written, <c>null</c> when there is
/// none.</summary>
public sealed class FundIncomeLineDto
{
    public required string Kind { get; init; }

    public required string Status { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string? Reason { get; init; }

    /// <summary>The fund account of the line; <c>null</c> on a charge of the fund, which is on no account.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required Guid? AccountId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string? AccountName { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? InstrumentId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Symbol { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>The FIF treatment of the Instrument as the run read it (R10).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Treatment { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Quantity { get; init; }

    /// <summary>The day of the stored valuation that a <c>Holding</c> line read: the day before.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? ValuationDate { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CorporateActionId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? ExDay { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? TransactionId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? BookedAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? FundExpenseId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FundExpenseName { get; init; }

    public required string Currency { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required decimal? SourceAmount { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required AccountValuationFxDto? Fx { get; init; }

    /// <summary>In the currency of the dividend; the two tax figures are folded.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? GrossAmount { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? ImputationCredit { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? ForeignTax { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? OpeningValue { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? FairDividendRate { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required decimal? Amount { get; init; }
}
