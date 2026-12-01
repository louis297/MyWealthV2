namespace MyWealthV2.Domain.Exceptions;

/// <summary>The advisory fee schedule row has reached its first day, so it cannot change (advisory-fee-accrual R6, R7).</summary>
public class AdvisoryFeeScheduleInEffectException : DomainException
{
    public AdvisoryFeeScheduleInEffectException()
        : base("The advisory fee schedule is in effect and cannot be changed.")
    {
    }
}
