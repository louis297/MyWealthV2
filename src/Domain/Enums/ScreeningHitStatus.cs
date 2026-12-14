namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-screening R25: the status of a hit. It is decided when it is <c>NotAMatch</c> or
/// <c>Match</c>.</summary>
public enum ScreeningHitStatus
{
    /// <summary>Nobody has decided it.</summary>
    Open = 0,

    /// <summary>One person says that the entry is not the party; a second has not confirmed it.</summary>
    NotAMatchProposed = 1,

    /// <summary>Two people say so.</summary>
    NotAMatch = 2,

    /// <summary>A person says that the entry is the party.</summary>
    Match = 3
}
