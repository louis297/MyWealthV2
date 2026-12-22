namespace MyWealthV2.Domain.Enums;

/// <summary>Risk-profiles R28: where the profile a person set lies against the worked-out profile. It says what was done, not
/// that it is right or wrong.</summary>
public enum RiskProfileDeparture
{
    None = 0,
    Lower = 1,
    Higher = 2
}
