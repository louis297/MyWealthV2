namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The deal behind a <c>UnitIssue</c> or a <c>UnitCancellation</c> (docs/features/fund-dealing.md R21): the managed
/// fund, the pricing day, its unit price and the units, above 0 for both.</summary>
public sealed record UnitDealing(int ManagedFundId, DateOnly PricingDay, decimal UnitPrice, decimal Units);
