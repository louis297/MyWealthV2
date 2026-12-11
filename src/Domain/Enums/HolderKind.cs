namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Due-diligence-records R5: what a Customer is, on their due diligence record. Only <see cref="Individual"/> exists.
/// <c>Company</c> and <c>Trust</c> are reserved names that no write accepts; the item that opens one adds it here.
/// </summary>
public enum HolderKind
{
    Individual = 0
}
