namespace MyWealthV2.Domain.CorporateActions;

/// <summary>An entitlement of a dividend with the kind of its custody pool (managed-funds R28): the receipt of a fund is on its one
/// entitlement, and that of the Customers on the dividend.</summary>
public sealed record DividendPool(CorporateActionEntitlement Entitlement, bool OfAFund);
