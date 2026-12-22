namespace MyWealthV2.Domain.AdviceRecords;

/// <summary>Advice-records R22: the answer of <see cref="Portfolio.MatchFor"/> as the profile match of a recommendation.</summary>
public static class ProfileMatches
{
    /// <summary><paramref name="match"/> is null for a recommendation of no portfolio, which has no profile match.</summary>
    public static ProfileMatch? Of(SuitedProfileMatch? match, bool hasProfile) => match switch
    {
        null => null,
        _ when !hasProfile => ProfileMatch.NoProfile,
        SuitedProfileMatch.Named => ProfileMatch.Named,
        SuitedProfileMatch.NotNamed => ProfileMatch.NotNamed,
        _ => ProfileMatch.NotStated
    };
}
