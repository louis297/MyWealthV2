namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a line of a fund valuation counts (docs/features/fund-valuation.md R8, R11; docs/features/fund-dealing.md
/// R32).</summary>
public enum FundValuationLineKind
{
    Account = 0,
    DividendReceivable = 1,

    /// <summary>The money of applications that were dealt and has not reached the fund account; an asset.</summary>
    ApplicationsReceivable = 2,

    /// <summary>The money of redemptions that were dealt and has not left the fund account; a liability.</summary>
    RedemptionsPayable = 3
}
