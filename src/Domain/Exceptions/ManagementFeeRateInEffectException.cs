namespace MyWealthV2.Domain.Exceptions;

/// <summary>The management fee rate has reached its first day, so it cannot change (fund-charges R5).</summary>
public class ManagementFeeRateInEffectException : DomainException
{
    public ManagementFeeRateInEffectException()
        : base("The management fee rate is in effect and cannot be changed.")
    {
    }
}
