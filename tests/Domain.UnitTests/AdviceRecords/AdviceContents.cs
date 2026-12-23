using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Domain.UnitTests.AdviceRecords;

/// <summary>The parts of an advice record for the tests, after the worked example of advice-records §1.1.</summary>
internal static class AdviceContents
{
    public const string Title = "Investing your savings for retirement";
    public const int TenantId = 7;
    public const int CustomerId = 42;
    public const int AdviserId = 5;

    public static readonly DateOnly Day = new(2026, 12, 23);
    public static readonly DateTimeOffset At = new(2026, 12, 29, 3, 12, 0, TimeSpan.Zero);

    public static readonly Guid AnAccount = Guid.NewGuid();
    public static readonly Guid OtherAccount = Guid.NewGuid();
    public static readonly Guid APortfolio = Guid.NewGuid();
    public static readonly Guid OtherPortfolio = Guid.NewGuid();
    public static readonly Guid Goal = Guid.NewGuid();
    public static readonly Guid OtherGoal = Guid.NewGuid();
    public static readonly Guid Earlier = Guid.NewGuid();

    public const int AccountId = 101;
    public const int OtherAccountId = 102;
    public const int PortfolioId = 201;
    public const int OtherPortfolioId = 202;
    public const int GoalId = 301;
    public const int OtherGoalId = 302;
    public const int EarlierId = 401;

    public static readonly AdviceReferences References = new(
        new Dictionary<Guid, int> { [AnAccount] = AccountId, [OtherAccount] = OtherAccountId },
        new Dictionary<Guid, int> { [APortfolio] = PortfolioId, [OtherPortfolio] = OtherPortfolioId },
        new Dictionary<Guid, int> { [Goal] = GoalId, [OtherGoal] = OtherGoalId },
        EarlierId,
        new GoalProjectionReferences(
            new Dictionary<Guid, int> { [Goal] = GoalId, [OtherGoal] = OtherGoalId },
            new Dictionary<Guid, int> { [AnAccount] = AccountId, [OtherAccount] = OtherAccountId },
            ProjectionAssumptionsVersion.Starting(TenantId)));

    public static AdviceRecordContent Of(params AdviceRecommendationEntry[] recommendations) =>
        new(Title, new AdviceScope("An investment plan.", null, Day), recommendations: recommendations);

    public static AdviceRecommendationEntry Entry(
        AdviceAction? action = AdviceAction.Assign, Guid? account = null, Guid? portfolio = null, Guid? id = null, params Guid[] goals) =>
        new(action, account, portfolio, id) { GoalIds = goals, Reasons = "You have the time.", Risks = "It can fall by a third." };

    /// <summary>A record with <paramref name="projections"/> and nothing else to give.</summary>
    public static AdviceRecordContent Projecting(params GoalProjectionInputs[] projections) => new(Title, projections: projections);

    /// <summary>The projection of goal-projections §1.1.</summary>
    public static GoalProjectionInputs Projection(
        Guid? goal,
        string? currency = "NZD",
        Guid[]? accounts = null,
        decimal? other = 50_000m,
        decimal? added = 6_000m,
        string? profile = "Growth",
        int? spending = 25) => new(goal, currency, accounts ?? [], other, added, profile, spending);

    public static AdviceRecord Open(AdviceRecordContent content) =>
        AdviceRecord.Open(TenantId, CustomerId, content, References, AdviserId, At);

    /// <summary>What the record rests on: a Customer with a profile, both goals named, <see cref="PortfolioId"/> with
    /// <paramref name="match"/> and <see cref="OtherPortfolioId"/> Named, and both accounts where <paramref name="held"/>
    /// says.</summary>
    public static AdviceBasis Basis(
        int? held = null,
        SuitedProfileMatch match = SuitedProfileMatch.Named,
        bool hasProfile = true,
        bool open = true,
        bool active = true,
        bool replacedStands = true,
        int[]? goals = null,
        bool needsDisclosure = false,
        StageState disclosure = StageState.Incomplete) => new()
    {
        FactFindVersionId = 501,
        Goals = goals ?? [GoalId, OtherGoalId],
        Profile = hasProfile ? new AdviceProfile(601, "Growth", "Accepts large falls.") : null,
        Accounts = new Dictionary<int, AdviceAccount>
        {
            [AccountId] = new(open, held),
            [OtherAccountId] = new(open, held)
        },
        Portfolios = new Dictionary<int, AdvicePortfolio>
        {
            [PortfolioId] = new("Growth 80/20", active, match),
            [OtherPortfolioId] = new("Balanced model", true, SuitedProfileMatch.Named)
        },
        ReplacedStands = replacedStands,
        AdviceNeedsDisclosure = needsDisclosure,
        Disclosure = disclosure
    };
}
