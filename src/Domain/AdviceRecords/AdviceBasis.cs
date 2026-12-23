using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Domain.AdviceRecords;

/// <summary>
/// Advice-records §5: what an advice record rests on at one moment, read by the caller: the goals of the working version of the
/// fact find, the current assessment with its profile, where each account is, and each portfolio with the firm's answer for that
/// profile. The read of a record in preparation and the give are handed the same.
/// </summary>
public sealed class AdviceBasis
{
    /// <summary>The working version of the Customer's fact find, or null when the Customer has none.</summary>
    public int? FactFindVersionId { get; init; }

    /// <summary>R13: the internal ids of the goals the working version names.</summary>
    public IReadOnlyCollection<int> Goals { get; init; } = [];

    /// <summary>The profile of the Customer's current assessment, or null when the Customer has none.</summary>
    public AdviceProfile? Profile { get; init; }

    /// <summary>The accounts by internal id.</summary>
    public IReadOnlyDictionary<int, AdviceAccount> Accounts { get; init; } = new Dictionary<int, AdviceAccount>();

    /// <summary>The portfolios by internal id, those named and those the accounts follow.</summary>
    public IReadOnlyDictionary<int, AdvicePortfolio> Portfolios { get; init; } = new Dictionary<int, AdvicePortfolio>();

    /// <summary>R16, R25: whether the record that this one replaces is still given and no other given record replaces it.</summary>
    public bool ReplacedStands { get; init; } = true;

    /// <summary>R27: the net worth of the Customer as its read gives it, as JSON. Asked for by the give only.</summary>
    public string? NetWorthJson { get; init; }

    /// <summary>Advice-disclosure R30: whether the firm gives advice only after its disclosure.</summary>
    public bool AdviceNeedsDisclosure { get; init; }

    /// <summary>Advice-disclosure R27: the state of the first stage of the Customer's disclosure at this moment.</summary>
    public StageState Disclosure { get; init; } = StageState.Incomplete;

    /// <summary>Advice-disclosure R34: the same as of the day of the advice. Asked for by the give only.</summary>
    public StageState? DisclosureOnTheDay { get; init; }

    /// <summary>Goal-projections R30: each projection of the record as it was worked out, by the internal id of its goal. Asked
    /// for by the give only.</summary>
    public IReadOnlyDictionary<int, AdviceProjectionBasis> Projections { get; init; } = new Dictionary<int, AdviceProjectionBasis>();
}

/// <summary>Goal-projections R30, R31: what <see cref="GoalProjection.WorkOut"/> gave, and what it was given for each account, by
/// internal id.</summary>
public sealed record AdviceProjectionBasis(GoalProjectionOutcome Outcome, IReadOnlyDictionary<int, ProjectedAccount> Accounts);

/// <summary>Risk-profiles R27: the current assessment with the name and the description of the profile set.</summary>
public sealed record AdviceProfile(int AssessmentId, string Name, string? Description);

/// <summary>R26: whether the account is an Open Custodial one, and the portfolio of its Active assignment, or null.</summary>
public sealed record AdviceAccount(bool IsOpenCustodial, int? HeldPortfolioId);

/// <summary>R22, R26: a portfolio, and what <see cref="Portfolio.MatchFor"/> says of the Customer's risk profile.
/// <see cref="Json"/> is the portfolio as its read gives it (R27), asked for by the give only.</summary>
public sealed record AdvicePortfolio(string Name, bool IsActive, SuitedProfileMatch Match, string? Json = null);

/// <summary>R27: a person with the name of the moment, which a record keeps.</summary>
public sealed record AdvicePerson(int Id, string Name);
