namespace MyWealthV2.Domain.Exceptions;

/// <summary>The row of pricing settings may already apply to a day people were told about, so it cannot change
/// (fund-units R11).</summary>
public class UnitPricingSettingsInEffectException : DomainException
{
    public UnitPricingSettingsInEffectException()
        : base("The pricing settings row is in effect and cannot be changed.")
    {
    }
}
