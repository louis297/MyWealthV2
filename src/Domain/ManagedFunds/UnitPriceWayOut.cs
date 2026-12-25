namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a person may do with a held unit price (docs/features/fund-units.md R28). Not stored.</summary>
public enum UnitPriceWayOut
{
    Release,
    StateValue,
    PassOver
}
