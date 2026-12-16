namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-identity-checks R20: what one source said about the name, the date of birth or the
/// document of a check.</summary>
public enum IdentityCheckOutcome
{
    /// <summary>The source holds it as it was sent.</summary>
    Matched = 0,

    /// <summary>The source was asked and does not hold it.</summary>
    NotMatched = 1,

    /// <summary>The source was not asked about it, or cannot say.</summary>
    NotChecked = 2
}
