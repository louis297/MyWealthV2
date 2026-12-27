namespace MyWealthV2.Domain.Exceptions;

/// <summary>One field that a person wrote is not one the pricing error takes (fund-pricing-errors R9, R12, R21, R24, R29).
/// <paramref name="field"/> is the name of the property.</summary>
public class PricingErrorFieldException(string field, string message) : DomainException(message)
{
    public string Field { get; } = field;
}
