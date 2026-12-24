namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-records R22: what the firm's statement about a recommended portfolio says of the Customer's risk profile.
/// The last two mean that nothing was compared, and are never read as "suits" or as "does not suit".</summary>
public enum ProfileMatch
{
    /// <summary>The portfolio names the profile among its suited profiles.</summary>
    Named = 0,

    /// <summary>It names others and not this one: the recommendation is a departure (R23).</summary>
    NotNamed = 1,

    /// <summary>It names none that is on the firm's current list: no departure, and a reason is asked for all the same (R23).</summary>
    NotStated = 2,

    /// <summary>The Customer has no current risk profile assessment.</summary>
    NoProfile = 3
}
