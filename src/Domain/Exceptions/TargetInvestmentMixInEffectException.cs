namespace MyWealthV2.Domain.Exceptions;

/// <summary>The target investment mix already holds for a day that has come, so it cannot change (fund-update R8).</summary>
public class TargetInvestmentMixInEffectException : DomainException
{
    public TargetInvestmentMixInEffectException()
        : base("The target investment mix is in effect and cannot be changed.")
    {
    }
}
