namespace MyWealthV2.Domain.Exceptions;

/// <summary>The last day on which the fund is a multi-rate PIE has passed, so its tax settings cannot change (fund-limits R24).</summary>
public class FundTaxSettingsEndedException : DomainException
{
    public FundTaxSettingsEndedException()
        : base("The fund tax settings have ended and cannot be changed.")
    {
    }
}
