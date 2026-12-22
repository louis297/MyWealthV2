namespace MyWealthV2.Domain.FactFinds;

/// <summary>Fact-finds R21: the sums of the lines of one currency, by kind. Nothing is subtracted and nothing is folded.</summary>
public sealed record FactFindTotal(string Currency, decimal Income, decimal Spending, decimal Assets, decimal Debts);
