namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The earliest day of a Tenant whose unit price is not settled, and the managed fund it belongs to
/// (docs/features/fund-units.md R39).</summary>
public sealed record UnsettledUnitPrice(string FundName, DateOnly Day);
