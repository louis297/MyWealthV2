namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>How a person settled a held unit price (docs/features/fund-units.md R28).</summary>
public enum UnitPriceDecisionKind
{
    Released = 0,
    StatedValueApproved = 1,
    PassedOver = 2
}
