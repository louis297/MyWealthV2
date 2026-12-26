namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The fields of a fund expense that a person enters (docs/features/fund-charges.md R7).</summary>
public sealed record FundExpenseTerms(string Name, decimal Amount, DateOnly From, DateOnly To, string? Memo = null);
