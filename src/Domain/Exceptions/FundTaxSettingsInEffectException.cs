namespace MyWealthV2.Domain.Exceptions;

/// <summary>The day from which the fund is a multi-rate PIE has come, so its tax settings cannot change (fund-income R5, R6).</summary>
public class FundTaxSettingsInEffectException : DomainException
{
    public FundTaxSettingsInEffectException()
        : base("The fund tax settings are in effect and cannot be changed.")
    {
    }
}
