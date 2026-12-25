namespace MyWealthV2.Domain.Exceptions;

/// <summary>The net asset value that a person states is badly shaped, or gives no price above 0 (fund-units R30).</summary>
public class UnitPriceStatedValueException(string message) : DomainException(message);
